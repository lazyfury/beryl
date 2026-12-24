namespace Engine.Scene;

/// <summary>Callback invoked by <see cref="SceneSystemScheduler.Run"/> for a registered scene system.</summary>
/// <param name="context">Scene, phase and timing data for the current invocation.</param>
public delegate void SceneSystemCallback(SceneSystemContext context);
