namespace Jellyfin.Plugin.LiveCam.Broadcasting;

/// <summary>
/// What the encoder needs to know. Contains no free text from users.
/// </summary>
/// <param name="InputFormat">The ffmpeg input format, "webm" or "mp4".</param>
/// <param name="HasAudio">Whether the input carries an audio track.</param>
/// <param name="Width">The output width (even).</param>
/// <param name="Height">The output height (even).</param>
/// <param name="VideoBitrate">The output video bitrate in bit/s.</param>
/// <param name="Fps">The output frame rate.</param>
/// <param name="Encoder">One of <see cref="VideoEncoders"/>.</param>
public sealed record EncoderSettings(string InputFormat, bool HasAudio, int Width, int Height, int VideoBitrate, int Fps = 30, string Encoder = VideoEncoders.Software);
