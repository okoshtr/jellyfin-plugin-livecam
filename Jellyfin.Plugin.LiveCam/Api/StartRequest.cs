namespace Jellyfin.Plugin.LiveCam.Api;

/// <summary>
/// Request to start a broadcast.
/// </summary>
public class StartRequest
{
    /// <summary>Gets or sets the title.</summary>
    public string? Title { get; set; }

    /// <summary>Gets or sets the requested quality preset (480 to 2160).</summary>
    public int Quality { get; set; } = 720;

    /// <summary>Gets or sets the requested frame rate.</summary>
    public int Fps { get; set; } = 30;

    /// <summary>Gets or sets the wanted video bitrate in kbit/s, or 0 to choose automatically.</summary>
    public int BitrateKbps { get; set; }

    /// <summary>Gets or sets a value indicating whether to tell active users about the broadcast.</summary>
    public bool Notify { get; set; }

    /// <summary>Gets or sets the broadcaster's language, used for that message.</summary>
    public string Language { get; set; } = "en";

    /// <summary>Gets or sets the MediaRecorder mime type.</summary>
    public string MimeType { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the recording has audio.</summary>
    public bool HasAudio { get; set; }

    /// <summary>Gets or sets the camera width.</summary>
    public int Width { get; set; }

    /// <summary>Gets or sets the camera height.</summary>
    public int Height { get; set; }
}
