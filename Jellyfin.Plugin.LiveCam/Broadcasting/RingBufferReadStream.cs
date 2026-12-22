using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.LiveCam.Broadcasting;

/// <summary>
/// One reader of a <see cref="TsRingBuffer"/>. A read returns 0 only when the broadcast has ended
/// or nothing arrived for a second.
/// </summary>
public sealed class RingBufferReadStream : Stream
{
    private static readonly TimeSpan _maxWait = TimeSpan.FromSeconds(1);

    private readonly TsRingBuffer _buffer;
    private long _position;

    /// <summary>
    /// Initializes a new instance of the <see cref="RingBufferReadStream"/> class.
    /// </summary>
    /// <param name="buffer">The buffer to follow.</param>
    public RingBufferReadStream(TsRingBuffer buffer)
    {
        _buffer = buffer;
        _position = buffer.GetLiveStartPosition();
    }

    /// <inheritdoc />
    public override bool CanRead => true;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <inheritdoc />
    public override bool CanWrite => false;

    /// <inheritdoc />
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count)
        => Read(buffer.AsSpan(offset, count));

    /// <inheritdoc />
    public override int Read(Span<byte> buffer)
    {
        while (true)
        {
            var read = _buffer.Read(ref _position, buffer, out var completed, out var wait);
            if (read > 0 || completed || !wait.Wait(_maxWait))
            {
                return read;
            }
        }
    }

    /// <inheritdoc />
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc />
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        while (true)
        {
            var read = _buffer.Read(ref _position, buffer.Span, out var completed, out var wait);
            if (read > 0 || completed)
            {
                return read;
            }

            try
            {
                await wait.WaitAsync(_maxWait, cancellationToken).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                return 0;
            }
        }
    }

    /// <inheritdoc />
    public override void Flush()
    {
    }

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
