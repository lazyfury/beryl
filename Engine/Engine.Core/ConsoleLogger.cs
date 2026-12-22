namespace Engine.Core;

/// <summary>
/// Logger that writes formatted entries to standard output (Trace–Information)
/// or standard error (Warning–Critical).
/// </summary>
public sealed class ConsoleLogger : ILogger
{
    /// <summary>Creates a console logger.</summary>
    /// <param name="minimumLevel">Lowest level that will be written. Defaults to <see cref="LogLevel.Information"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="minimumLevel"/> is not a defined log level.</exception>
    public ConsoleLogger(LogLevel minimumLevel = LogLevel.Information)
    {
        if (!Enum.IsDefined(minimumLevel))
        {
            throw new ArgumentOutOfRangeException(nameof(minimumLevel), minimumLevel, "Unknown log level.");
        }

        MinimumLevel = minimumLevel;
    }

    /// <summary>Gets the lowest level that will be written.</summary>
    public LogLevel MinimumLevel { get; }

    /// <inheritdoc />
    public bool IsEnabled(LogLevel level) => level >= MinimumLevel && Enum.IsDefined(level);

    /// <inheritdoc />
    public void Log(LogLevel level, string message, Exception? exception = null)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (!IsEnabled(level))
        {
            return;
        }

        var writer = level >= LogLevel.Warning ? Console.Error : Console.Out;
        writer.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] [{level}] {message}");

        if (exception is not null)
        {
            writer.WriteLine(exception);
        }
    }
}
