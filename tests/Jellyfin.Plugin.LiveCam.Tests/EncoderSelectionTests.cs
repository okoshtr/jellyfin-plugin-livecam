using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Jellyfin.Plugin.LiveCam.Broadcasting;
using Xunit;

namespace Jellyfin.Plugin.LiveCam.Tests;

public class EncoderSelectionTests
{
    [Theory]
    [InlineData("auto", "nvenc qsv amf", "nvenc", "nvenc")]
    [InlineData("auto", "qsv", "qsv", "nvenc qsv")]
    [InlineData("auto", "", "software", "nvenc qsv amf")]
    [InlineData("qsv", "nvenc qsv", "qsv", "qsv")]
    [InlineData("qsv", "nvenc", "software", "qsv")]
    [InlineData("software", "nvenc qsv amf", "software", "")]
    [InlineData("copy", "nvenc qsv amf", "copy", "")]
    public async Task PicksAWorkingEncoder(string wanted, string working, string expected, string tried)
    {
        var tested = new List<string>();
        var settings = new EncoderSettings("webm", true, 1280, 720, 3_000_000, 30, wanted);

        var result = await FfmpegEncoderFactory.ResolveAsync(settings, candidate =>
        {
            tested.Add(candidate.Encoder);
            return Task.FromResult(Array.IndexOf(working.Split(' '), candidate.Encoder) >= 0);
        });

        Assert.Equal(expected, result.Encoder);
        Assert.Equal(tried, string.Join(' ', tested));
    }
}
