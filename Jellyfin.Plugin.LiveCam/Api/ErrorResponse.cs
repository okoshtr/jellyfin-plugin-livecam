namespace Jellyfin.Plugin.LiveCam.Api;

/// <summary>
/// An error with a machine readable code the page translates.
/// </summary>
/// <param name="Code">The code.</param>
public record ErrorResponse(string Code);
