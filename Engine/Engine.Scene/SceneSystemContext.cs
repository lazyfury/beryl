namespace Engine.Scene;

/// <summary>Invocation context passed to a scene system callback.</summary>
/// <param name="Scene">Scene being processed.</param>
/// <param name="Phase">Frame phase currently being run.</param>
/// <param name="DeltaSeconds">Elapsed time in seconds for this invocation (non-negative, finite).</param>
/// <param name="TotalSeconds">Accumulated loop time in seconds (non-negative, finite).</param>
public readonly record struct SceneSystemContext(
    Scene Scene,
    SceneSystemPhase Phase,
    float DeltaSeconds,
    float TotalSeconds)
{
    /// <summary>Gets whether the scene was paused when this context was created.</summary>
    public bool IsScenePaused => Scene.IsPaused;
}
