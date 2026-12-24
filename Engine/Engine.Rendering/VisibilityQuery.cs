using System.Numerics;
using Engine.Scene;
using SceneType = Engine.Scene.Scene;

namespace Engine.Rendering;

/// <summary>
/// Reusable CPU visibility query snapshot for repeated raycasts/line-of-sight tests against one
/// scene state (for example visibility grids, AI vision scans or batched trigger checks). Call
/// <see cref="Rebuild"/> after occluder entities/transforms change; no graphics context is needed.
/// </summary>
public sealed class VisibilityQuery
{
    private readonly VisibilityOccluderSet _occluders = new();
    private bool _hasSnapshot;

    /// <summary>Gets whether <see cref="Rebuild"/> has been called at least once.</summary>
    public bool HasSnapshot => _hasSnapshot;

    /// <summary>Captures the current live box/polygon occluders and transforms of <paramref name="scene"/>.</summary>
    /// <param name="scene">Scene whose occluders should be snapshotted.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scene"/> is null.</exception>
    public void Rebuild(SceneType scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        _occluders.Build(scene);
        _hasSnapshot = true;
    }

    /// <summary>
    /// Casts a ray from <paramref name="origin"/> along <paramref name="direction"/> up to
    /// <paramref name="maxDistance"/> against the cached occluder snapshot.
    /// </summary>
    /// <param name="origin">World-space ray origin (finite).</param>
    /// <param name="direction">Non-zero finite ray direction; normalized internally.</param>
    /// <param name="maxDistance">Maximum ray distance (finite, greater than zero).</param>
    /// <param name="hit">Nearest hit when the method returns <see langword="true"/>.</param>
    /// <param name="ignoreEntity">Optional entity whose occluders are skipped.</param>
    /// <returns><see langword="true"/> when an occluder edge was hit within the distance.</returns>
    /// <exception cref="InvalidOperationException">Thrown before <see cref="Rebuild"/> has been called.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when origin/direction/maxDistance are not finite or valid.</exception>
    public bool TryRaycast(
        Vector2 origin,
        Vector2 direction,
        float maxDistance,
        out VisibilityHit2D hit,
        Entity? ignoreEntity = null)
    {
        EnsureSnapshot();
        ValidatePoint(origin, nameof(origin));

        if (!float.IsFinite(direction.X) || !float.IsFinite(direction.Y) || direction.LengthSquared() <= 1e-12f)
        {
            throw new ArgumentOutOfRangeException(nameof(direction), direction, "Ray direction must be finite and non-zero.");
        }

        if (!float.IsFinite(maxDistance) || maxDistance <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDistance), maxDistance, "Ray distance must be finite and greater than zero.");
        }

        var normalized = Vector2.Normalize(direction);
        return _occluders.TryRaycastSegment(origin, origin + (normalized * maxDistance), out hit, ignoreEntity, null);
    }

    /// <summary>
    /// Tests whether the straight segment from <paramref name="origin"/> to
    /// <paramref name="target"/> is within <paramref name="maxDistance"/> and unobstructed in the
    /// cached occluder snapshot.
    /// </summary>
    /// <param name="origin">World-space segment start (finite).</param>
    /// <param name="target">World-space segment end (finite).</param>
    /// <param name="maxDistance">Maximum allowed distance (finite, greater than zero).</param>
    /// <param name="ignoreEntity">Optional entity whose occluders are skipped.</param>
    /// <returns><see langword="true"/> when in range and unobstructed.</returns>
    /// <exception cref="InvalidOperationException">Thrown before <see cref="Rebuild"/> has been called.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when origin/target/maxDistance are not finite or valid.</exception>
    public bool HasLineOfSight(
        Vector2 origin,
        Vector2 target,
        float maxDistance,
        Entity? ignoreEntity = null)
    {
        EnsureSnapshot();
        ValidatePoint(origin, nameof(origin));
        ValidatePoint(target, nameof(target));

        if (!float.IsFinite(maxDistance) || maxDistance <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDistance), maxDistance, "Maximum distance must be finite and greater than zero.");
        }

        var delta = target - origin;
        var distanceSquared = delta.LengthSquared();

        if (!float.IsFinite(distanceSquared))
        {
            throw new ArgumentOutOfRangeException(nameof(target), target, "Target offset must be finite.");
        }

        if (distanceSquared <= 1e-12f)
        {
            return true;
        }

        if (distanceSquared > maxDistance * maxDistance)
        {
            return false;
        }

        return !_occluders.SegmentBlocked(origin, target, ignoreEntity, null);
    }

    /// <summary>
    /// Computes the visible-area boundary polygon for a point sensor inside a cone or full circle
    /// against the cached occluder snapshot. Boundary points are ordered by angle around
    /// <paramref name="origin"/> for triangle-fan rendering (fan origin = <paramref name="origin"/>;
    /// full circles close implicitly, cones span the start/end FOV rays).
    /// </summary>
    /// <param name="origin">World-space sensor origin (finite).</param>
    /// <param name="direction">Non-zero finite center direction; normalized internally.</param>
    /// <param name="radius">Maximum visibility radius (finite, greater than zero).</param>
    /// <param name="fieldOfViewDegrees">Field of view in (0, 360] degrees (360 = full circle).</param>
    /// <param name="polygon">Destination list; cleared and filled with boundary points.</param>
    /// <param name="ignoreEntity">Optional entity whose occluders are skipped.</param>
    /// <exception cref="InvalidOperationException">Thrown before <see cref="Rebuild"/> has been called.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="polygon"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when origin/direction/radius/FOV are not finite or valid.</exception>
    public void ComputeVisibilityPolygon(
        Vector2 origin,
        Vector2 direction,
        float radius,
        float fieldOfViewDegrees,
        List<Vector2> polygon,
        Entity? ignoreEntity = null)
    {
        EnsureSnapshot();
        ArgumentNullException.ThrowIfNull(polygon);
        ValidatePoint(origin, nameof(origin));

        if (!float.IsFinite(direction.X) || !float.IsFinite(direction.Y) || direction.LengthSquared() <= 1e-12f)
        {
            throw new ArgumentOutOfRangeException(nameof(direction), direction, "Sensor direction must be finite and non-zero.");
        }

        if (!float.IsFinite(radius) || radius <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(radius), radius, "Sensor radius must be finite and greater than zero.");
        }

        if (!float.IsFinite(fieldOfViewDegrees) || fieldOfViewDegrees <= 0f || fieldOfViewDegrees > 360f)
        {
            throw new ArgumentOutOfRangeException(nameof(fieldOfViewDegrees), fieldOfViewDegrees, "Field of view must be finite and in (0, 360] degrees.");
        }

        polygon.Clear();

        var normalized = Vector2.Normalize(direction);
        var baseAngle = MathF.Atan2(normalized.Y, normalized.X);
        var fullCircle = fieldOfViewDegrees >= 359.999f;
        var halfAngle = fieldOfViewDegrees * 0.5f * (MathF.PI / 180f);
        var startAngle = fullCircle ? -MathF.PI : baseAngle - halfAngle;
        var span = fullCircle ? MathF.PI * 2f : halfAngle * 2f;

        _angles.Clear();
        var segments = Math.Max(8, (int)MathF.Ceiling(fieldOfViewDegrees / 3.5f));
        var uniformCount = fullCircle ? segments : segments + 1;

        for (var index = 0; index < uniformCount; index++)
        {
            _angles.Add(startAngle + (span * index / segments));
        }

        _occluderVertices.Clear();
        _occluders.CollectVertices(_occluderVertices, ignoreEntity);

        for (var index = 0; index < _occluderVertices.Count; index++)
        {
            var offset = _occluderVertices[index] - origin;
            var distanceSquared = offset.LengthSquared();

            if (distanceSquared <= 1e-10f || distanceSquared > radius * radius)
            {
                continue;
            }

            var angle = MathF.Atan2(offset.Y, offset.X);

            if (fullCircle)
            {
                var relative = NormalizeToSpan(angle - startAngle, span);
                _angles.Add(startAngle + relative);
                _angles.Add(startAngle + NormalizeToSpan(relative - AngleEpsilon, span));
                _angles.Add(startAngle + NormalizeToSpan(relative + AngleEpsilon, span));
            }
            else
            {
                var difference = WrapSigned(angle - baseAngle);

                if (MathF.Abs(difference) > halfAngle + 1e-4f)
                {
                    continue;
                }

                var clamped = Math.Clamp(difference, -halfAngle, halfAngle);
                var relative = clamped + halfAngle;
                _angles.Add(startAngle + relative);
                _angles.Add(startAngle + MathF.Max(0f, relative - AngleEpsilon));
                _angles.Add(startAngle + MathF.Min(span, relative + AngleEpsilon));
            }
        }

        _angles.Sort();
        var lastAngle = float.NegativeInfinity;

        for (var index = 0; index < _angles.Count; index++)
        {
            var angle = _angles[index];

            if (angle - lastAngle < MinAngleSeparation)
            {
                continue;
            }

            lastAngle = angle;
            var rayDirection = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            var edgePoint = origin + (rayDirection * radius);
            var distance = radius;

            if (_occluders.TryRaycastSegment(origin, edgePoint, out var hit, ignoreEntity, null))
            {
                distance = MathF.Min(hit.Distance, radius);
            }

            if (!float.IsFinite(distance) || distance < 0f)
            {
                distance = 0f;
            }

            polygon.Add(origin + (rayDirection * distance));
        }
    }

    private const float AngleEpsilon = 0.0005f;
    private const float MinAngleSeparation = 1e-5f;
    private readonly List<Vector2> _occluderVertices = [];
    private readonly List<float> _angles = [];

    private static float NormalizeToSpan(float angle, float span)
    {
        angle -= span * MathF.Floor(angle / span);

        if (angle >= span)
        {
            angle -= span;
        }

        return angle < 0f ? 0f : angle;
    }

    private static float WrapSigned(float angle)
    {
        var fullTurn = MathF.PI * 2f;
        return angle - (fullTurn * MathF.Floor((angle + MathF.PI) / fullTurn));
    }

    private void EnsureSnapshot()
    {
        if (!_hasSnapshot)
        {
            throw new InvalidOperationException("Call Rebuild before querying a VisibilityQuery.");
        }
    }

    private static void ValidatePoint(Vector2 point, string parameterName)
    {
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
        {
            throw new ArgumentOutOfRangeException(parameterName, point, "Point coordinates must be finite.");
        }
    }
}
