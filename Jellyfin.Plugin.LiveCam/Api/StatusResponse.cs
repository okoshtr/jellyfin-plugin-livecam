using System;

namespace Jellyfin.Plugin.LiveCam.Api;

/// <summary>
/// State shown on the broadcast page. Deliberately contains no stream ids.
/// </summary>
/// <param name="Live">Whether a broadcast is running.</param>
/// <param name="OnAir">Whether the channel is visible to viewers.</param>
/// <param name="Mine">Whether the caller started it.</param>
/// <param name="CanStop">Whether the caller may stop it.</param>
/// <param name="BroadcastId">The id, only for the owner or an administrator.</param>
/// <param name="StartedUtc">The start time.</param>
/// <param name="Viewers">How many sessions are playing the channel.</param>
/// <param name="MaxQuality">The highest allowed resolution.</param>
/// <param name="MaxFps">The highest allowed frame rate.</param>
/// <param name="RecordingAllowed">Whether users may record.</param>
/// <param name="Recording">Whether a recording is running.</param>
public record StatusResponse(bool Live, bool OnAir, bool Mine, bool CanStop, string? BroadcastId, DateTime? StartedUtc, int Viewers, int MaxQuality, int MaxFps, bool RecordingAllowed, bool Recording);
