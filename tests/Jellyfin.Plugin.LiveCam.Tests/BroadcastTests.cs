using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.LiveCam.Broadcasting;
using Jellyfin.Plugin.LiveCam.LiveTv;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Jellyfin.Plugin.LiveCam.Tests;

public class BroadcastTests
{
    private static readonly EncoderSettings _settings = new("webm", true, 1280, 720, 3_000_000);

    [Fact]
    public async Task ChunksAreAppliedInOrderAndDuplicatesDropped()
    {
        var factory = new FakeFactory();
        await using var broadcast = new Broadcast(Guid.NewGuid(), "t", _settings, factory, TimeProvider.System);

        Assert.Equal(ChunkResult.Accepted, await broadcast.SubmitAsync(0, new byte[] { 0 }));
        Assert.Equal(ChunkResult.OutOfOrder, await broadcast.SubmitAsync(2, new byte[] { 2 }));
        Assert.Equal(ChunkResult.Accepted, await broadcast.SubmitAsync(1, new byte[] { 1 }));
        Assert.Equal(ChunkResult.Duplicate, await broadcast.SubmitAsync(1, new byte[] { 1 }));
        Assert.Equal(ChunkResult.Accepted, await broadcast.SubmitAsync(2, new byte[] { 2 }));

        Assert.Equal(new byte[] { 0, 1, 2 }, factory.Encoders[0].Written);
    }

    [Fact]
    public async Task LimitsBroadcastsAndReusesFreedChannels()
    {
        var factory = new FakeFactory();
        var publisher = new FakePublisher();
        await using var manager = new BroadcastManager(factory, publisher, NullLogger<BroadcastManager>.Instance);

        var first = await manager.StartAsync(Guid.NewGuid(), "one", _settings, 2);
        var second = await manager.StartAsync(Guid.NewGuid(), "two", _settings, 2);
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(new[] { 1, 2 }, new[] { first.Slot, second.Slot });
        Assert.Null(await manager.StartAsync(Guid.NewGuid(), "three", _settings, 2));

        await manager.StopAsync(first, "test");

        Assert.True(factory.Encoders[0].Disposed);
        Assert.False(factory.Encoders[1].Disposed);
        Assert.Equal(new[] { 1 }, publisher.Removed);
        Assert.Equal(ChunkResult.Ended, await first.SubmitAsync(0, new byte[] { 0 }));
        Assert.Equal(ChunkResult.Accepted, await second.SubmitAsync(0, new byte[] { 0 }));
        Assert.Null(manager.Find(first.Id));
        Assert.Equal(1, (await manager.StartAsync(Guid.NewGuid(), "three", _settings, 2))?.Slot);
    }

    [Fact]
    public async Task WatchdogEndsSilentAndDeadBroadcasts()
    {
        var factory = new FakeFactory();
        await using var manager = new BroadcastManager(factory, new FakePublisher(), NullLogger<BroadcastManager>.Instance);

        await manager.StartAsync(Guid.NewGuid(), "silent", _settings, 3);
        await manager.CheckAsync(TimeSpan.FromMinutes(1));
        Assert.Single(manager.Broadcasts);
        await Task.Delay(20);
        await manager.CheckAsync(TimeSpan.FromMilliseconds(1));
        Assert.Empty(manager.Broadcasts);

        await manager.StartAsync(Guid.NewGuid(), "dead", _settings, 3);
        await manager.StartAsync(Guid.NewGuid(), "alive", _settings, 3);
        factory.Encoders[1].HasExited = true;
        await manager.CheckAsync(TimeSpan.FromMinutes(1));
        Assert.Equal("alive", Assert.Single(manager.Broadcasts).Title);
    }

    private sealed class FakeFactory : IEncoderFactory
    {
        public List<FakeEncoder> Encoders { get; } = [];

        public Task<EncoderSettings> ResolveAsync(EncoderSettings settings) => Task.FromResult(settings);

        public IEncoder Start(EncoderSettings settings, TsRingBuffer output)
        {
            Encoders.Add(new FakeEncoder());
            return Encoders[^1];
        }
    }

    private sealed class FakeEncoder : IEncoder
    {
        public List<byte> Written { get; } = [];

        public bool Disposed { get; private set; }

        public bool HasExited { get; set; }

        public Task WriteAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken)
        {
            Written.AddRange(data.ToArray());
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FakePublisher : IChannelPublisher
    {
        public List<int> Removed { get; } = [];

        public Task PublishAsync(Broadcast broadcast) => Task.CompletedTask;

        public Task AnnounceAsync(string text, Guid senderId) => Task.CompletedTask;

        public int CountViewers(int slot) => 0;

        public Task RemoveAsync(int slot)
        {
            Removed.Add(slot);
            return Task.CompletedTask;
        }
    }
}
