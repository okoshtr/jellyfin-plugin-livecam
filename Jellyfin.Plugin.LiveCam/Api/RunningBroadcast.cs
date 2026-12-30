using System;

namespace Jellyfin.Plugin.LiveCam.Api;

/// <summary>
/// One running broadcast.
/// </summary>
/// <param name="Id">The id, only for the owner or an administrator.</param>
/// <param name="Channel">The name of its channel.</param>
/// <param name="Mine">Whether the caller started it.</param>
/// <param name="CanStop">Whether the caller may stop it.</param>
/// <param name="StartedUtc">The start time.</param>
public record RunningBroadcast(string? Id, string Channel, bool Mine, bool CanStop, DateTime StartedUtc);
