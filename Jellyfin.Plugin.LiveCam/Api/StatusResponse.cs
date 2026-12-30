using System.Collections.Generic;

namespace Jellyfin.Plugin.LiveCam.Api;

/// <summary>
/// State shown on the broadcast page. Deliberately contains no stream ids.
/// </summary>
/// <param name="Full">Whether no further broadcast can start.</param>
/// <param name="OnAir">Whether the channel of the asked broadcast is visible to viewers.</param>
/// <param name="Viewers">How many sessions are playing it.</param>
/// <param name="Recording">Whether it is being recorded.</param>
/// <param name="MaxQuality">The highest allowed resolution.</param>
/// <param name="MaxFps">The highest allowed frame rate.</param>
/// <param name="RecordingAllowed">Whether users may record.</param>
/// <param name="Broadcasts">All running broadcasts.</param>
public record StatusResponse(bool Full, bool OnAir, int Viewers, bool Recording, int MaxQuality, int MaxFps, bool RecordingAllowed, IReadOnlyList<RunningBroadcast> Broadcasts);
