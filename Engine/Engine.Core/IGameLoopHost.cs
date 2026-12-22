namespace Engine.Core;

/// <summary>
/// Receives the phases of a single game-loop frame. Implemented by the engine runtime.
/// The loop invokes the members in this order on the loop thread:
/// <see cref="ProcessEvents"/>, zero or more <see cref="FixedUpdate"/> calls,
/// <see cref="Update"/>, <see cref="Render"/>, <see cref="Present"/>.
/// </summary>
public interface IGameLoopHost
{
    /// <summary>
    /// Gets whether a stop has been requested. The loop checks this after event processing
    /// and after each completed tick.
    /// </summary>
    bool IsStopRequested { get; }

    /// <summary>Pumps and dispatches pending platform/window events without rendering.</summary>
    void ProcessEvents();

    /// <summary>Advances deterministic simulation by exactly <paramref name="fixedDelta"/>.</summary>
    /// <param name="fixedDelta">The fixed timestep configured for the loop.</param>
    void FixedUpdate(TimeSpan fixedDelta);

    /// <summary>Runs variable-rate per-frame logic.</summary>
    /// <param name="time">Timing information for the current frame.</param>
    void Update(GameTime time);

    /// <summary>Builds and submits the frame's rendering work. Must not present the frame.</summary>
    /// <param name="time">Timing information for the current frame.</param>
    void Render(GameTime time);

    /// <summary>Presents the completed frame (buffer swap / flush).</summary>
    void Present();
}
