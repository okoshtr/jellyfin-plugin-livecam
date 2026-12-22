using System.Threading.Tasks;
using Jellyfin.Plugin.LiveCam.Broadcasting;

namespace Jellyfin.Plugin.LiveCam.LiveTv;

/// <summary>
/// Makes the Live TV channel appear and disappear.
/// </summary>
public interface IChannelPublisher
{
    /// <summary>
    /// Creates the channel and its current programme, if they do not exist yet.
    /// </summary>
    /// <param name="broadcast">The broadcast.</param>
    /// <returns>A task.</returns>
    Task PublishAsync(Broadcast broadcast);

    /// <summary>
    /// Counts the sessions that are playing the channel.
    /// </summary>
    /// <returns>The number of viewers.</returns>
    int CountViewers();

    /// <summary>
    /// Stops playback for all viewers, then removes the channel and its programme.
    /// </summary>
    /// <returns>A task.</returns>
    Task RemoveAsync();
}
