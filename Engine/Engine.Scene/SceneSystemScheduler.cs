using System.Runtime.ExceptionServices;

namespace Engine.Scene;

/// <summary>
/// Owns an ordered set of scene systems grouped by <see cref="SceneSystemPhase"/> and invoked by
/// the composition root or application. It does not own the scene, renderer or input; systems are
/// plain callbacks that capture their services, so <see cref="Engine.Runtime"/> stays Scene-free.
/// </summary>
public sealed class SceneSystemScheduler
{
    private readonly List<SceneSystemHandle> _systems = [];
    private long _nextSequence;
    private bool _isRunning;

    /// <summary>Gets the number of currently registered systems across all phases.</summary>
    public int Count => _systems.Count;

    /// <summary>
    /// Registers a callback for <paramref name="phase"/>. Dispatch order is ascending
    /// <paramref name="order"/>, with registration order breaking ties.
    /// </summary>
    /// <param name="phase">Frame phase to run in.</param>
    /// <param name="order">Ascending dispatch order within the phase.</param>
    /// <param name="name">Non-whitespace diagnostic name.</param>
    /// <param name="callback">Callback to invoke.</param>
    /// <param name="enabled">Whether the system is enabled initially.</param>
    /// <param name="runWhenPaused">Whether fixed/variable dispatch should still run while the scene is paused.</param>
    /// <returns>The registration handle.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="phase"/> is unknown.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="callback"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="name"/> is null or whitespace.</exception>
    public SceneSystemHandle Add(
        SceneSystemPhase phase,
        int order,
        string name,
        SceneSystemCallback callback,
        bool enabled = true,
        bool runWhenPaused = false)
    {
        ValidatePhase(phase);

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("System name must not be null or whitespace.", nameof(name));
        }

        ArgumentNullException.ThrowIfNull(callback);

        var handle = new SceneSystemHandle(
            this,
            _nextSequence++,
            phase,
            order,
            name,
            callback,
            enabled,
            runWhenPaused);
        _systems.Add(handle);
        return handle;
    }

    /// <summary>Removes a previously registered system.</summary>
    /// <param name="handle">Handle returned by <see cref="Add"/>.</param>
    /// <returns><see langword="true"/> when removed; <see langword="false"/> when already removed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="handle"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the handle belongs to another scheduler.</exception>
    public bool Remove(SceneSystemHandle handle)
    {
        ArgumentNullException.ThrowIfNull(handle);

        if (!ReferenceEquals(handle.Owner, this))
        {
            throw new InvalidOperationException("The system handle belongs to a different scheduler.");
        }

        if (!handle.IsRegistered)
        {
            return false;
        }

        _systems.Remove(handle);
        handle.IsRegistered = false;
        return true;
    }

    /// <summary>Removes all registered systems and invalidates their handles.</summary>
    public void Clear()
    {
        foreach (var handle in _systems)
        {
            handle.IsRegistered = false;
        }

        _systems.Clear();
    }

    /// <summary>
    /// Dispatches the enabled systems registered for <paramref name="phase"/> against
    /// <paramref name="scene"/>.
    /// </summary>
    /// <remarks>
    /// A snapshot of systems for the phase is ordered at the start of the call. Systems added
    /// during dispatch wait for the next call; systems removed before their turn are skipped.
    /// Exceptions are collected so remaining systems still run, then the single original exception
    /// (or an <see cref="AggregateException"/> for multiple failures) is rethrown.
    /// </remarks>
    /// <param name="scene">Scene passed to each system context.</param>
    /// <param name="phase">Phase to dispatch.</param>
    /// <param name="deltaSeconds">Elapsed time in seconds (non-negative, finite).</param>
    /// <param name="totalSeconds">Accumulated time in seconds (non-negative, finite).</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scene"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an argument is invalid or unknown.</exception>
    /// <exception cref="InvalidOperationException">Thrown when called re-entrantly from a system callback.</exception>
    public void Run(Scene scene, SceneSystemPhase phase, float deltaSeconds, float totalSeconds = 0f)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ValidatePhase(phase);
        ValidateTime(deltaSeconds, nameof(deltaSeconds));
        ValidateTime(totalSeconds, nameof(totalSeconds));

        if (_isRunning)
        {
            throw new InvalidOperationException(
                "SceneSystemScheduler.Run cannot be called re-entrantly from a running system.");
        }

        _isRunning = true;

        try
        {
            var snapshot = new List<SceneSystemHandle>();
            foreach (var handle in _systems)
            {
                if (handle.Phase == phase)
                {
                    snapshot.Add(handle);
                }
            }

            snapshot.Sort(static (left, right) =>
            {
                var order = left.Order.CompareTo(right.Order);
                return order != 0 ? order : left.Sequence.CompareTo(right.Sequence);
            });

            var context = new SceneSystemContext(scene, phase, deltaSeconds, totalSeconds);
            List<Exception>? failures = null;

            foreach (var handle in snapshot)
            {
                if (!handle.IsRegistered || !handle.Enabled)
                {
                    continue;
                }

                if (scene.IsPaused && phase != SceneSystemPhase.Render && !handle.RunWhenPaused)
                {
                    continue;
                }

                try
                {
                    handle.Callback(context);
                }
                catch (Exception exception)
                {
                    failures ??= [];
                    failures.Add(exception);
                }
            }

            if (failures is { Count: 1 })
            {
                ExceptionDispatchInfo.Capture(failures[0]).Throw();
            }

            if (failures is { Count: > 1 })
            {
                throw new AggregateException("One or more scene systems failed during phase dispatch.", failures);
            }
        }
        finally
        {
            _isRunning = false;
        }
    }

    private static void ValidatePhase(SceneSystemPhase phase)
    {
        if (!Enum.IsDefined(phase))
        {
            throw new ArgumentOutOfRangeException(nameof(phase), phase, "Unknown scene system phase.");
        }
    }

    private static void ValidateTime(float value, string paramName)
    {
        if (!float.IsFinite(value) || value < 0f)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Time values must be finite and non-negative.");
        }
    }
}
