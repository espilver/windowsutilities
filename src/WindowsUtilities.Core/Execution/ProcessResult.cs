namespace WindowsUtilities.Core.Execution;

/// <summary>
/// Represents the result of an external process execution.
/// Immutable record for thread-safety.
/// </summary>
public sealed record ProcessResult
{
    /// <summary>Process exit code. 0 typically means success.</summary>
    public required int ExitCode { get; init; }

    /// <summary>Captured standard output as a single string.</summary>
    public required string StandardOutput { get; init; }

    /// <summary>Captured standard error as a single string.</summary>
    public required string StandardError { get; init; }

    /// <summary>Wall-clock duration of the process execution.</summary>
    public required TimeSpan Duration { get; init; }

    /// <summary>True if the process exited with code 0.</summary>
    public bool Success => ExitCode == 0;

    /// <summary>True if the process was cancelled/timed out.</summary>
    public bool WasCancelled { get; init; }
}
