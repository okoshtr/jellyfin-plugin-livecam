using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.LiveCam.LiveTv;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.LiveCam.Broadcasting;

/// <summary>
/// Owns the running broadcasts. Each uses a channel of its own.
/// </summary>
public sealed class BroadcastManager : IAsyncDisposable
{
    /// <summary>The highest number of channels that can be configured.</summary>
    public const int MaxSlots = 6;

#pragma warning disable CA2213 // Deliberately not disposed: late chunk requests may still be waiting on it.
    private readonly SemaphoreSlim _lock = new(1, 1);
#pragma warning restore CA2213
    private readonly IEncoderFactory _encoderFactory;
    private readonly IChannelPublisher _publisher;
    private readonly ILogger<BroadcastManager> _logger;
    private volatile Broadcast[] _broadcasts = []; // ordered by slot; replaced as a whole under the lock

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
    /// Gets the running broadcasts, ordered by channel.
    /// </summary>
    public IReadOnlyList<Broadcast> Broadcasts => Array.FindAll(_broadcasts, b => !b.Stopping);

    /// <summary>
    /// Finds a running broadcast.
    /// </summary>
    /// <param name="id">The broadcast id.</param>
    /// <returns>The broadcast, or null.</returns>
    public Broadcast? Find(string id) => Array.Find(_broadcasts, b => !b.Stopping && b.Id == id);

    /// <summary>
    /// Counts the sessions watching a broadcast.
    /// </summary>
    /// <param name="broadcast">The broadcast.</param>
    /// <returns>The number of viewers.</returns>
    public int Viewers(Broadcast broadcast)
    {
        ArgumentNullException.ThrowIfNull(broadcast);
        return _publisher.CountViewers(broadcast.Slot);
    }

    /// <summary>
    /// Starts a broadcast on the first free channel.
    /// </summary>
    /// <param name="ownerId">The broadcasting user.</param>
    /// <param name="title">The title.</param>
    /// <param name="settings">The encoder settings.</param>
    /// <param name="limit">How many broadcasts may run at once.</param>
    /// <returns>The broadcast, or null if all channels are taken.</returns>
    public async Task<Broadcast?> StartAsync(Guid ownerId, string title, EncoderSettings settings, int limit)
    {
        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_broadcasts.Length >= Math.Clamp(limit, 1, MaxSlots))
            {
                return null;
            }

            var slot = 1;
            while (Array.Exists(_broadcasts, b => b.Slot == slot))
            {
                slot++;
            }

            settings = await _encoderFactory.ResolveAsync(settings).ConfigureAwait(false);
            var broadcast = new Broadcast(ownerId, title, settings, _encoderFactory, TimeProvider.System) { Slot = slot };
            _broadcasts = [.. _broadcasts.Append(broadcast).OrderBy(b => b.Slot)];
            _logger.LogInformation("LiveCam broadcast {Slot} started by user {UserId} at {Width}x{Height}, {Fps} fps, {Encoder}", slot, ownerId, settings.Width, settings.Height, settings.Fps, settings.Encoder);
            return broadcast;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Ends a broadcast and removes its channel.
    /// </summary>
    /// <param name="broadcast">The broadcast; nothing happens if it is no longer running.</param>
    /// <param name="reason">Why, for the log.</param>
    /// <returns>A task.</returns>
    public async Task StopAsync(Broadcast broadcast, string reason)
    {
        ArgumentNullException.ThrowIfNull(broadcast);

        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (broadcast.Stopping || !_broadcasts.Contains(broadcast))
            {
                return;
            }

            broadcast.Stopping = true;
            _logger.LogInformation("LiveCam broadcast {Slot} ended: {Reason}", broadcast.Slot, reason);
            await broadcast.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }

        // Outside the lock, because this waits for the viewers: the other channels carry on meanwhile.
        try
        {
            await _publisher.RemoveAsync(broadcast.Slot).ConfigureAwait(false);
        }
        finally
        {
            await _lock.WaitAsync().ConfigureAwait(false);
            _broadcasts = Array.FindAll(_broadcasts, b => b != broadcast);
            _lock.Release();
        }
    }

    /// <summary>
    /// Publishes channels once video is available and ends broadcasts that died or went silent.
    /// </summary>
    /// <param name="idleTimeout">How long a broadcast may receive nothing.</param>
    /// <returns>A task.</returns>
    public Task CheckAsync(TimeSpan idleTimeout)
        => Task.WhenAll(Broadcasts.Select(broadcast => CheckAsync(broadcast, idleTimeout)));

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        foreach (var broadcast in _broadcasts)
        {
            await broadcast.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task CheckAsync(Broadcast broadcast, TimeSpan idleTimeout)
    {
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
                if (!broadcast.Stopping && _broadcasts.Contains(broadcast))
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
}
