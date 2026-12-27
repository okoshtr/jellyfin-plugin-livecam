using System.Collections.Generic;

namespace Jellyfin.Plugin.LiveCam.Broadcasting;

/// <summary>
/// The selectable H.264 encoders.
/// </summary>
public static class VideoEncoders
{
    /// <summary>The first graphics card encoder that works, otherwise the processor.</summary>
    public const string Auto = "auto";

    /// <summary>No encoding: the incoming H.264 picture is passed on unchanged.</summary>
    public const string Copy = "copy";

    /// <summary>libx264 on the processor.</summary>
    public const string Software = "software";

    /// <summary>NVIDIA NVENC.</summary>
    public const string Nvenc = "nvenc";

    /// <summary>Intel Quick Sync.</summary>
    public const string Qsv = "qsv";

    /// <summary>AMD AMF.</summary>
    public const string Amf = "amf";

    /// <summary>Gets the graphics card encoders in the order in which "auto" tries them.</summary>
    public static IReadOnlyList<string> Hardware { get; } = [Nvenc, Qsv, Amf];
}
