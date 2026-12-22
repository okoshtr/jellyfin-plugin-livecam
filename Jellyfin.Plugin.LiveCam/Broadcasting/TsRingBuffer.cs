using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.LiveCam.Broadcasting;

/// <summary>
/// Keeps the most recent part of an MPEG-TS stream in memory and lets any number of readers follow it.
/// Memory use is fixed, nothing is written to disk.
/// </summary>
public sealed class TsRingBuffer
{
    private const int PacketSize = 188;
    private const int VideoPid = 0x100; // ffmpeg's default PID for the first stream

    private readonly object _lock = new();
    private readonly byte[] _buffer;
    private readonly byte[] _partial = new byte[PacketSize];
    private readonly Queue<long> _entryPoints = new();

    private int _partialLength;
    private long _end;
    private long _lastPat = -1;
    private bool _completed;
    private TaskCompletionSource _dataArrived = NewSignal();

    /// <summary>
    /// Initializes a new instance of the <see cref="TsRingBuffer"/> class.
    /// </summary>
    /// <param name="capacity">The capacity in bytes, rounded down to whole TS packets.</param>
    public TsRingBuffer(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, PacketSize * 4);
        _buffer = new byte[capacity - (capacity % PacketSize)];
    }

    /// <summary>
    /// Gets a value indicating whether at least one keyframe has arrived.
    /// </summary>
    public bool HasKeyFrame
    {
        get
        {
            lock (_lock)
            {
                return _entryPoints.Count > 0;
            }
        }
    }

    private long Start => Math.Max(0, _end - _buffer.Length);

    /// <summary>
    /// Gets a value indicating whether the stream has ended.
    /// </summary>
    public bool IsCompleted
    {
        get
        {
            lock (_lock)
            {
                return _completed;
            }
        }
    }

    /// <summary>
    /// Appends stream data. The data does not need to be aligned to TS packets.
    /// </summary>
    /// <param name="data">The data.</param>
    public void Write(ReadOnlySpan<byte> data)
    {
        TaskCompletionSource signal;
        lock (_lock)
        {
            if (_completed)
            {
                return;
            }

            if (_partialLength > 0)
            {
                var take = Math.Min(PacketSize - _partialLength, data.Length);
                data[..take].CopyTo(_partial.AsSpan(_partialLength));
                _partialLength += take;
                data = data[take..];
                if (_partialLength < PacketSize)
                {
                    return;
                }

                AppendPacket(_partial);
                _partialLength = 0;
            }

            while (data.Length >= PacketSize)
            {
                AppendPacket(data[..PacketSize]);
                data = data[PacketSize..];
            }

            data.CopyTo(_partial);
            _partialLength = data.Length;

            while (_entryPoints.Count > 0 && _entryPoints.Peek() < Start)
            {
                _entryPoints.Dequeue();
            }

            signal = _dataArrived;
            _dataArrived = NewSignal();
        }

        signal.TrySetResult();
    }

    /// <summary>
    /// Marks the end of the stream and wakes all readers.
    /// </summary>
    public void Complete()
    {
        TaskCompletionSource signal;
        lock (_lock)
        {
            _completed = true;
            signal = _dataArrived;
        }

        signal.TrySetResult();
    }

    /// <summary>
    /// Gets the position a new reader should start at: the latest keyframe, so it can decode immediately.
    /// </summary>
    /// <returns>An absolute stream position.</returns>
    public long GetLiveStartPosition()
    {
        lock (_lock)
        {
            return LatestEntryPoint();
        }
    }

    /// <summary>
    /// Copies data starting at <paramref name="position"/>, advancing it. A reader that fell out of
    /// the buffer is moved forward to the latest keyframe.
    /// </summary>
    /// <param name="position">The reader position.</param>
    /// <param name="destination">The destination.</param>
    /// <param name="completed">Set when the stream has ended and everything was read.</param>
    /// <param name="wait">A task that completes when more data arrives.</param>
    /// <returns>The number of bytes copied.</returns>
    public int Read(ref long position, Span<byte> destination, out bool completed, out Task wait)
    {
        lock (_lock)
        {
            if (position < Start)
            {
                position = Math.Max(Start, LatestEntryPoint());
            }

            var count = (int)Math.Min(destination.Length, _end - position);
            if (count > 0)
            {
                var offset = (int)(position % _buffer.Length);
                var first = Math.Min(count, _buffer.Length - offset);
                _buffer.AsSpan(offset, first).CopyTo(destination);
                _buffer.AsSpan(0, count - first).CopyTo(destination[first..]);
                position += count;
            }

            completed = _completed && position >= _end;
            wait = _dataArrived.Task;
            return count;
        }
    }

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private long LatestEntryPoint()
    {
        var latest = -1L;
        foreach (var entry in _entryPoints)
        {
            latest = entry;
        }

        return latest >= Start ? latest : _end;
    }

    private void AppendPacket(ReadOnlySpan<byte> packet)
    {
        var pid = ((packet[1] & 0x1F) << 8) | packet[2];
        if (pid == 0)
        {
            _lastPat = _end;
        }
        else if (pid == VideoPid && (packet[3] & 0x20) != 0 && packet[4] > 0 && (packet[5] & 0x40) != 0)
        {
            // Random access point. Start at the preceding PAT so the reader also gets PAT and PMT.
            _entryPoints.Enqueue(_lastPat >= 0 && _end - _lastPat < _buffer.Length / 2 ? _lastPat : _end);
        }

        packet.CopyTo(_buffer.AsSpan((int)(_end % _buffer.Length)));
        _end += PacketSize;
    }
}
