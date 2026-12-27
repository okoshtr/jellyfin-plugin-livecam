using System.Collections.Generic;
using System.Globalization;

namespace Jellyfin.Plugin.LiveCam.Broadcasting;

/// <summary>
/// Builds the ffmpeg argument list: browser recording on stdin, H.264/AAC MPEG-TS on stdout.
/// </summary>
public static class FfmpegArguments
{
    internal static string[] CodecArguments(string encoder) => encoder switch
    {
        VideoEncoders.Nvenc => ["-c:v", "h264_nvenc", "-preset", "p5", "-tune", "ll", "-rc", "cbr", "-profile:v", "high", "-bf", "0"],
        VideoEncoders.Qsv => ["-c:v", "h264_qsv", "-preset", "medium", "-profile:v", "high", "-bf", "0"],
        VideoEncoders.Amf => ["-c:v", "h264_amf", "-usage", "transcoding", "-quality", "quality", "-rc", "cbr", "-bf", "0"],
        _ => ["-c:v", "libx264", "-preset", "veryfast", "-tune", "zerolatency", "-profile:v", "high", "-sc_threshold", "0"]
    };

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

        if (settings.Encoder == VideoEncoders.Copy)
        {
            // The filter only accepts H.264, so anything else ends the broadcast instead of reaching viewers.
            args.AddRange(
            [
                "-map", "0:v:0", "-map", "0:a:0?", "-c:v", "copy", "-bsf:v", "h264_mp4toannexb",
                "-c:a", "aac", "-b:a", "160k", "-ar", "48000", "-ac", "2"
            ]);
            AddOutput(args);
            return args;
        }

        if (!settings.HasAudio)
        {
            args.AddRange(["-f", "lavfi", "-i", "anullsrc=r=48000:cl=stereo"]);
        }

        var filter = string.Format(
            CultureInfo.InvariantCulture,
            "fps={2},scale={0}:{1}:force_original_aspect_ratio=decrease,pad={0}:{1}:(ow-iw)/2:(oh-ih)/2,setsar=1,format={3}",
            settings.Width,
            settings.Height,
            settings.Fps,
            settings.Encoder == VideoEncoders.Qsv ? "nv12" : "yuv420p");
        var bitrate = settings.VideoBitrate.ToString(CultureInfo.InvariantCulture);

        args.AddRange(["-map", "0:v:0", "-map", settings.HasAudio ? "0:a:0" : "1:a:0", "-vf", filter]);
        args.AddRange(CodecArguments(settings.Encoder));

        // A keyframe every two seconds, so viewers can join quickly.
        var gop = (settings.Fps * 2).ToString(CultureInfo.InvariantCulture);
        args.AddRange(
        [
            "-b:v", bitrate, "-maxrate", bitrate,
            "-bufsize", (settings.VideoBitrate * 2L).ToString(CultureInfo.InvariantCulture),
            "-g", gop,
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

        AddOutput(args);
        return args;
    }

    private static void AddOutput(List<string> args)
        => args.AddRange(["-muxdelay", "0", "-muxpreload", "0", "-flush_packets", "1", "-f", "mpegts", "pipe:1"]);
}
