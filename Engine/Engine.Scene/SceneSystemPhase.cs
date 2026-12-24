namespace Engine.Scene;

/// <summary>Frame phase in which a scene system is invoked by <see cref="SceneSystemScheduler"/>.</summary>
public enum SceneSystemPhase
{
    /// <summary>Fixed-timestep simulation update.</summary>
    FixedUpdate,

    /// <summary>Variable-timestep game logic update.</summary>
    VariableUpdate,

    /// <summary>Render-phase orchestration (always runs while the scene is paused).</summary>
    Render,
}
