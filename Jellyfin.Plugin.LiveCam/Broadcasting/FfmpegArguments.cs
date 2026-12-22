using System.Collections.Generic;
using System.Globalization;

namespace Jellyfin.Plugin.LiveCam.Broadcasting;

/// <summary>
/// Builds the ffmpeg argument list: browser recording on stdin, H.264/AAC MPEG-TS on stdout.
/// </summary>
public static class FfmpegArguments
{
    /// <summary>
    /// Builds the argument list.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <returns>The arguments, one per entry. They are never passed through a shell.</returns>
    public static IReadOnlyList<string> Build(EncoderSettings settings)
    {
        var args = new List<string>
        {
            "-hide_banner", "-loglevel", "warning",
            "-fflags", "+genpts",
            "-analyzeduration", "1000000", "-probesize", "1000000",
            "-f", settings.InputFormat, "-i", "pipe:0"
        };

        if (!settings.HasAudio)
        {
            args.AddRange(["-f", "lavfi", "-i", "anullsrc=r=48000:cl=stereo"]);
        }

        var filter = string.Format(
            CultureInfo.InvariantCulture,
            "fps=30,scale={0}:{1}:force_original_aspect_ratio=decrease,pad={0}:{1}:(ow-iw)/2:(oh-ih)/2,setsar=1,format=yuv420p",
            settings.Width,
            settings.Height);
        var bitrate = settings.VideoBitrate.ToString(CultureInfo.InvariantCulture);

        args.AddRange(
        [
            "-map", "0:v:0", "-map", settings.HasAudio ? "0:a:0" : "1:a:0",
            "-vf", filter,
            "-c:v", "libx264", "-preset", "veryfast", "-tune", "zerolatency",
            "-b:v", bitrate, "-maxrate", bitrate,
            "-bufsize", (settings.VideoBitrate * 2).ToString(CultureInfo.InvariantCulture),
            "-g", "60", "-keyint_min", "60", "-sc_threshold", "0",
            "-c:a", "aac", "-b:a", "128k", "-ar", "48000", "-ac", "2"
        ]);

        if (settings.HasAudio)
        {
            args.AddRange(["-af", "aresample=async=1000"]);
        }
        else
        {
            // The silent source never ends on its own.
            args.Add("-shortest");
        }

        args.AddRange(["-muxdelay", "0", "-muxpreload", "0", "-flush_packets", "1", "-f", "mpegts", "pipe:1"]);
        return args;
    }
}
