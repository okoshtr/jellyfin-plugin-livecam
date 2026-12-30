using System;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.LiveCam.Broadcasting;

/// <summary>
/// The outcome of submitting a chunk.
/// </summary>
public enum ChunkResult
{
    /// <summary>The chunk was handed to the encoder.</summary>
    Accepted,

    /// <summary>The chunk had been received before and was dropped.</summary>
    Duplicate,

    /// <summary>A chunk is missing before this one.</summary>
    OutOfOrder,

    /// <summary>The broadcast has ended.</summary>
    Ended
}

/// <summary>
/// One live broadcast: ordered chunk ingest, encoder and output buffer.
/// </summary>
public sealed class Broadcast : IAsyncDisposable
{
#pragma warning disable CA2213 // Deliberately not disposed: late chunk requests may still be waiting on it.
    private readonly SemaphoreSlim _ingest = new(1, 1);
    private readonly CancellationTokenSource _stopped = new();
#pragma warning restore CA2213
    private readonly IEncoder _encoder;
    private long _lastActivity;
    private long _nextSequence;
    private int _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="Broadcast"/> class.
    /// </summary>
    /// <param name="ownerId">The broadcasting user.</param>
    /// <param name="title">The title.</param>
    /// <param name="settings">The encoder settings.</param>
    /// <param name="encoderFactory">The encoder factory.</param>
    /// <param name="timeProvider">The clock.</param>
    public Broadcast(Guid ownerId, string title, EncoderSettings settings, IEncoderFactory encoderFactory, TimeProvider timeProvider)
    {
        Id = Guid.NewGuid().ToString("N");
        OwnerId = ownerId;
        Title = title;
        Settings = settings;
        Time = timeProvider;
        StartedUtc = timeProvider.GetUtcNow().UtcDateTime;
        _lastActivity = timeProvider.GetTimestamp();

        // About 40 seconds of video at the chosen bitrate, but never more than 160 MB.
        Buffer = new TsRingBuffer((int)Math.Min(settings.VideoBitrate * 5L, 160_000_000L));
        _encoder = encoderFactory.Start(settings, Buffer);
    }

    /// <summary>
    /// Gets or sets the message to send to active users once the channel is available.
    /// </summary>
    public string? Announcement { get; set; }

    /// <summary>Gets the random id, known only to the broadcaster.</summary>
    public string Id { get; }

    /// <summary>Gets or sets which of the channels this broadcast uses, counted from 1.</summary>
    public int Slot { get; set; } = 1;

    /// <summary>Gets or sets a value indicating whether the broadcast is being removed. Its channel stays taken until then.</summary>
    public bool Stopping { get; set; }

    /// <summary>Gets the broadcasting user.</summary>
    public Guid OwnerId { get; }

    /// <summary>Gets the title.</summary>
    public string Title { get; }

    /// <summary>Gets the encoder settings.</summary>
    public EncoderSettings Settings { get; }

    /// <summary>Gets the start time.</summary>
    public DateTime StartedUtc { get; }

    /// <summary>Gets the encoded output.</summary>
    public TsRingBuffer Buffer { get; }

    /// <summary>Gets a value indicating whether the encoder stopped.</summary>
    public bool EncoderExited => Volatile.Read(ref _disposed) == 0 && _encoder.HasExited;

    /// <summary>Gets how long no chunk has arrived.</summary>
    public TimeSpan Idle => Time.GetElapsedTime(Interlocked.Read(ref _lastActivity));

    private TimeProvider Time { get; }

    /// <summary>
    /// Submits the next recorded chunk. Sequence numbers start at 0.
    /// </summary>
    /// <param name="sequence">The sequence number.</param>
    /// <param name="data">The data.</param>
    /// <returns>The result.</returns>
    public async Task<ChunkResult> SubmitAsync(long sequence, ReadOnlyMemory<byte> data)
    {
        try
        {
            await _ingest.WaitAsync(_stopped.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return ChunkResult.Ended;
        }

        try
        {
            if (_stopped.IsCancellationRequested || _encoder.HasExited)
            {
                return ChunkResult.Ended;
            }

            Interlocked.Exchange(ref _lastActivity, Time.GetTimestamp());
            if (sequence < _nextSequence)
            {
                return ChunkResult.Duplicate;
            }

            if (sequence > _nextSequence)
            {
                return ChunkResult.OutOfOrder;
            }

            // Not tied to the HTTP request: a half written chunk would corrupt the recording.
            await _encoder.WriteAsync(data, _stopped.Token).ConfigureAwait(false);
            _nextSequence++;
            return ChunkResult.Accepted;
        }
        catch (Exception ex) when (ex is System.IO.IOException or OperationCanceledException or ObjectDisposedException)
        {
            return ChunkResult.Ended;
        }
        finally
        {
            _ingest.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        await _stopped.CancelAsync().ConfigureAwait(false);
        await _encoder.DisposeAsync().ConfigureAwait(false);
        Buffer.Complete();
    }
}
