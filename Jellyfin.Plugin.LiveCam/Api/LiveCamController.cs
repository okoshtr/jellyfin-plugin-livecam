using System;
using System.IO;
using System.Linq;
using System.Net.Mime;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Plugin.LiveCam.Broadcasting;
using Jellyfin.Plugin.LiveCam.LiveTv;
using Jellyfin.Plugin.LiveCam.Recording;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.LiveCam.Api;

/// <summary>
/// Broadcasting API. Every action requires a signed-in user with broadcast permission.
/// </summary>
[ApiController]
[Authorize]
[Route("LiveCam")]
[Produces(MediaTypeNames.Application.Json)]
public class LiveCamController : ControllerBase
{
    private const int MaxChunkBytes = 2 * 1024 * 1024;
    private const int MaxTitleLength = 100;

    private readonly BroadcastManager _manager;
    private readonly IUserManager _userManager;
    private readonly RecordingService _recordings;

    /// <summary>
    /// Initializes a new instance of the <see cref="LiveCamController"/> class.
    /// </summary>
    /// <param name="manager">The broadcast manager.</param>
    /// <param name="userManager">The user manager.</param>
    /// <param name="recordings">The recorder.</param>
    public LiveCamController(BroadcastManager manager, IUserManager userManager, RecordingService recordings)
    {
        _manager = manager;
        _userManager = userManager;
        _recordings = recordings;
    }

    private static int MaxQuality => Plugin.Instance?.Configuration.MaxResolution ?? 2160;

    private static int MaxFps => Plugin.Instance?.Configuration.MaxFps ?? 120;

    private static int MaxBroadcasts => Math.Clamp(Plugin.Instance?.Configuration.MaxBroadcasts ?? 3, 1, BroadcastManager.MaxSlots);

    private static bool RecordingAllowed => Plugin.Instance?.Configuration.AllowRecording ?? false;

    /// <summary>
    /// Gets the broadcast state.
    /// </summary>
    /// <param name="id">The caller's own broadcast, if it has one.</param>
    /// <returns>The state.</returns>
    [HttpGet("Status")]
    public ActionResult<StatusResponse> GetStatus([FromQuery] string? id = null)
    {
        if (!TryAuthorize(out var userId, out var isAdmin))
        {
            return Forbid();
        }

        var running = _manager.Broadcasts;
        var asked = id is null ? null : _manager.Find(id);
        if (asked is not null && asked.OwnerId != userId)
        {
            asked = null;
        }

        return new StatusResponse(
            running.Count >= MaxBroadcasts,
            asked?.Buffer.HasKeyFrame ?? false,
            asked is null ? 0 : _manager.Viewers(asked),
            asked is not null && _recordings.IsRecording(asked.Id),
            MaxQuality,
            MaxFps,
            RecordingAllowed,
            running.Select(b =>
            {
                var mine = b.OwnerId == userId;
                return new RunningBroadcast(
                    mine || isAdmin ? b.Id : null,
                    ChannelDefinition.NameOf(b),
                    mine,
                    mine || isAdmin,
                    b.StartedUtc);
            }).ToList());
    }

    /// <summary>
    /// Starts a broadcast.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The broadcast id.</returns>
    [HttpPost("Broadcasts")]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StartResponse>> Start([FromBody] StartRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!TryAuthorize(out var userId, out _))
        {
            return Forbid();
        }

        var inputFormat = request.MimeType.Split(';')[0].Trim() switch
        {
            "video/webm" or "video/x-matroska" => "webm",
            "video/mp4" => "mp4",
            _ => null
        };
        if (inputFormat is null || request.Width is < 16 or > 7680 || request.Height is < 16 or > 4320)
        {
            return BadRequest(new ErrorResponse("unsupported"));
        }

