using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using Jellyfin.Plugin.LiveCam.Broadcasting;
using Jellyfin.Plugin.LiveCam.LiveTv;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.LiveTv;
using MediaBrowser.Model.IO;
using MediaBrowser.Model.LiveTv;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.LiveCam.Recording;

/// <summary>
/// Records the running broadcast into Jellyfin's recordings folder. Jellyfin's own recorder only
/// works for channels of its built-in tuner service, so the plugin writes the file itself.
/// </summary>
public sealed class RecordingService : IDisposable
{
    private const long MinimumFreeBytes = 2L * 1024 * 1024 * 1024;

    private readonly object _lock = new();
    private readonly IConfigurationManager _configuration;
    private readonly IFileSystem _fileSystem;
    private readonly ILibraryMonitor _libraryMonitor;
    private readonly IServiceProvider _services;
    private readonly ILogger<RecordingService> _logger;
    private readonly Dictionary<string, Active> _active = []; // by broadcast id

    /// <summary>
    /// Initializes a new instance of the <see cref="RecordingService"/> class.
    /// </summary>
    /// <param name="configuration">The server configuration.</param>
    /// <param name="fileSystem">The file system.</param>
    /// <param name="libraryMonitor">Told about new files.</param>
    /// <param name="services">Used to resolve the recordings manager late; it depends on Live TV services.</param>
    /// <param name="logger">The logger.</param>
    public RecordingService(IConfigurationManager configuration, IFileSystem fileSystem, ILibraryMonitor libraryMonitor, IServiceProvider services, ILogger<RecordingService> logger)
    {
        _configuration = configuration;
        _fileSystem = fileSystem;
        _libraryMonitor = libraryMonitor;
        _services = services;
        _logger = logger;
    }

    private static bool Allowed => Plugin.Instance?.Configuration.AllowRecording ?? false;

    /// <summary>
    /// Tells whether a broadcast is being recorded.
    /// </summary>
    /// <param name="broadcastId">The broadcast.</param>
    /// <returns>True while a recording runs.</returns>
    public bool IsRecording(string broadcastId)
    {
        lock (_lock)
        {
            return _active.ContainsKey(broadcastId);
        }
    }

    /// <summary>
    /// Gets the running recordings as Jellyfin timers.
    /// </summary>
    /// <returns>The timers.</returns>
    public IReadOnlyList<TimerInfo> GetTimers()
    {
        lock (_lock)
        {
            return _active.Values.Select(a => a.Timer).ToList();
        }
    }

    /// <summary>
    /// Starts recording the broadcast, or returns the recording that already runs.
    /// </summary>
    /// <param name="info">The timer Jellyfin asks for.</param>
    /// <param name="broadcast">The broadcast.</param>
    /// <returns>The timer id.</returns>
    public string Start(TimerInfo info, Broadcast broadcast)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(broadcast);
        if (!Allowed)
        {
            throw new NotSupportedException("Recording LiveCam broadcasts is disabled in the plugin settings.");
        }

        var program = ChannelDefinition.CreateProgram(broadcast);
        lock (_lock)
        {
            if (_active.TryGetValue(broadcast.Id, out var running))
            {
                return running.Timer.Id;
            }

            var name = _fileSystem.GetValidFilename(string.Format(CultureInfo.InvariantCulture, "{0} {1:yyyy-MM-dd HH-mm-ss}", program.Name, DateTime.Now));
            name = Path.GetFileName(name);
            if (Directory.Exists(Path.Combine(RecordingsRoot(), name)))
            {
                // Two channels with the same title, started in the same second.
                name += " (" + broadcast.Slot.ToString(CultureInfo.InvariantCulture) + ")";
            }

            // A folder per recording: Jellyfin merges similar files in one folder into a single item.
            var folder = Path.Combine(RecordingsRoot(), name);
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, name + ".ts");

            var timer = new TimerInfo
            {
                Id = Guid.NewGuid().ToString("N"),
                ChannelId = ChannelDefinition.ChannelId(broadcast.Slot),
                ProgramId = program.Id,
                Name = program.Name,
                StartDate = DateTime.UtcNow,
                EndDate = program.EndDate,
                Status = RecordingStatus.InProgress
            };
            var active = new Active(timer, new CancellationTokenSource());
            _active[broadcast.Id] = active;
            _ = Task.Run(() => RecordAsync(active, broadcast, path, name));
            return timer.Id;
        }
    }

    /// <summary>
    /// Stops a recording. The file is kept.
    /// </summary>
    /// <param name="timerId">The timer id.</param>
    public void Stop(string timerId)
    {
        lock (_lock)
        {
            foreach (var (key, active) in _active)
            {
                if (active.Timer.Id == timerId)
                {
                    active.Cancellation.Cancel();
                    _active.Remove(key);
                    break;
                }
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_lock)
        {
            foreach (var active in _active.Values)
            {
                active.Cancellation.Cancel();
            }

            _active.Clear();
        }
    }

    // Locked metadata keeps Jellyfin from sending the stream title to online databases.
    private static void WriteMetadata(string path, string title)
    {
        using var writer = XmlWriter.Create(Path.ChangeExtension(path, ".nfo"), new XmlWriterSettings { Indent = true });
        writer.WriteStartElement("movie");
        writer.WriteElementString("title", title);
        writer.WriteElementString("lockdata", "true");
        writer.WriteEndElement();
    }

    private string RecordingsRoot()
    {
        var configured = _configuration.GetConfiguration<LiveTvOptions>("livetv").RecordingPath;
        return string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(_configuration.CommonApplicationPaths.DataPath, "livetv", "recordings")
            : configured;
    }

    private async Task RecordAsync(Active active, Broadcast broadcast, string path, string title)
    {
        try
        {
            _logger.LogInformation("LiveCam recording started: {Path}", path);
            WriteMetadata(path, title);
            var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 81920, true);
            await using (file.ConfigureAwait(false))
            {
                // Makes sure the "Recordings" library exists.
                await _services.GetRequiredService<IRecordingsManager>().CreateRecordingFolders().ConfigureAwait(false);
                var drive = new DriveInfo(Path.GetFullPath(path));
                await StreamRecorder.CopyAsync(broadcast.Buffer, file, () => drive.AvailableFreeSpace > MinimumFreeBytes, active.Cancellation.Token).ConfigureAwait(false);
            }

            _logger.LogInformation("LiveCam recording finished: {Path}", path);
            _libraryMonitor.ReportFileSystemChanged(path);
        }
#pragma warning disable CA1031 // A failed recording must not affect the broadcast or the server.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _logger.LogError(ex, "LiveCam recording failed: {Path}", path);
        }
        finally
        {
            lock (_lock)
            {
                if (_active.TryGetValue(broadcast.Id, out var current) && ReferenceEquals(current, active))
                {
                    _active.Remove(broadcast.Id);
                }
            }

            active.Cancellation.Dispose();
        }
    }

    private sealed record Active(TimerInfo Timer, CancellationTokenSource Cancellation);
}
