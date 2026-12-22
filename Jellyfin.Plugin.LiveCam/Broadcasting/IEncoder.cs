using System;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.LiveCam.Broadcasting;

/// <summary>
/// A running encoder process.
/// </summary>
public interface IEncoder : IAsyncDisposable
{
    /// <summary>
    /// Gets a value indicating whether the encoder has stopped.
    /// </summary>
    bool HasExited { get; }

    /// <summary>
    /// Feeds recorded data to the encoder.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task.</returns>
    Task WriteAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken);
}
