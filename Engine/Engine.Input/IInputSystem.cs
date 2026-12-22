namespace Engine.Input;

/// <summary>
/// Engine input system contract: read-only state plus the per-frame advance hook driven by
/// <see cref="Engine.Runtime.EngineRuntime"/> after window event processing.
/// </summary>
public interface IInputSystem : IInputState
{
    /// <summary>
    /// Captures the current hardware state as the frame snapshot, updates key/button edge
    /// transitions and mouse deltas, and resets the source's per-frame deltas.
    /// </summary>
    void Update();
}
