using System;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.LiveCam.LiveTv;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.LiveCam.Broadcasting;

/// <summary>
/// Watches the broadcast while the server runs, ends it on shutdown and removes leftovers on startup.
/// </summary>
public class BroadcastLifetimeService : BackgroundService
{
    private readonly BroadcastManager _manager;
    private readonly IChannelPublisher _publisher;
    private readonly ILogger<BroadcastLifetimeService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="BroadcastLifetimeService"/> class.
    /// </summary>
    /// <param name="manager">The broadcast manager.</param>
    /// <param name="publisher">The channel publisher.</param>
    /// <param name="logger">The logger.</param>
    public BroadcastLifetimeService(BroadcastManager manager, IChannelPublisher publisher, ILogger<BroadcastLifetimeService> logger)
    {
        _manager = manager;
        _publisher = publisher;
        _logger = logger;
    }

    /// <inheritdoc />
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken).ConfigureAwait(false);
        var broadcast = _manager.Current;
        if (broadcast is not null)
        {
            await _manager.StopAsync(broadcast, "server shutdown").ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var cleaned = false;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                if (!cleaned)
                {
                    // A channel left behind by a crash. The library may not be ready on the first tries.
                    if (_manager.Current is null)
                    {
                        await _publisher.RemoveAsync().ConfigureAwait(false);
                    }

                    cleaned = true;
                }

                var timeout = Math.Clamp(Plugin.Instance?.Configuration.IdleTimeoutSeconds ?? 30, 15, 300);
                await _manager.CheckAsync(TimeSpan.FromSeconds(timeout)).ConfigureAwait(false);
            }
#pragma warning disable CA1031 // The watchdog must survive any error.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                _logger.LogError(ex, "LiveCam watchdog failed");
            }
        }
    }
}
