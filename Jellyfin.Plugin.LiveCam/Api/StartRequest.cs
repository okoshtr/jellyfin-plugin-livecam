namespace Jellyfin.Plugin.LiveCam.Api;

/// <summary>
/// Request to start a broadcast.
/// </summary>
public class StartRequest
{
    /// <summary>Gets or sets the title.</summary>
    public string? Title { get; set; }

    /// <summary>Gets or sets the requested quality preset (480, 720, 1080).</summary>
    public int Quality { get; set; } = 720;

    /// <summary>Gets or sets the MediaRecorder mime type.</summary>
    public string MimeType { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the recording has audio.</summary>
    public bool HasAudio { get; set; }

    /// <summary>Gets or sets the camera width.</summary>
    public int Width { get; set; }

    /// <summary>Gets or sets the camera height.</summary>
    public int Height { get; set; }
}
