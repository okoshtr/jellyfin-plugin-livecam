using System;
using System.Linq;
using System.Threading.Tasks;
using Jellyfin.Plugin.LiveCam.Broadcasting;
using Xunit;

namespace Jellyfin.Plugin.LiveCam.Tests;

public class TsRingBufferTests
{
    private const int Packet = 188;

    private static byte[] MakePacket(int pid, byte marker, bool keyFrame = false)
    {
        var packet = new byte[Packet];
        packet[0] = 0x47;
        packet[1] = (byte)(pid >> 8);
        packet[2] = (byte)pid;
        if (keyFrame)
        {
            packet[3] = 0x20;
            packet[4] = 1;
            packet[5] = 0x40;
        }

        packet[10] = marker;
        return packet;
    }

    private static byte[] ReadAll(TsRingBuffer buffer, ref long position)
    {
        var target = new byte[1 << 16];
        var read = buffer.Read(ref position, target, out _, out _);
        return target[..read];
    }

    [Fact]
    public void ReaderStartsAtThePatBeforeTheLatestKeyFrame()
    {
        var buffer = new TsRingBuffer(Packet * 100);
        buffer.Write(MakePacket(0, 1));
        buffer.Write(MakePacket(0x100, 2, true));
        buffer.Write(MakePacket(0x100, 3));
        buffer.Write(MakePacket(0, 4));
        buffer.Write(MakePacket(0x1000, 5));
        buffer.Write(MakePacket(0x100, 6, true));

        var position = buffer.GetLiveStartPosition();
        var data = ReadAll(buffer, ref position);

        Assert.Equal(new byte[] { 4, 5, 6 }, data.Chunk(Packet).Select(p => p[10]).ToArray());
    }

    [Fact]
    public void AudioRandomAccessFlagIsNotAKeyFrame()
    {
        var buffer = new TsRingBuffer(Packet * 10);
        buffer.Write(MakePacket(0x101, 1, true));

        Assert.False(buffer.HasKeyFrame);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    [InlineData(189)]
    [InlineData(1000)]
    public void UnalignedWritesKeepPacketsIntact(int step)
    {
        var input = Enumerable.Range(0, 20).SelectMany(i => MakePacket(0x100, (byte)i, i == 0)).ToArray();
        var buffer = new TsRingBuffer(Packet * 100);
        for (var i = 0; i < input.Length; i += step)
        {
            buffer.Write(input.AsSpan(i, Math.Min(step, input.Length - i)));
        }

        long position = 0;
        Assert.Equal(input, ReadAll(buffer, ref position));
    }

    [Fact]
    public void SlowReaderJumpsToTheLatestKeyFrameAndMemoryStaysBounded()
    {
        var buffer = new TsRingBuffer(Packet * 8);
        long position = 0;
        for (var i = 0; i < 100; i++)
        {
            buffer.Write(MakePacket(0x100, (byte)i, i % 5 == 0));
        }

        var data = ReadAll(buffer, ref position);

        Assert.Equal(new byte[] { 95, 96, 97, 98, 99 }, data.Chunk(Packet).Select(p => p[10]).ToArray());
    }

    [Fact]
    public async Task StreamWaitsForDataAndEndsWhenCompleted()
    {
        var buffer = new TsRingBuffer(Packet * 10);
        using var stream = new RingBufferReadStream(buffer);
        var target = new byte[1024];
        var pending = stream.ReadAsync(target).AsTask();
        Assert.False(pending.IsCompleted);

        buffer.Write(MakePacket(0x100, 7, true));
        Assert.Equal(Packet, await pending);

        buffer.Complete();
        Assert.Equal(0, await stream.ReadAsync(target));
    }
}
