namespace Engine.Core;

/// <summary>
/// Timing information for a single frame of the game loop.
/// </summary>
/// <param name="TotalTime">Total time advanced by the loop up to the start of this frame.</param>
/// <param name="DeltaTime">Clamped elapsed time used for the variable update of this frame.</param>
/// <param name="FixedDeltaTime">Configured fixed timestep used for simulation updates.</param>
/// <param name="FixedUpdateCount">Number of fixed updates executed during this frame.</param>
/// <param name="InterpolationAlpha">
/// Interpolation factor in [0, 1) computed as accumulator / FixedDeltaTime.
/// </param>
public readonly record struct GameTime(
    TimeSpan TotalTime,
    TimeSpan DeltaTime,
    TimeSpan FixedDeltaTime,
    int FixedUpdateCount,
    float InterpolationAlpha);
