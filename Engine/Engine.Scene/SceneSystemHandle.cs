namespace Engine.Scene;

/// <summary>
/// Registration handle for a system added to a <see cref="SceneSystemScheduler"/>. Mutable
/// properties take effect on the next <see cref="SceneSystemScheduler.Run"/> call; order changes
/// during a run do not reorder the current snapshot.
/// </summary>
public sealed class SceneSystemHandle
{
    internal SceneSystemHandle(
        SceneSystemScheduler owner,
        long sequence,
        SceneSystemPhase phase,
        int order,
        string name,
        SceneSystemCallback callback,
        bool enabled,
        bool runWhenPaused)
    {
        Owner = owner;
        Sequence = sequence;
        Phase = phase;
        Order = order;
        Name = name;
        Callback = callback;
        Enabled = enabled;
        RunWhenPaused = runWhenPaused;
        IsRegistered = true;
    }

    internal SceneSystemScheduler Owner { get; }

    internal long Sequence { get; }

    internal SceneSystemCallback Callback { get; }

    /// <summary>Gets the diagnostic system name.</summary>
    public string Name { get; }

    /// <summary>Gets the immutable phase this system belongs to.</summary>
    public SceneSystemPhase Phase { get; }

    /// <summary>Gets or sets ascending dispatch order within the phase; ties use registration order.</summary>
    public int Order { get; set; }

    /// <summary>Gets or sets whether this system is dispatched; disabled systems stay registered.</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Gets or sets whether fixed/variable updates still dispatch this system while
    /// <see cref="Scene.IsPaused"/> is true. Render-phase systems always run while paused.
    /// </summary>
    public bool RunWhenPaused { get; set; }

    /// <summary>Gets whether this handle is still registered with its scheduler.</summary>
    public bool IsRegistered { get; internal set; }
}
