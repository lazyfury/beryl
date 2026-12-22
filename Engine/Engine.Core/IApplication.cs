namespace Engine.Core;

/// <summary>
/// Game-facing lifecycle contract hosted by the engine runtime.
/// Implementations contain game-specific logic and must not call OpenGL or use backend-specific types.
/// </summary>
public interface IApplication
{
    /// <summary>
    /// Called once after all engine systems have been initialized, before the first frame is processed.
    /// </summary>
    void OnStart();

    /// <summary>Called once for each fixed simulation update.</summary>
    /// <param name="fixedDelta">The fixed timestep.</param>
    void OnFixedUpdate(TimeSpan fixedDelta);

    /// <summary>Called once per frame for variable-step logic.</summary>
    /// <param name="time">Timing information for the current frame.</param>
    void OnUpdate(GameTime time);

    /// <summary>
    /// Called once per frame during the render phase, after the framebuffer has been cleared and
    /// before the frame is presented. Use engine rendering APIs; never call OpenGL directly.
    /// </summary>
    /// <param name="time">Timing information for the current frame.</param>
    void OnRender(GameTime time);

    /// <summary>Called once during orderly shutdown, after the loop exits and before engine systems are stopped.
    /// </summary>
    void OnStop();
}
