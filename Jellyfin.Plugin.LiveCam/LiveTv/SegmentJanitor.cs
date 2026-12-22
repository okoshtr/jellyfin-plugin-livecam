using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.LiveTv;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Session;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.LiveCam.LiveTv;

/// <summary>
/// Jellyfin never deletes old HLS segments of live streams, so each viewer of a long broadcast would
/// fill the transcode folder with gigabytes. This removes old segments, only for LiveCam playback.
/// </summary>
public class SegmentJanitor : BackgroundService
{
    private static readonly TimeSpan _keep = TimeSpan.FromMinutes(10);

    private readonly ISessionManager _sessionManager;
    private readonly ITranscodeManager _transcodeManager;
    private readonly ILogger<SegmentJanitor> _logger;
    private readonly ConcurrentDictionary<string, byte> _playSessions = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="SegmentJanitor"/> class.
    /// </summary>
    /// <param name="sessionManager">The session manager.</param>
    /// <param name="transcodeManager">The transcode manager.</param>
    /// <param name="logger">The logger.</param>
    public SegmentJanitor(ISessionManager sessionManager, ITranscodeManager transcodeManager, ILogger<SegmentJanitor> logger)
    {
        _sessionManager = sessionManager;
        _transcodeManager = transcodeManager;
        _logger = logger;
    }

    /// <summary>
    /// Selects the segments of one playlist that are older than the retention time.
    /// The fMP4 init segment (name ending in "-1") is never selected.
    /// </summary>
    /// <param name="playlistPath">The HLS playlist written by Jellyfin's transcoder.</param>
    /// <param name="now">The current time.</param>
    /// <returns>The files to delete.</returns>
    internal static IReadOnlyList<string> FindExpired(string playlistPath, DateTime now)
    {
        var folder = Path.GetDirectoryName(playlistPath);
        var name = Path.GetFileNameWithoutExtension(playlistPath);
        if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(name) || !Directory.Exists(folder))
        {
            return [];
        }

        var segment = new Regex("^" + Regex.Escape(name) + @"\d+\.(mp4|m4s|ts)$", RegexOptions.None, TimeSpan.FromSeconds(1));
        return Directory.EnumerateFiles(folder, name + "*")
            .Where(file => segment.IsMatch(Path.GetFileName(file)) && now - File.GetLastWriteTimeUtc(file) > _keep)
            .ToList();
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _sessionManager.PlaybackStart += OnPlayback;
        _sessionManager.PlaybackProgress += OnPlayback;
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                Clean();
            }
        }
        finally
        {
            _sessionManager.PlaybackStart -= OnPlayback;
            _sessionManager.PlaybackProgress -= OnPlayback;
        }
    }

    private void OnPlayback(object? sender, PlaybackProgressEventArgs e)
    {
        if (e.Item is LiveTvChannel { ServiceName: ChannelDefinition.ServiceName } && !string.IsNullOrEmpty(e.PlaySessionId))
        {
            _playSessions.TryAdd(e.PlaySessionId, 0);
        }
    }

    private void Clean()
    {
        foreach (var playSession in _playSessions.Keys)
        {
            var job = _transcodeManager.GetTranscodingJob(playSession);
            if (job is null || job.HasExited || job.Type != TranscodingJobType.Hls || job.Path is null)
            {
                // Jellyfin removes the files of finished jobs itself.
                _playSessions.TryRemove(playSession, out _);
                continue;
            }

            foreach (var file in FindExpired(job.Path, DateTime.UtcNow))
            {
                try
                {
                    File.Delete(file);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    _logger.LogDebug(ex, "Could not delete an old LiveCam segment");
                }
            }
        }
    }
}
