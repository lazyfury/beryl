namespace Engine.Core;

/// <summary>Convenience helpers for <see cref="ILogger"/>.</summary>
public static class LoggerExtensions
{
    /// <summary>Writes a <see cref="LogLevel.Trace"/> entry.</summary>
    public static void LogTrace(this ILogger logger, string message, Exception? exception = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        logger.Log(LogLevel.Trace, message, exception);
    }

    /// <summary>Writes a <see cref="LogLevel.Debug"/> entry.</summary>
    public static void LogDebug(this ILogger logger, string message, Exception? exception = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        logger.Log(LogLevel.Debug, message, exception);
    }

    /// <summary>Writes a <see cref="LogLevel.Information"/> entry.</summary>
    public static void LogInformation(this ILogger logger, string message, Exception? exception = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        logger.Log(LogLevel.Information, message, exception);
    }

    /// <summary>Writes a <see cref="LogLevel.Warning"/> entry.</summary>
    public static void LogWarning(this ILogger logger, string message, Exception? exception = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        logger.Log(LogLevel.Warning, message, exception);
    }

    /// <summary>Writes a <see cref="LogLevel.Error"/> entry.</summary>
    public static void LogError(this ILogger logger, string message, Exception? exception = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        logger.Log(LogLevel.Error, message, exception);
    }

    /// <summary>Writes a <see cref="LogLevel.Critical"/> entry.</summary>
    public static void LogCritical(this ILogger logger, string message, Exception? exception = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        logger.Log(LogLevel.Critical, message, exception);
    }
}
