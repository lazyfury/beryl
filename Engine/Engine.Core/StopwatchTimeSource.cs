using System.Diagnostics;

namespace Engine.Core;

/// <summary>
/// Monotonic <see cref="ITimeSource"/> backed by <see cref="Stopwatch"/>.
/// The clock starts when the instance is created.
/// </summary>
public sealed class StopwatchTimeSource : ITimeSource
{
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

    /// <inheritdoc />
    public TimeSpan Elapsed => _stopwatch.Elapsed;
}
