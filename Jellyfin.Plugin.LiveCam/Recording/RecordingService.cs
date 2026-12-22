using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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
    private Active? _active;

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

    /// <summary>
    /// Gets a value indicating whether a recording is running.
    /// </summary>
    public bool IsRecording
    {
        get
        {
            lock (_lock)
            {
                return _active is not null;
            }
        }
    }

    private static bool Allowed => Plugin.Instance?.Configuration.AllowRecording ?? false;

    /// <summary>
    /// Gets the running recording as a Jellyfin timer.
    /// </summary>
    /// <returns>No or one timer.</returns>
    public IReadOnlyList<TimerInfo> GetTimers()
    {
        lock (_lock)
        {
            return _active is null ? [] : [_active.Timer];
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
            if (_active is not null)
            {
                return _active.Timer.Id;
            }

            var name = _fileSystem.GetValidFilename(string.Format(CultureInfo.InvariantCulture, "{0} {1:yyyy-MM-dd HH-mm-ss}", program.Name, DateTime.Now));
            name = Path.GetFileName(name);

            // A folder per recording: Jellyfin merges similar files in one folder into a single item.
            var folder = Path.Combine(RecordingsRoot(), name);
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, name + ".ts");

            var timer = new TimerInfo
            {
                Id = Guid.NewGuid().ToString("N"),
                ChannelId = ChannelDefinition.ChannelId,
                ProgramId = program.Id,
                Name = program.Name,
                StartDate = DateTime.UtcNow,
                EndDate = program.EndDate,
                Status = RecordingStatus.InProgress
            };
            var active = new Active(timer, new CancellationTokenSource());
            _active = active;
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
            if (_active is not null && _active.Timer.Id == timerId)
            {
                _active.Cancellation.Cancel();
                _active = null;
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_lock)
        {
            _active?.Cancellation.Cancel();
            _active = null;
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
                if (ReferenceEquals(_active, active))
                {
                    _active = null;
                }
            }

            active.Cancellation.Dispose();
        }
    }

    private sealed record Active(TimerInfo Timer, CancellationTokenSource Cancellation);
}
