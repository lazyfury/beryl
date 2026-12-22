namespace Engine.Core;

/// <summary>Configuration for the fixed/variable game loop.</summary>
public sealed class GameLoopOptions
{
    /// <summary>Fixed simulation timestep. Defaults to 1/60 second.</summary>
    public TimeSpan FixedTimestep { get; init; } = TimeSpan.FromSeconds(1.0 / 60.0);

    /// <summary>
    /// Maximum number of fixed updates executed in a single frame.
    /// Any remaining accumulator time beyond this cap is discarded to prevent a runaway catch-up spiral.
    /// </summary>
    public int MaxCatchUpSteps { get; init; } = 5;

    /// <summary>
    /// Upper bound applied to the elapsed time of a single frame before it enters the accumulator.
    /// Prevents large stalls (debugger, window drag, suspend) from producing huge deltas.
    /// </summary>
    public TimeSpan MaxFrameDelta { get; init; } = TimeSpan.FromMilliseconds(250);
}
