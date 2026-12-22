namespace Jellyfin.Plugin.LiveCam.Api;

/// <summary>
/// A started broadcast.
/// </summary>
/// <param name="Id">The id used to send chunks and to stop.</param>
public record StartResponse(string Id);
