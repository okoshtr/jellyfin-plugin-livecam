namespace Jellyfin.Plugin.LiveCam.Broadcasting;

/// <summary>
/// Starts encoders.
/// </summary>
public interface IEncoderFactory
{
    /// <summary>
    /// Starts an encoder writing into <paramref name="output"/>.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="output">The buffer receiving the MPEG-TS output.</param>
    /// <returns>The encoder.</returns>
    IEncoder Start(EncoderSettings settings, TsRingBuffer output);
}
