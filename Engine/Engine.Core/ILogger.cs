namespace Engine.Core;

/// <summary>
/// Minimal logging abstraction used by engine modules.
/// Implementations must be safe for use from the thread that owns the logging sink;
/// Phase 1 is single-threaded, so no cross-thread guarantees are required yet.
/// </summary>
public interface ILogger
{
    /// <summary>Gets whether a message at <paramref name="level"/> would be written.</summary>
    /// <param name="level">The level to test.</param>
    bool IsEnabled(LogLevel level);

    /// <summary>Writes a log entry.</summary>
    /// <param name="level">Severity of the entry.</param>
    /// <param name="message">Human-readable message.</param>
    /// <param name="exception">Optional associated exception.</param>
    void Log(LogLevel level, string message, Exception? exception = null);
}
