namespace Jellyfin.Plugin.LiveCam.Broadcasting;

/// <summary>
/// The selectable H.264 encoders.
/// </summary>
public static class VideoEncoders
{
    /// <summary>libx264 on the processor.</summary>
    public const string Software = "software";

    /// <summary>NVIDIA NVENC.</summary>
    public const string Nvenc = "nvenc";

    /// <summary>Intel Quick Sync.</summary>
    public const string Qsv = "qsv";

    /// <summary>AMD AMF.</summary>
    public const string Amf = "amf";
}
