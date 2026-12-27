using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.MediaEncoding;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.LiveCam.Broadcasting;

/// <summary>
/// Runs the ffmpeg shipped with Jellyfin.
/// </summary>
public class FfmpegEncoderFactory : IEncoderFactory
{
    private readonly IMediaEncoder _mediaEncoder;
    private readonly ILogger<FfmpegEncoderFactory> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="FfmpegEncoderFactory"/> class.
    /// </summary>
    /// <param name="mediaEncoder">The media encoder, used for the ffmpeg path.</param>
    /// <param name="logger">The logger.</param>
    public FfmpegEncoderFactory(IMediaEncoder mediaEncoder, ILogger<FfmpegEncoderFactory> logger)
    {
        _mediaEncoder = mediaEncoder;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<EncoderSettings> ResolveAsync(EncoderSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var resolved = await ResolveAsync(settings, CanEncodeAsync).ConfigureAwait(false);
        if (settings.Encoder != VideoEncoders.Software && resolved.Encoder == VideoEncoders.Software)
        {
            _logger.LogWarning(
                "The {Encoder} encoder does not work for {Width}x{Height} at {Fps} fps, using the software encoder",
                settings.Encoder,
                settings.Width,
                settings.Height,
                settings.Fps);
        }

        return resolved;
    }

    /// <summary>
    /// Picks the encoder to use.
    /// </summary>
    /// <param name="settings">The wanted settings.</param>
    /// <param name="works">Tests whether an encoder works with these settings.</param>
    /// <returns>The settings with a usable encoder.</returns>
    public static async Task<EncoderSettings> ResolveAsync(EncoderSettings settings, Func<EncoderSettings, Task<bool>> works)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(works);
        IReadOnlyList<string> candidates = settings.Encoder switch
        {
            VideoEncoders.Auto => VideoEncoders.Hardware,
            VideoEncoders.Software => [],
            VideoEncoders.Copy => [],
            _ => [settings.Encoder]
        };
        foreach (var encoder in candidates)
        {
            var candidate = settings with { Encoder = encoder };
            if (await works(candidate).ConfigureAwait(false))
            {
                return candidate;
            }
        }

        return settings.Encoder == VideoEncoders.Copy ? settings : settings with { Encoder = VideoEncoders.Software };
    }

    /// <inheritdoc />
    public IEncoder Start(EncoderSettings settings, TsRingBuffer output)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = _mediaEncoder.EncoderPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in FfmpegArguments.Build(settings))
        {
            startInfo.ArgumentList.Add(argument);
        }

        var process = Process.Start(startInfo) ?? throw new InvalidOperationException("ffmpeg could not be started.");
        _logger.LogInformation("Started ffmpeg (process {ProcessId}) for a LiveCam broadcast", process.Id);
        return new FfmpegEncoder(process, output, _logger);
    }

    // Encodes a few test frames with the same codec options as the broadcast.
    private async Task<bool> CanEncodeAsync(EncoderSettings settings)
    {
        var startInfo = new ProcessStartInfo { FileName = _mediaEncoder.EncoderPath, UseShellExecute = false, CreateNoWindow = true };
        var source = string.Format(CultureInfo.InvariantCulture, "color=s={0}x{1}:r={2}", settings.Width, settings.Height, settings.Fps);
        string[] arguments =
        [
            "-hide_banner", "-loglevel", "quiet", "-f", "lavfi", "-i", source,
            "-vf", settings.Encoder == VideoEncoders.Qsv ? "format=nv12" : "format=yuv420p",
            .. FfmpegArguments.CodecArguments(settings.Encoder),
            "-b:v", settings.VideoBitrate.ToString(CultureInfo.InvariantCulture),
            "-frames:v", "5", "-f", "null", "-"
        ];
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("ffmpeg could not be started.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            process.Kill(true);
            return false;
        }

        return process.ExitCode == 0;
    }

    private sealed class FfmpegEncoder : IEncoder
    {
        private readonly Process _process;
        private readonly ILogger _logger;
        private readonly Task _outputPump;
        private readonly Task _errorPump;
        private volatile bool _disposed;

        public FfmpegEncoder(Process process, TsRingBuffer output, ILogger logger)
        {
            _process = process;
            _logger = logger;
            _outputPump = Task.Run(() => PumpOutputAsync(output));
            _errorPump = Task.Run(PumpErrorAsync);
        }

        public bool HasExited => _disposed || _process.HasExited;

        public async Task WriteAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken)
        {
            var input = _process.StandardInput.BaseStream;
            await input.WriteAsync(data, cancellationToken).ConfigureAwait(false);
            await input.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        public async ValueTask DisposeAsync()
        {
            // A live broadcast has nothing worth finishing, so the process is simply killed.
            try
            {
                _process.Kill(true);
            }
            catch (InvalidOperationException)
            {
                // Already gone.
            }

            await _process.WaitForExitAsync().ConfigureAwait(false);
            await Task.WhenAll(_outputPump, _errorPump).ConfigureAwait(false);
            _logger.LogInformation("ffmpeg (process {ProcessId}) stopped", _process.Id);
            _disposed = true;
            _process.Dispose();
        }

        private async Task PumpOutputAsync(TsRingBuffer output)
        {
            var buffer = new byte[64 * 1024];
            try
            {
                var stream = _process.StandardOutput.BaseStream;
                int read;
                while ((read = await stream.ReadAsync(buffer).ConfigureAwait(false)) > 0)
                {
                    output.Write(buffer.AsSpan(0, read));
                }
            }
            catch (IOException ex)
            {
                _logger.LogDebug(ex, "ffmpeg output closed");
            }
            finally
            {
                output.Complete();
            }
        }

        private async Task PumpErrorAsync()
        {
            // Limit the log volume in case ffmpeg complains about every frame.
            var lines = 0;
            string? line;
            while ((line = await _process.StandardError.ReadLineAsync().ConfigureAwait(false)) is not null)
            {
                if (++lines <= 50)
                {
                    _logger.LogWarning("ffmpeg: {Line}", line);
                }
            }
        }
    }
}
