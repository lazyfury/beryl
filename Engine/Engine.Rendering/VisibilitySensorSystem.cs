using System.Numerics;
using Engine.Scene;
using SceneType = Engine.Scene.Scene;

namespace Engine.Rendering;

/// <summary>
/// Scans <see cref="VisibilitySensor2D"/> components against live <see cref="VisibilityTarget2D"/>
/// entities for stealth vision cones and circular light triggers. Pure CPU geometry: call
/// <see cref="Step"/> from update/fixed-update gameplay code; no graphics context is required.
/// Events are raised after the scan completes, in scene order, so handlers may safely modify entities.
/// </summary>
public sealed class VisibilitySensorSystem
{
    private readonly Dictionary<SceneType, SceneState> _scenes = [];
    private readonly List<PendingEvent> _pendingEvents = [];

    /// <summary>Raised after <see cref="Step"/> when a sensor begins seeing a target.</summary>
    public event Action<VisibilitySensor2D, VisibilityDetection>? TargetEntered;

    /// <summary>Raised after <see cref="Step"/> when a sensor stops seeing a target (moved away, blocked, disabled or destroyed).</summary>
    public event Action<VisibilitySensor2D, VisibilityDetection>? TargetExited;

    /// <summary>
    /// Recomputes visible targets for every enabled sensor in <paramref name="scene"/> and raises
    /// enter/exit events for changes since the previous call for that scene. Sensors/targets that
    /// were disabled, destroyed or removed raise exit events for their previously visible targets.
    /// </summary>
    /// <param name="scene">Scene to scan.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scene"/> is null.</exception>
    public void Step(SceneType scene)
    {
        ArgumentNullException.ThrowIfNull(scene);

        if (!_scenes.TryGetValue(scene, out var state))
        {
            state = new SceneState();
            _scenes[scene] = state;
        }

        state.Occluders.Build(scene);
        state.Sensors.Clear();
        state.ActiveSensors.Clear();
        state.Targets.Clear();
        _pendingEvents.Clear();

        var entities = scene.Entities;

        for (var entityIndex = 0; entityIndex < entities.Count; entityIndex++)
        {
            var entity = entities[entityIndex];

            if (entity.IsDestroyed)
            {
                continue;
            }

            if (entity.TryGetComponent<VisibilitySensor2D>(out var sensor) && sensor is not null && sensor.Enabled)
            {
                state.Sensors.Add(sensor);
                state.ActiveSensors.Add(sensor);
            }

            if (entity.TryGetComponent<VisibilityTarget2D>(out var target) && target is not null && target.Enabled)
            {
                state.Targets.Add(target);
            }
        }

        for (var sensorIndex = 0; sensorIndex < state.Sensors.Count; sensorIndex++)
        {
            var sensor = state.Sensors[sensorIndex];

            if (!state.States.TryGetValue(sensor, out var sensorState))
            {
                sensorState = new SensorState();
                state.States.Add(sensor, sensorState);
            }

            var current = sensorState.Current;
            current.Clear();
            ComputeDetections(sensor, state, current);
            CompareDetections(sensor, sensorState.Previous, current);
            sensor.SetVisibleTargets(current);
            (sensorState.Previous, sensorState.Current) = (sensorState.Current, sensorState.Previous);
        }

        state.StaleSensors.Clear();

        foreach (var pair in state.States)
        {
            if (!state.ActiveSensors.Contains(pair.Key))
            {
                state.StaleSensors.Add(pair.Key);
            }
        }

        for (var staleIndex = 0; staleIndex < state.StaleSensors.Count; staleIndex++)
        {
            var stale = state.StaleSensors[staleIndex];
            var sensorState = state.States[stale];

            for (var detectionIndex = 0; detectionIndex < sensorState.Previous.Count; detectionIndex++)
            {
                _pendingEvents.Add(new PendingEvent(stale, sensorState.Previous[detectionIndex], false));
            }

            stale.ClearVisibleTargets();
            state.States.Remove(stale);
        }

        DispatchEvents();
    }

