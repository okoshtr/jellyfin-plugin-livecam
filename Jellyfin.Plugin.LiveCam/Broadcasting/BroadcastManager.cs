using System;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.LiveCam.LiveTv;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.LiveCam.Broadcasting;

/// <summary>
/// Owns the single active broadcast.
/// </summary>
public sealed class BroadcastManager : IAsyncDisposable
{
#pragma warning disable CA2213 // Deliberately not disposed: late chunk requests may still be waiting on it.
    private readonly SemaphoreSlim _lock = new(1, 1);
#pragma warning restore CA2213
    private readonly IEncoderFactory _encoderFactory;
    private readonly IChannelPublisher _publisher;
    private readonly ILogger<BroadcastManager> _logger;
    private volatile Broadcast? _current;

    /// <summary>
    /// Initializes a new instance of the <see cref="BroadcastManager"/> class.
    /// </summary>
    /// <param name="encoderFactory">The encoder factory.</param>
    /// <param name="publisher">The channel publisher.</param>
    /// <param name="logger">The logger.</param>
    public BroadcastManager(IEncoderFactory encoderFactory, IChannelPublisher publisher, ILogger<BroadcastManager> logger)
    {
        _encoderFactory = encoderFactory;
        _publisher = publisher;
        _logger = logger;
    }

    /// <summary>
    /// Gets the active broadcast, if any.
    /// </summary>
    public Broadcast? Current => _current;

    /// <summary>
    /// Gets how many sessions are watching.
    /// </summary>
    public int Viewers => _current is null ? 0 : _publisher.CountViewers();

    /// <summary>
    /// Starts a broadcast.
    /// </summary>
    /// <param name="ownerId">The broadcasting user.</param>
    /// <param name="title">The title.</param>
    /// <param name="settings">The encoder settings.</param>
    /// <returns>The broadcast, or null if one is already running.</returns>
    public async Task<Broadcast?> StartAsync(Guid ownerId, string title, EncoderSettings settings)
    {
        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_current is not null)
            {
                return null;
            }

            settings = await _encoderFactory.ResolveAsync(settings).ConfigureAwait(false);
            var broadcast = new Broadcast(ownerId, title, settings, _encoderFactory, TimeProvider.System);
            _current = broadcast;
            _logger.LogInformation("LiveCam broadcast started by user {UserId} at {Width}x{Height}, {Fps} fps, {Encoder}", ownerId, settings.Width, settings.Height, settings.Fps, settings.Encoder);
            return broadcast;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Ends a broadcast and removes the channel.
    /// </summary>
    /// <param name="broadcast">The broadcast; nothing happens if it is no longer the active one.</param>
    /// <param name="reason">Why, for the log.</param>
    /// <returns>A task.</returns>
    public async Task StopAsync(Broadcast broadcast, string reason)
    {
        ArgumentNullException.ThrowIfNull(broadcast);

        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!ReferenceEquals(_current, broadcast))
            {
                return;
            }

            _logger.LogInformation("LiveCam broadcast ended: {Reason}", reason);
            await broadcast.DisposeAsync().ConfigureAwait(false);
            await _publisher.RemoveAsync().ConfigureAwait(false);
            _current = null;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Publishes the channel once video is available and ends broadcasts that died or went silent.
    /// </summary>
    /// <param name="idleTimeout">How long a broadcast may receive nothing.</param>
    /// <returns>A task.</returns>
    public async Task CheckAsync(TimeSpan idleTimeout)
    {
        var broadcast = _current;
        if (broadcast is null)
        {
            return;
        }

        if (broadcast.EncoderExited)
        {
            await StopAsync(broadcast, "the encoder stopped").ConfigureAwait(false);
        }
        else if (broadcast.Idle > idleTimeout)
        {
            await StopAsync(broadcast, "no data from the broadcaster").ConfigureAwait(false);
        }
        else if (broadcast.Buffer.HasKeyFrame)
        {
            await _lock.WaitAsync().ConfigureAwait(false);
            try
            {
                if (ReferenceEquals(_current, broadcast))
                {
                    // Idempotent; also restores the channel if a guide refresh raced with the start.
                    await _publisher.PublishAsync(broadcast).ConfigureAwait(false);
                    if (broadcast.Announcement is { } announcement)
                    {
                        broadcast.Announcement = null;
                        await _publisher.AnnounceAsync(announcement, broadcast.OwnerId).ConfigureAwait(false);
                    }
                }
            }
            finally
            {
                _lock.Release();
            }
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        var broadcast = _current;
        if (broadcast is not null)
        {
            await broadcast.DisposeAsync().ConfigureAwait(false);
        }
    }
}
