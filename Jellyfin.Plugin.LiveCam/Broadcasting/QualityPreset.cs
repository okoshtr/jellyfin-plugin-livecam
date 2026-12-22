namespace Jellyfin.Plugin.LiveCam.Broadcasting;

/// <summary>
/// A quality preset.
/// </summary>
/// <param name="Height">The nominal height.</param>
/// <param name="MaxWidth">The largest output width.</param>
/// <param name="VideoBitrate">The output video bitrate in bit/s.</param>
public sealed record QualityPreset(int Height, int MaxWidth, int VideoBitrate)
{
    /// <summary>
    /// Gets the preset for a requested height, limited by the configured maximum.
    /// </summary>
    /// <param name="requested">The requested height.</param>
    /// <param name="max">The configured maximum height.</param>
    /// <returns>The preset.</returns>
    public static QualityPreset Get(int requested, int max)
    {
        var height = System.Math.Min(requested, max);
        return height switch
        {
            >= 1080 => new QualityPreset(1080, 1920, 5_000_000),
            >= 720 => new QualityPreset(720, 1280, 3_000_000),
            _ => new QualityPreset(480, 854, 1_500_000)
        };
    }
}
