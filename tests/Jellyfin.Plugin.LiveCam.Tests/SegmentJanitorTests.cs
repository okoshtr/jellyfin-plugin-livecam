using System;
using System.IO;
using System.Linq;
using Jellyfin.Plugin.LiveCam.LiveTv;
using Xunit;

namespace Jellyfin.Plugin.LiveCam.Tests;

public class SegmentJanitorTests
{
    [Fact]
    public void OnlyOldSegmentsOfThatPlaylistAreSelected()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        var now = DateTime.UtcNow;
        string Make(string name, int ageMinutes)
        {
            var path = Path.Combine(folder, name);
            File.WriteAllText(path, "x");
            File.SetLastWriteTimeUtc(path, now.AddMinutes(-ageMinutes));
            return path;
        }

        var old = new[] { Make("abc0.mp4", 30), Make("abc17.ts", 11) };
        Make("abc18.mp4", 1);
        Make("abc-1.mp4", 30);
        Make("abc.m3u8", 30);
        Make("abcdef0.mp4", 30);
        Make("other0.mp4", 30);

        var found = SegmentJanitor.FindExpired(Path.Combine(folder, "abc.m3u8"), now);

        Assert.Equal(old.Order(), found.Order());
        Directory.Delete(folder, true);
    }
}
