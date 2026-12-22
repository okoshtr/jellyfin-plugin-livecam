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
    [InlineData(1080, 1080, 1080)]
    [InlineData(1080, 720, 720)]
    [InlineData(720, 1080, 720)]
    [InlineData(1, 1080, 480)]
    public void QualityIsLimitedByTheConfiguredMaximum(int requested, int max, int expected)
    {
        Assert.Equal(expected, QualityPreset.Get(requested, max).Height);
    }
}
