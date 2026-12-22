using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.LiveCam.Broadcasting;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;

namespace Jellyfin.Plugin.LiveCam.LiveTv;

/// <summary>
/// What Jellyfin reads from when clients watch. Shared by all viewers of one broadcast.
/// </summary>
#pragma warning disable CA1711 // Named after the Jellyfin interface.
public sealed class LiveCamLiveStream : ILiveStream, IDirectStreamProvider
#pragma warning restore CA1711
{
    private readonly Broadcast _broadcast;

    /// <summary>
    /// Initializes a new instance of the <see cref="LiveCamLiveStream"/> class.
    /// </summary>
    /// <param name="broadcast">The broadcast.</param>
    /// <param name="mediaSource">The media source without path.</param>
    /// <param name="localApiUrl">The server URL as seen from this machine.</param>
    public LiveCamLiveStream(Broadcast broadcast, MediaSourceInfo mediaSource, string localApiUrl)
    {
        ArgumentNullException.ThrowIfNull(mediaSource);

        _broadcast = broadcast;
        UniqueId = Guid.NewGuid().ToString("N");
        mediaSource.Path = localApiUrl + "/LiveTv/LiveStreamFiles/" + UniqueId + "/stream.ts";
        MediaSource = mediaSource;
        OriginalStreamId = mediaSource.Id;
        ConsumerCount = 1;
    }

    /// <inheritdoc />
    public int ConsumerCount { get; set; }

    /// <inheritdoc />
    public string OriginalStreamId { get; set; }

    /// <inheritdoc />
    public string TunerHostId => string.Empty;

    /// <inheritdoc />
    public bool EnableStreamSharing { get; private set; } = true;

    /// <inheritdoc />
    public MediaSourceInfo MediaSource { get; set; }

    /// <inheritdoc />
    public string UniqueId { get; }

    /// <inheritdoc />
    public Task Open(CancellationToken openCancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task Close()
    {
        EnableStreamSharing = false;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Stream GetStream() => new RingBufferReadStream(_broadcast.Buffer);

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
