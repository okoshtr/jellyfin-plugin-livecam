using Jellyfin.Plugin.LiveCam.Broadcasting;
using Xunit;

namespace Jellyfin.Plugin.LiveCam.Tests;

public class FfmpegArgumentsTests
{
    [Fact]
    public void SilentTrackIsAddedWithoutMicrophone()
    {
        var args = FfmpegArguments.Build(new EncoderSettings("webm", false, 1280, 720, 3_000_000));

        Assert.Contains("anullsrc=r=48000:cl=stereo", args);
        Assert.Contains("1:a:0", args);
        Assert.Contains("-shortest", args);
    }

    [Fact]
    public void MicrophoneIsUsedWhenPresent()
    {
        var args = FfmpegArguments.Build(new EncoderSettings("mp4", true, 640, 480, 1_500_000));

        Assert.DoesNotContain("-shortest", args);
        Assert.Contains("0:a:0", args);
        Assert.Contains("mp4", args);
    }

    [Theory]
    [InlineData(0, 3_000_000)]
    [InlineData(100, 500_000)]
    [InlineData(25_000, 25_000_000)]
    [InlineData(999_999, 100_000_000)]
    public void BitrateChoiceIsClamped(int kbps, int expected)
    {
        Assert.Equal(expected, QualityPreset.Get(720, 2160).Bitrate(30, kbps));
    }

    [Theory]
    [InlineData("software", "libx264")]
    [InlineData("nvenc", "h264_nvenc")]
    [InlineData("qsv", "h264_qsv")]
    [InlineData("amf", "h264_amf")]
    public void EncoderAndFrameRateAreApplied(string encoder, string codec)
    {
        var args = FfmpegArguments.Build(new EncoderSettings("webm", true, 3840, 2160, 45_000_000, 120, encoder));

        Assert.Contains(codec, args);
        Assert.Contains("240", args);
        Assert.Contains(args, a => a.StartsWith("fps=120,", System.StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(1080, 1080, 1080)]
    [InlineData(1080, 720, 720)]
    [InlineData(720, 1080, 720)]
    [InlineData(1, 1080, 480)]
    [InlineData(2160, 2160, 2160)]
    [InlineData(2160, 1440, 1440)]
    public void QualityIsLimitedByTheConfiguredMaximum(int requested, int max, int expected)
    {
        Assert.Equal(expected, QualityPreset.Get(requested, max).Height);
    }
}
