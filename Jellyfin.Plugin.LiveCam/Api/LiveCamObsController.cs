using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Jellyfin.Plugin.LiveCam.Broadcasting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.LiveCam.Api;

/// <summary>
/// Receives a broadcast that OBS sends directly, as one long MPEG-TS upload. OBS cannot sign in to Jellyfin, so it
/// presents the key from the settings as the password of HTTP basic authentication. It is deliberately not part of
/// the address, which ends up in logs.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("LiveCam/Obs")]
public class LiveCamObsController : ControllerBase
{
    private const int MinKeyLength = 32;

    // Only sizes the buffer in memory and the metadata; the picture is passed on as OBS encodes it.
    private const int AssumedBitrate = 16_000_000;

    private readonly BroadcastManager _manager;
    private readonly ILogger<LiveCamObsController> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="LiveCamObsController"/> class.
    /// </summary>
    /// <param name="manager">The broadcast manager.</param>
    /// <param name="logger">The logger.</param>
    public LiveCamObsController(BroadcastManager manager, ILogger<LiveCamObsController> logger)
    {
        _manager = manager;
        _logger = logger;
    }

    /// <summary>
    /// Broadcasts the request body until it ends.
    /// </summary>
    /// <returns>The result.</returns>
    [HttpPost]
    [HttpPut]
    [DisableRequestSizeLimit]
    public async Task<ActionResult> Send()
    {
        var config = Plugin.Instance?.Configuration;
        if (config is not { AllowObs: true } || config.ObsKey.Length < MinKeyLength)
        {
            return NotFound();
        }

        if (!KeyMatches(Request.Headers.Authorization.ToString(), config.ObsKey))
        {
            Response.Headers.WWWAuthenticate = "Basic realm=\"LiveCam\"";
            return Unauthorized();
        }

        var broadcast = await _manager.StartAsync(
            Guid.Empty,
            string.Empty,
            new EncoderSettings("mpegts", true, 1920, 1080, AssumedBitrate, 30, VideoEncoders.Copy),
            config.MaxBroadcasts).ConfigureAwait(false);
        if (broadcast is null)
        {
            return Conflict(new ErrorResponse("busy"));
        }

        var reason = "stopped in OBS";
        try
        {
            var buffer = new byte[64 * 1024];
            var sequence = 0L;
            int read;
            while ((read = await Request.Body.ReadAsync(buffer, HttpContext.RequestAborted).ConfigureAwait(false)) > 0)
            {
                if (await broadcast.SubmitAsync(sequence++, buffer.AsMemory(0, read)).ConfigureAwait(false) != ChunkResult.Accepted)
                {
                    // Ended on the server, or the picture is not H.264. Closing the connection makes OBS stop and say so.
                    reason = "ended on the server, or OBS did not send H.264";
                    HttpContext.Abort();
                    break;
                }
            }
        }
#pragma warning disable CA1031 // Whatever breaks the upload ends the broadcast.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            reason = "the connection to OBS broke";
            _logger.LogDebug(ex, "The OBS upload ended with an error");
        }

        await _manager.StopAsync(broadcast, reason).ConfigureAwait(false);
        return NoContent();
    }

    private static bool KeyMatches(string header, string key)
    {
        const string Scheme = "Basic ";
        if (!header.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var decoded = new byte[header.Length];
        if (!Convert.TryFromBase64String(header[Scheme.Length..].Trim(), decoded, out var length))
        {
            return false;
        }

        var credentials = Encoding.UTF8.GetString(decoded, 0, length);
        var password = credentials[(credentials.IndexOf(':', StringComparison.Ordinal) + 1)..];
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(password), Encoding.UTF8.GetBytes(key));
    }
}
