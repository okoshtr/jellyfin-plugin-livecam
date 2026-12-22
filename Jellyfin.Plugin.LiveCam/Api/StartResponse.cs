namespace Jellyfin.Plugin.LiveCam.Api;

/// <summary>
/// A started broadcast.
/// </summary>
/// <param name="Id">The id used to send chunks and to stop.</param>
/// <param name="Width">The output width.</param>
/// <param name="Height">The output height.</param>
/// <param name="Fps">The output frame rate.</param>
/// <param name="Encoder">The encoder in use.</param>
/// <param name="BitrateKbps">The output video bitrate.</param>
public record StartResponse(string Id, int Width, int Height, int Fps, string Encoder, int BitrateKbps);
