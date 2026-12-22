using System;

namespace Jellyfin.Plugin.LiveCam.Broadcasting;

/// <summary>
/// A resolution preset.
/// </summary>
/// <param name="Height">The nominal height.</param>
/// <param name="MaxWidth">The largest output width.</param>
/// <param name="BaseBitrate">The output video bitrate at 30 fps in bit/s.</param>
public sealed record QualityPreset(int Height, int MaxWidth, int BaseBitrate)
{
    /// <summary>
    /// Gets the preset for a requested height, limited by the configured maximum.
    /// </summary>
    /// <param name="requested">The requested height.</param>
    /// <param name="max">The configured maximum height.</param>
    /// <returns>The preset.</returns>
    public static QualityPreset Get(int requested, int max)
    {
        return Math.Min(requested, max) switch
        {
            >= 2160 => new QualityPreset(2160, 3840, 20_000_000),
            >= 1440 => new QualityPreset(1440, 2560, 10_000_000),
            >= 1080 => new QualityPreset(1080, 1920, 5_000_000),
            >= 720 => new QualityPreset(720, 1280, 3_000_000),
            _ => new QualityPreset(480, 854, 1_500_000)
        };
    }

    /// <summary>
    /// Gets the output bitrate for a frame rate. It grows slower than the frame rate.
    /// </summary>
    /// <param name="fps">The frame rate.</param>
    /// <returns>The bitrate in bit/s.</returns>
    public int Bitrate(int fps) => fps > 60 ? BaseBitrate / 4 * 9 : fps > 30 ? BaseBitrate / 2 * 3 : BaseBitrate;
}
