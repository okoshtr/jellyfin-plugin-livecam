using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.LiveCam.Broadcasting;

namespace Jellyfin.Plugin.LiveCam.Recording;

/// <summary>
/// Copies a running stream into a file until the stream ends, the recording is stopped or the disk runs full.
/// </summary>
internal static class StreamRecorder
{
    private const long CheckEveryBytes = 64 * 1024 * 1024;

    /// <summary>
    /// Records from the current live position.
    /// </summary>
    /// <param name="buffer">The live stream.</param>
    /// <param name="target">The file.</param>
    /// <param name="hasSpace">Asked regularly; recording ends when it returns false.</param>
    /// <param name="cancellationToken">Stops the recording.</param>
    /// <returns>A task.</returns>
    public static async Task CopyAsync(TsRingBuffer buffer, Stream target, Func<bool> hasSpace, CancellationToken cancellationToken)
    {
        using var source = new RingBufferReadStream(buffer);
        var chunk = new byte[81920];
        var sinceCheck = 0L;
        try
        {
            while (hasSpace())
            {
                do
                {
                    var read = await source.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);
                    if (read == 0)
                    {
                        if (buffer.IsCompleted)
                        {
                            return;
                        }

                        continue;
                    }

                    await target.WriteAsync(chunk.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    sinceCheck += read;
                }
                while (sinceCheck < CheckEveryBytes);

                sinceCheck = 0;
            }
        }
        catch (OperationCanceledException)
        {
            // Stopped on request.
        }
    }
}
