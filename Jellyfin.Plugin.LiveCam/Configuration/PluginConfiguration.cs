using System;
using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.LiveCam.Configuration;

/// <summary>
/// Plugin settings, editable by administrators.
/// </summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>
    /// Gets or sets the name of the Live TV channel.
    /// </summary>
    public string ChannelName { get; set; } = "LiveCam";

    /// <summary>
    /// Gets or sets the channel image as base64 encoded PNG or JPEG. Empty means the built-in image.
    /// </summary>
    public string ChannelImage { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the highest resolution a broadcaster may use (480, 720, 1080, 1440 or 2160).
    /// </summary>
    public int MaxResolution { get; set; } = 2160;

    /// <summary>
    /// Gets or sets the highest frame rate a broadcaster may use (30, 60 or 120).
    /// </summary>
    public int MaxFps { get; set; } = 120;

    /// <summary>
    /// Gets or sets how many broadcasts may run at the same time (1 to 6), each on its own channel.
    /// </summary>
    public int MaxBroadcasts { get; set; } = 3;

    /// <summary>
    /// Gets or sets a value indicating whether users with Live TV recording rights may record a broadcast.
    /// </summary>
    public bool AllowRecording { get; set; }

    /// <summary>
    /// Gets or sets the H.264 encoder: "auto", "software", "nvenc", "qsv" or "amf". Empty until the settings are saved.
    /// </summary>
    public string EncoderMode { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the encoder chosen in versions before 0.5. A graphics card chosen there stays chosen; "software"
    /// was the default then and counts as automatic.
    /// </summary>
    public string VideoEncoder { get; set; } = "software";

    /// <summary>
    /// Gets or sets the ids of non-administrators who may broadcast. Administrators always may.
    /// </summary>
#pragma warning disable CA1819 // The XML serializer needs a settable array.
    public Guid[] BroadcasterUserIds { get; set; } = [];
#pragma warning restore CA1819

    /// <summary>
    /// Gets or sets a value indicating whether OBS may send to the server directly.
    /// </summary>
    public bool AllowObs { get; set; }

    /// <summary>
    /// Gets or sets the secret OBS has to present. Whoever knows it can broadcast while <see cref="AllowObs"/> is on.
    /// </summary>
    public string ObsKey { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets after how many seconds without data a broadcast is ended.
    /// </summary>
    public int IdleTimeoutSeconds { get; set; } = 30;
}
