using System.Threading.Tasks;

namespace Jellyfin.Plugin.LiveCam.Broadcasting;

/// <summary>
/// Starts encoders.
/// </summary>
public interface IEncoderFactory
{
    /// <summary>
    /// Replaces a hardware encoder that does not work on this machine with the software encoder.
    /// </summary>
    /// <param name="settings">The wanted settings.</param>
    /// <returns>The settings to use.</returns>
    Task<EncoderSettings> ResolveAsync(EncoderSettings settings);

    /// <summary>
    /// Starts an encoder writing into <paramref name="output"/>.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="output">The buffer receiving the MPEG-TS output.</param>
    /// <returns>The encoder.</returns>
    IEncoder Start(EncoderSettings settings, TsRingBuffer output);
}
