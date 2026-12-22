using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.LiveCam.Broadcasting;
using Jellyfin.Plugin.LiveCam.Recording;
using Xunit;

namespace Jellyfin.Plugin.LiveCam.Tests;

public class StreamRecorderTests
{
    [Fact]
    public async Task RecordsUntilTheBroadcastEnds()
    {
        var buffer = new TsRingBuffer(1_000_000);
        using var target = new MemoryStream();
        var recording = StreamRecorder.CopyAsync(buffer, target, () => true, CancellationToken.None);

        buffer.Write(new byte[188 * 10]);
        buffer.Complete();
        await recording.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(188 * 10, target.Length);
    }

    [Fact]
    public async Task StopsOnRequestAndWithoutSpace()
    {
        var buffer = new TsRingBuffer(1_000_000);
        using var target = new MemoryStream();
        using var cancellation = new CancellationTokenSource(100);

        await StreamRecorder.CopyAsync(buffer, target, () => true, cancellation.Token).WaitAsync(TimeSpan.FromSeconds(5));
        await StreamRecorder.CopyAsync(buffer, target, () => false, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(0, target.Length);
    }
}