    private static void ComputeDetections(VisibilitySensor2D sensor, SceneState state, List<VisibilityDetection> detections)
    {
        var sensorEntity = sensor.Entity;

        if (sensorEntity is null)
        {
            return;
        }

        var origin = VisibilityGeometry.WorldOrigin(sensorEntity.Transform.WorldMatrix);
        var direction = sensor.Direction;
        var fullCircle = sensor.FieldOfViewDegrees >= 359.999f;
        var cosHalfAngle = fullCircle
            ? -1f
            : MathF.Cos(sensor.FieldOfViewDegrees * 0.5f * (MathF.PI / 180f));
        var radiusSquared = sensor.Radius * sensor.Radius;

        for (var targetIndex = 0; targetIndex < state.Targets.Count; targetIndex++)
        {
            var target = state.Targets[targetIndex];
            var targetEntity = target.Entity;

            if (targetEntity is null || targetEntity.IsDestroyed)
            {
                continue;
            }

            var samples = state.SamplePoints;
            target.CollectWorldSamplePoints(samples);

            if (samples.Count == 0)
            {
                continue;
            }

            var visibleCount = 0;

            for (var sampleIndex = 0; sampleIndex < samples.Count; sampleIndex++)
            {
                var sample = samples[sampleIndex];
                var offset = sample - origin;
                var distanceSquared = offset.LengthSquared();

                if (!float.IsFinite(distanceSquared) || distanceSquared > radiusSquared)
                {
                    continue;
                }

                if (!fullCircle && distanceSquared > 1e-12f)
                {
                    var dot = Vector2.Dot(offset, direction) / MathF.Sqrt(distanceSquared);

                    if (dot < cosHalfAngle - 1e-5f)
                    {
                        continue;
                    }
                }

                if (sensor.RequireLineOfSight &&
                    state.Occluders.SegmentBlocked(origin, sample, sensorEntity, targetEntity))
                {
                    continue;
                }

                visibleCount++;
            }

            if (visibleCount == 0)
            {
                continue;
            }

            var targetOrigin = VisibilityGeometry.WorldOrigin(targetEntity.Transform.WorldMatrix);
            detections.Add(new VisibilityDetection(
                targetEntity,
                target,
                Vector2.Distance(origin, targetOrigin),
                visibleCount / (float)samples.Count));
        }
    }

    private void CompareDetections(
        VisibilitySensor2D sensor,
        List<VisibilityDetection> previous,
        List<VisibilityDetection> current)
    {
        for (var currentIndex = 0; currentIndex < current.Count; currentIndex++)
        {
            var detection = current[currentIndex];
            var wasVisible = false;

            for (var previousIndex = 0; previousIndex < previous.Count; previousIndex++)
            {
                if (ReferenceEquals(previous[previousIndex].Entity, detection.Entity))
                {
                    wasVisible = true;
                    break;
                }
            }

            if (!wasVisible)
            {
                _pendingEvents.Add(new PendingEvent(sensor, detection, true));
            }
        }

        for (var previousIndex = 0; previousIndex < previous.Count; previousIndex++)
        {
            var detection = previous[previousIndex];
            var stillVisible = false;

            for (var currentIndex = 0; currentIndex < current.Count; currentIndex++)
            {
                if (ReferenceEquals(current[currentIndex].Entity, detection.Entity))
                {
                    stillVisible = true;
                    break;
                }
            }

            if (!stillVisible)
            {
                _pendingEvents.Add(new PendingEvent(sensor, detection, false));
            }
        }
    }

    private void DispatchEvents()
    {
        try
        {
            for (var index = 0; index < _pendingEvents.Count; index++)
            {
                var pending = _pendingEvents[index];

                if (pending.Entered)
                {
                    TargetEntered?.Invoke(pending.Sensor, pending.Detection);
                }
                else
                {
                    TargetExited?.Invoke(pending.Sensor, pending.Detection);
                }
            }
        }
        finally
        {
            _pendingEvents.Clear();
        }
    }

    private sealed class SceneState
    {
        public VisibilityOccluderSet Occluders { get; } = new();

        public List<VisibilitySensor2D> Sensors { get; } = [];

        public HashSet<VisibilitySensor2D> ActiveSensors { get; } = [];

        public List<VisibilitySensor2D> StaleSensors { get; } = [];

        public List<VisibilityTarget2D> Targets { get; } = [];

        public List<Vector2> SamplePoints { get; } = [];

        public Dictionary<VisibilitySensor2D, SensorState> States { get; } = [];
    }

    private sealed class SensorState
    {
        public List<VisibilityDetection> Previous { get; set; } = [];

        public List<VisibilityDetection> Current { get; set; } = [];
    }

    private readonly record struct PendingEvent(VisibilitySensor2D Sensor, VisibilityDetection Detection, bool Entered);
}
