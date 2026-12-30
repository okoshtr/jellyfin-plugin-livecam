using System;
using System.Threading.Tasks;
using Jellyfin.Plugin.LiveCam.Broadcasting;

namespace Jellyfin.Plugin.LiveCam.LiveTv;

/// <summary>
/// Makes the Live TV channels appear and disappear.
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
    /// Shows a message to the active sessions of other users who may watch Live TV.
    /// </summary>
    /// <param name="text">The message.</param>
    /// <param name="senderId">The broadcasting user, who is left out.</param>
    /// <returns>A task.</returns>
    Task AnnounceAsync(string text, Guid senderId);

    /// <summary>
    /// Counts the sessions that are playing a channel.
    /// </summary>
    /// <param name="slot">The channel.</param>
    /// <returns>The number of viewers.</returns>
    int CountViewers(int slot);

    /// <summary>
    /// Stops playback for all viewers of a channel, then removes it and its programme.
    /// </summary>
    /// <param name="slot">The channel.</param>
    /// <returns>A task.</returns>
    Task RemoveAsync(int slot);
}
