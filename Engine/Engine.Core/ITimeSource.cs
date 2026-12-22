namespace Engine.Core;

/// <summary>
/// Provides a monotonic time source for the game loop and time-dependent systems.
/// Injected so that timing logic can be tested deterministically.
/// </summary>
public interface ITimeSource
{
    /// <summary>
    /// Gets the monotonic elapsed time since the time source was created or last reset.
    /// Implementations must never move backwards.
    /// </summary>
    TimeSpan Elapsed { get; }
}
