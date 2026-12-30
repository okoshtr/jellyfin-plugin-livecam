using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.LiveCam.Broadcasting;
using Jellyfin.Plugin.LiveCam.Recording;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.LiveTv;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.MediaInfo;

namespace Jellyfin.Plugin.LiveCam.LiveTv;

/// <summary>
/// The Live TV service offering one channel per running broadcast.
/// </summary>
public class LiveCamTvService : ILiveTvService, ISupportsDirectStreamProvider, ISupportsNewTimerIds
{
    private readonly BroadcastManager _manager;
    private readonly IServerApplicationHost _appHost;
    private readonly RecordingService _recordings;

    /// <summary>
    /// Initializes a new instance of the <see cref="LiveCamTvService"/> class.
    /// </summary>
    /// <param name="manager">The broadcast manager.</param>
    /// <param name="appHost">The application host.</param>
    /// <param name="recordings">The recorder.</param>
    public LiveCamTvService(BroadcastManager manager, IServerApplicationHost appHost, RecordingService recordings)
    {
        _manager = manager;
        _appHost = appHost;
        _recordings = recordings;
    }

    private IEnumerable<Broadcast> Live => _manager.Broadcasts.Where(b => b.Buffer.HasKeyFrame);

    /// <inheritdoc />
    public string Name => ChannelDefinition.ServiceName;

    /// <inheritdoc />
    public string HomePageUrl => "https://github.com/okoshtr/jellyfin-plugin-livecam";

    /// <inheritdoc />
    public Task<IEnumerable<ChannelInfo>> GetChannelsAsync(CancellationToken cancellationToken)
        => Task.FromResult<IEnumerable<ChannelInfo>>(Live.Select(ChannelDefinition.CreateChannel).ToList());

    /// <inheritdoc />
    public Task<IEnumerable<ProgramInfo>> GetProgramsAsync(string channelId, DateTime startDateUtc, DateTime endDateUtc, CancellationToken cancellationToken)
        => Task.FromResult<IEnumerable<ProgramInfo>>(
            Live.Where(b => ChannelDefinition.ChannelId(b.Slot) == channelId).Select(ChannelDefinition.CreateProgram).ToList());

    /// <inheritdoc />
    public Task<List<MediaSourceInfo>> GetChannelStreamMediaSources(string channelId, CancellationToken cancellationToken)
        => Task.FromResult(new List<MediaSourceInfo> { CreateMediaSource(On(channelId)) });

    /// <inheritdoc />
    public Task<ILiveStream> GetChannelStreamWithDirectStreamProvider(string channelId, string streamId, List<ILiveStream> currentLiveStreams, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(currentLiveStreams);

        var broadcast = On(channelId);
        var sourceId = SourceId(broadcast);
        var existing = currentLiveStreams.OfType<LiveCamLiveStream>()
            .FirstOrDefault(s => s.EnableStreamSharing && s.OriginalStreamId == sourceId);
        if (existing is not null)
        {
            existing.ConsumerCount++;
            return Task.FromResult<ILiveStream>(existing);
        }

        return Task.FromResult<ILiveStream>(new LiveCamLiveStream(broadcast, CreateMediaSource(broadcast), _appHost.GetApiUrlForLocalAccess()));
    }

    /// <inheritdoc />
    public Task<MediaSourceInfo> GetChannelStream(string channelId, string streamId, CancellationToken cancellationToken)
        => throw new NotSupportedException();

    /// <inheritdoc />
    public Task CloseLiveStream(string id, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task ResetTuner(string id, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task<IEnumerable<TimerInfo>> GetTimersAsync(CancellationToken cancellationToken)
        => Task.FromResult<IEnumerable<TimerInfo>>(_recordings.GetTimers());

    /// <inheritdoc />
    public Task<IEnumerable<SeriesTimerInfo>> GetSeriesTimersAsync(CancellationToken cancellationToken)
        => Task.FromResult<IEnumerable<SeriesTimerInfo>>([]);

    /// <inheritdoc />
    public Task<SeriesTimerInfo> GetNewTimerDefaultsAsync(CancellationToken cancellationToken, ProgramInfo? program = null)
        => Task.FromResult(new SeriesTimerInfo());

    /// <inheritdoc />
    public Task<string> CreateTimer(TimerInfo info, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(info);

        // Jellyfin passes the channel either by its own id or through the programme.
        var broadcast = Live.FirstOrDefault(b => ChannelDefinition.ChannelId(b.Slot) == info.ChannelId)
            ?? Live.FirstOrDefault(b => ChannelDefinition.CreateProgram(b).Id == info.ProgramId)
            ?? throw new FileNotFoundException("LiveCam is not broadcasting on this channel.");
        return Task.FromResult(_recordings.Start(info, broadcast));
    }

    /// <inheritdoc />
    public Task CreateTimerAsync(TimerInfo info, CancellationToken cancellationToken)
        => CreateTimer(info, cancellationToken);

    /// <inheritdoc />
    public Task<string> CreateSeriesTimer(SeriesTimerInfo info, CancellationToken cancellationToken)
        => throw new NotSupportedException("LiveCam does not support series recordings.");

    /// <inheritdoc />
    public Task CreateSeriesTimerAsync(SeriesTimerInfo info, CancellationToken cancellationToken)
        => throw new NotSupportedException("LiveCam does not support series recordings.");

    /// <inheritdoc />
    public Task UpdateTimerAsync(TimerInfo updatedTimer, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task UpdateSeriesTimerAsync(SeriesTimerInfo info, CancellationToken cancellationToken)
        => throw new NotSupportedException("LiveCam does not support series recordings.");

    /// <inheritdoc />
    public Task CancelTimerAsync(string timerId, CancellationToken cancellationToken)
    {
        _recordings.Stop(timerId);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task CancelSeriesTimerAsync(string timerId, CancellationToken cancellationToken) => Task.CompletedTask;

    // Unique per broadcast: Jellyfin caches probe results under this id.
    private static string SourceId(Broadcast broadcast) => "livecam" + broadcast.Id;

    private Broadcast On(string channelId)
        => Live.FirstOrDefault(b => ChannelDefinition.ChannelId(b.Slot) == channelId)
            ?? throw new FileNotFoundException("LiveCam is not broadcasting on this channel.");

    private static MediaSourceInfo CreateMediaSource(Broadcast broadcast) => new()
    {
        Id = SourceId(broadcast),
        Name = ChannelDefinition.NameOf(broadcast),
        Protocol = MediaProtocol.Http,
        Container = "ts",
        RequiresOpening = true,
        RequiresClosing = true,
        IsInfiniteStream = true,
        SupportsDirectPlay = false,
        SupportsDirectStream = true,
        SupportsTranscoding = true,
        SupportsProbing = true,
        IsRemote = false
    };
}