        var preset = QualityPreset.Get(request.Quality, MaxQuality);
        var (width, height) = FitSize(request.Width, request.Height, preset);
        var fps = Math.Clamp(Math.Min(request.Fps, MaxFps), 15, 120);
        var config = Plugin.Instance?.Configuration;
        var chosen = string.IsNullOrEmpty(config?.EncoderMode) ? config?.VideoEncoder : config.EncoderMode;
        var encoder = chosen switch
        {
            VideoEncoders.Nvenc => VideoEncoders.Nvenc,
            VideoEncoders.Qsv => VideoEncoders.Qsv,
            VideoEncoders.Amf => VideoEncoders.Amf,
            VideoEncoders.Software when !string.IsNullOrEmpty(config?.EncoderMode) => VideoEncoders.Software,
            _ => VideoEncoders.Auto
        };
        var title = new string((request.Title ?? string.Empty).Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (title.Length > MaxTitleLength)
        {
            title = title[..MaxTitleLength];
        }

        var broadcast = await _manager.StartAsync(
            userId,
            title,
            new EncoderSettings(inputFormat, request.HasAudio, width, height, preset.Bitrate(fps, request.BitrateKbps), fps, encoder),
            MaxBroadcasts).ConfigureAwait(false);
        if (broadcast is null)
        {
            return Conflict(new ErrorResponse("busy"));
        }

        if (request.Notify)
        {
            var name = ChannelDefinition.NameOf(broadcast);
            broadcast.Announcement = (request.Language ?? string.Empty).StartsWith("de", StringComparison.OrdinalIgnoreCase)
                ? name + " ist jetzt live unter Live-TV."
                : name + " is live now under Live TV.";
        }

        var used = broadcast.Settings;
        return new StartResponse(broadcast.Id, used.Width, used.Height, used.Fps, used.Encoder, used.VideoBitrate / 1000);
    }

    /// <summary>
    /// Receives the next recorded chunk.
    /// </summary>
    /// <param name="id">The broadcast id.</param>
    /// <param name="sequence">The chunk number, starting at 0.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Success, also for repeated chunks.</returns>
    [HttpPost("Broadcasts/{id}/Chunks/{sequence}")]
    [RequestSizeLimit(MaxChunkBytes)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> PostChunk([FromRoute] string id, [FromRoute] long sequence, CancellationToken cancellationToken)
    {
        if (!TryAuthorize(out var userId, out _))
        {
            return Forbid();
        }

        var broadcast = _manager.Find(id);
        if (broadcast is null)
        {
            return NotFound(new ErrorResponse("ended"));
        }

        if (broadcast.OwnerId != userId)
        {
            return Forbid();
        }

        using var body = new MemoryStream();
        await Request.Body.CopyToAsync(body, cancellationToken).ConfigureAwait(false);
        var result = await broadcast.SubmitAsync(sequence, body.GetBuffer().AsMemory(0, (int)body.Length)).ConfigureAwait(false);
        return result switch
        {
            ChunkResult.Accepted or ChunkResult.Duplicate => NoContent(),
            ChunkResult.OutOfOrder => Conflict(new ErrorResponse("order")),
            _ => NotFound(new ErrorResponse("ended"))
        };
    }

    /// <summary>
    /// Ends a broadcast.
    /// </summary>
    /// <param name="id">The broadcast id.</param>
    /// <returns>Success, also if it had already ended.</returns>
    [HttpDelete("Broadcasts/{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult> Stop([FromRoute] string id)
    {
        if (!TryAuthorize(out var userId, out var isAdmin))
        {
            return Forbid();
        }

        var broadcast = _manager.Find(id);
        if (broadcast is not null)
        {
            if (broadcast.OwnerId != userId && !isAdmin)
            {
                return Forbid();
            }

            await _manager.StopAsync(broadcast, "stopped by user").ConfigureAwait(false);
        }

        return NoContent();
    }

    private bool TryAuthorize(out Guid userId, out bool isAdmin)
    {
        isAdmin = false;
        if (!Guid.TryParse(User.FindFirst("Jellyfin-UserId")?.Value, out userId))
        {
            return false;
        }

        var user = userId == Guid.Empty ? null : _userManager.GetUserById(userId);
        if (user is null)
        {
            return false;
        }

        isAdmin = user.HasPermission(PermissionKind.IsAdministrator);
        return isAdmin || (Plugin.Instance?.Configuration.BroadcasterUserIds.Contains(userId) ?? false);
    }

    private static (int Width, int Height) FitSize(int width, int height, QualityPreset preset)
    {
        // Keep the camera's aspect ratio, never upscale, and keep both sides even.
        var scale = Math.Min(1d, Math.Min((double)preset.MaxWidth / width, (double)preset.Height / height));
        return (((int)Math.Round(width * scale)) & ~1, ((int)Math.Round(height * scale)) & ~1);
    }
}
