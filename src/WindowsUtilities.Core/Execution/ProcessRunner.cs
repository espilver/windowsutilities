using System.Diagnostics;
using System.Text;

namespace WindowsUtilities.Core.Execution;

/// <summary>
/// Executes external processes asynchronously, capturing stdout/stderr in real-time.
/// Designed for calling winget.exe, uninstallers, and system tools without blocking the UI.
/// </summary>
public sealed class ProcessRunner
{
    /// <summary>
    /// Runs an external process asynchronously with full output capture.
    /// </summary>
    /// <param name="fileName">Executable path or name (e.g., "winget.exe").</param>
    /// <param name="arguments">Command-line arguments.</param>
    /// <param name="onOutputLine">Optional callback invoked for each stdout line (for real-time UI updates).</param>
    /// <param name="onErrorLine">Optional callback invoked for each stderr line.</param>
    /// <param name="cancellationToken">Token to cancel/timeout the operation.</param>
    /// <param name="workingDirectory">Optional working directory for the process.</param>
    /// <returns>A <see cref="ProcessResult"/> with captured output and exit code.</returns>
    public async Task<ProcessResult> RunAsync(
        string fileName,
        string arguments = "",
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default,
        string? workingDirectory = null)
    {
        var stdOut = new StringBuilder(4096);
        var stdErr = new StringBuilder(1024);
        var stopwatch = Stopwatch.StartNew();

        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = workingDirectory ?? string.Empty
        };

        // Use TaskCompletionSource to properly await process exit
        var processExited = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        process.EnableRaisingEvents = true;
        process.Exited += (_, _) => processExited.TrySetResult(true);

        // Capture stdout line-by-line
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                stdOut.AppendLine(e.Data);
                onOutputLine?.Invoke(e.Data);
            }
        };

        // Capture stderr line-by-line
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                stdErr.AppendLine(e.Data);
                onErrorLine?.Invoke(e.Data);
            }
        };

        try
        {
            if (!process.Start())
            {
                stopwatch.Stop();
                return new ProcessResult
                {
                    ExitCode = -1,
                    StandardOutput = string.Empty,
                    StandardError = "Failed to start process.",
                    Duration = stopwatch.Elapsed,
                    WasCancelled = false
                };
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            // Wait for process exit or cancellation
            using var registration = cancellationToken.Register(() =>
            {
                try { process.Kill(entireProcessTree: true); } catch { /* Process may have already exited */ }
                processExited.TrySetResult(false);
            });

            await processExited.Task.ConfigureAwait(false);

            // Ensure all async output has been flushed
            process.WaitForExit();

            stopwatch.Stop();

            return new ProcessResult
            {
                ExitCode = process.ExitCode,
                StandardOutput = stdOut.ToString(),
                StandardError = stdErr.ToString(),
                Duration = stopwatch.Elapsed,
                WasCancelled = cancellationToken.IsCancellationRequested
            };
        }
        catch (OperationCanceledException)
        {
            stopwatch.Stop();
            try { process.Kill(entireProcessTree: true); } catch { }

            return new ProcessResult
            {
                ExitCode = -1,
                StandardOutput = stdOut.ToString(),
                StandardError = stdErr.ToString(),
                Duration = stopwatch.Elapsed,
                WasCancelled = true
            };
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            return new ProcessResult
            {
                ExitCode = -1,
                StandardOutput = stdOut.ToString(),
                StandardError = $"{stdErr}{Environment.NewLine}Exception: {ex.Message}",
                Duration = stopwatch.Elapsed,
                WasCancelled = false
            };
        }
    }

    /// <summary>
    /// Convenience method: runs a process and returns only the stdout content.
    /// Throws if the process exits with a non-zero code.
    /// </summary>
    public async Task<string> RunAndGetOutputAsync(
        string fileName,
        string arguments = "",
        CancellationToken cancellationToken = default)
    {
        var result = await RunAsync(fileName, arguments, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (!result.Success)
            throw new InvalidOperationException(
                $"Process '{fileName} {arguments}' exited with code {result.ExitCode}. " +
                $"StdErr: {result.StandardError}");

        return result.StandardOutput;
    }
}
