using System.Numerics;
using Engine.Scene;
using SceneType = Engine.Scene.Scene;

namespace Engine.Rendering;

/// <summary>
/// Synchronous CPU visibility queries over a scene's <see cref="BoxOccluder2D"/> and
/// <see cref="PolygonOccluder2D"/> components. Runs without a graphics context and can be called
/// from update/fixed-update gameplay code; single-threaded.
/// </summary>
public static class Visibility2D
{
    /// <summary>
    /// Casts a ray from <paramref name="origin"/> along <paramref name="direction"/> up to
    /// <paramref name="maxDistance"/> and returns the nearest occluder edge hit.
    /// </summary>
    /// <param name="scene">Scene whose live occluder entities are tested.</param>
    /// <param name="origin">World-space ray origin (finite).</param>
    /// <param name="direction">Non-zero finite ray direction; normalized internally.</param>
    /// <param name="maxDistance">Maximum ray distance (finite, greater than zero).</param>
    /// <param name="hit">Nearest hit when the method returns <see langword="true"/>.</param>
    /// <param name="ignoreEntity">Optional entity whose occluders are skipped (for example the source entity).</param>
    /// <returns><see langword="true"/> when an occluder edge was hit within the distance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scene"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when origin/direction/maxDistance are not finite or valid.</exception>
    public static bool TryRaycast(
        SceneType scene,
        Vector2 origin,
        Vector2 direction,
        float maxDistance,
        out VisibilityHit2D hit,
        Entity? ignoreEntity = null)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ValidatePoint(origin, nameof(origin));

        if (!float.IsFinite(direction.X) || !float.IsFinite(direction.Y) || direction.LengthSquared() <= 1e-12f)
        {
            throw new ArgumentOutOfRangeException(nameof(direction), direction, "Ray direction must be finite and non-zero.");
        }

        if (!float.IsFinite(maxDistance) || maxDistance <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDistance), maxDistance, "Ray distance must be finite and greater than zero.");
        }

        var occluders = new VisibilityOccluderSet();
        occluders.Build(scene);
        var normalized = Vector2.Normalize(direction);
        var end = origin + (normalized * maxDistance);
        return occluders.TryRaycastSegment(origin, end, out hit, ignoreEntity, null);
    }

    /// <summary>
    /// Tests whether the straight segment from <paramref name="origin"/> to
    /// <paramref name="target"/> is within <paramref name="maxDistance"/> and not blocked by an
    /// occluder edge.
    /// </summary>
    /// <param name="scene">Scene whose live occluder entities are tested.</param>
    /// <param name="origin">World-space segment start (finite).</param>
    /// <param name="target">World-space segment end (finite).</param>
    /// <param name="maxDistance">Maximum allowed distance (finite, greater than zero).</param>
    /// <param name="ignoreEntity">Optional entity whose occluders are skipped (for example the source entity).</param>
    /// <returns><see langword="true"/> when in range and unobstructed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scene"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when origin/target/maxDistance are not finite or valid.</exception>
    public static bool HasLineOfSight(
        SceneType scene,
        Vector2 origin,
        Vector2 target,
        float maxDistance,
        Entity? ignoreEntity = null)
    {
        ArgumentNullException.ThrowIfNull(scene);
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

        var occluders = new VisibilityOccluderSet();
        occluders.Build(scene);
        return !occluders.SegmentBlocked(origin, target, ignoreEntity, null);
    }

    /// <summary>
    /// Computes a visible-area boundary polygon for a point sensor inside a cone or full circle,
    /// clipping against the scene occluders and <paramref name="radius"/>. Results are ordered by
    /// angle around <paramref name="origin"/> for triangle-fan rendering (fan origin =
    /// <paramref name="origin"/>; full-circle polygons close implicitly, cone polygons span from the
    /// start to end field-of-view ray).
    /// </summary>
    /// <param name="scene">Scene whose live occluder entities are tested.</param>
    /// <param name="origin">World-space sensor origin (finite).</param>
    /// <param name="direction">Non-zero finite center direction; normalized internally.</param>
    /// <param name="radius">Maximum visibility radius (finite, greater than zero).</param>
    /// <param name="fieldOfViewDegrees">Field of view in (0, 360] degrees (360 = full circle).</param>
    /// <param name="polygon">Destination list; cleared and filled with boundary points.</param>
    /// <param name="ignoreEntity">Optional entity whose occluders are skipped.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scene"/> or <paramref name="polygon"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when origin/direction/radius/FOV are not finite or valid.</exception>
    public static void ComputeVisibilityPolygon(
        SceneType scene,
        Vector2 origin,
        Vector2 direction,
        float radius,
        float fieldOfViewDegrees,
        List<Vector2> polygon,
        Entity? ignoreEntity = null)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(polygon);
        var query = new VisibilityQuery();
        query.Rebuild(scene);
        query.ComputeVisibilityPolygon(origin, direction, radius, fieldOfViewDegrees, polygon, ignoreEntity);
    }

    private static void ValidatePoint(Vector2 point, string parameterName)
    {
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
        {
            throw new ArgumentOutOfRangeException(parameterName, point, "Point coordinates must be finite.");
        }
    }
}

internal static class VisibilityGeometry
{
    public static Vector2 TransformPoint(Vector2 local, in Matrix4x4 matrix)
    {
        var world = Vector3.Transform(new Vector3(local.X, local.Y, 0f), matrix);
        return new Vector2(world.X, world.Y);
    }

    public static Vector2 WorldOrigin(in Matrix4x4 matrix)
    {
        var world = Vector3.Transform(Vector3.Zero, matrix);
        return new Vector2(world.X, world.Y);
    }

    public static bool TrySegmentIntersection(
        Vector2 a,
        Vector2 b,
        Vector2 c,
        Vector2 d,
        out float t)
    {
        var ab = b - a;
        var cd = d - c;
        var denominator = (ab.X * cd.Y) - (ab.Y * cd.X);

        if (MathF.Abs(denominator) < 1e-8f)
        {
            t = 0f;
            return false;
        }

        var ac = c - a;
        t = ((ac.X * cd.Y) - (ac.Y * cd.X)) / denominator;

        if (t is < 0f or > 1f)
        {
            return false;
        }

        var u = ((ac.X * ab.Y) - (ac.Y * ab.X)) / denominator;
        return u is >= 0f and <= 1f;
    }

    public static bool SegmentIntersectsAabb(
        Vector2 origin,
        Vector2 end,
        float minX,
        float minY,
        float maxX,
        float maxY)
    {
        var direction = end - origin;
        var tMin = 0f;
        var tMax = 1f;
        return ClipAxis(origin.X, direction.X, minX, maxX, ref tMin, ref tMax) &&
               ClipAxis(origin.Y, direction.Y, minY, maxY, ref tMin, ref tMax);
    }

    private static bool ClipAxis(
        float origin,
        float direction,
        float min,
        float max,
        ref float tMin,
        ref float tMax)
    {
        if (MathF.Abs(direction) < 1e-8f)
        {
            return origin >= min && origin <= max;
        }

        var inverse = 1f / direction;
        var t1 = (min - origin) * inverse;
        var t2 = (max - origin) * inverse;

        if (t1 > t2)
        {
            (t1, t2) = (t2, t1);
        }

        tMin = MathF.Max(tMin, t1);
        tMax = MathF.Min(tMax, t2);
        return tMin <= tMax;
    }
}

/// <summary>
/// Reusable flattened occluder snapshot (world-space edge points + AABBs) for one scene scan.
/// </summary>
internal sealed class VisibilityOccluderSet
{
    private readonly List<Vector2> _points = [];
    private readonly List<OccluderShape> _shapes = [];
    private readonly Vector2[] _boxPoints = new Vector2[4];

    public void Build(SceneType scene)
    {
        _points.Clear();
        _shapes.Clear();

        var entities = scene.Entities;

        for (var entityIndex = 0; entityIndex < entities.Count; entityIndex++)
        {
            var entity = entities[entityIndex];

            if (entity.IsDestroyed)
            {
                continue;
            }

            var box = entity.GetComponent<BoxOccluder2D>();

            if (box is not null)
            {
                var halfX = box.Size.X * 0.5f;
                var halfY = box.Size.Y * 0.5f;
                var offset = box.Offset;
                _boxPoints[0] = new Vector2(offset.X - halfX, offset.Y - halfY);
                _boxPoints[1] = new Vector2(offset.X + halfX, offset.Y - halfY);
                _boxPoints[2] = new Vector2(offset.X + halfX, offset.Y + halfY);
                _boxPoints[3] = new Vector2(offset.X - halfX, offset.Y + halfY);
                AddShape(entity, _boxPoints);
            }

            var polygon = entity.GetComponent<PolygonOccluder2D>();

            if (polygon is not null)
            {
                AddShape(entity, polygon.LocalPointSpan);
            }
        }
    }

    public void CollectVertices(List<Vector2> destination, Entity? ignoreEntity)
    {
        destination.Clear();

        for (var shapeIndex = 0; shapeIndex < _shapes.Count; shapeIndex++)
        {
            var shape = _shapes[shapeIndex];

            if (ReferenceEquals(shape.Entity, ignoreEntity))
            {
                continue;
            }

            for (var edgeIndex = 0; edgeIndex < shape.PointCount; edgeIndex++)
            {
                destination.Add(_points[shape.PointStart + edgeIndex]);
            }
        }
    }

    public bool TryRaycastSegment(
        Vector2 origin,
        Vector2 end,
        out VisibilityHit2D hit,
        Entity? ignoreEntityA,
        Entity? ignoreEntityB)
    {
        var found = false;
        var nearestT = float.PositiveInfinity;
        Entity? nearestEntity = null;

        for (var shapeIndex = 0; shapeIndex < _shapes.Count; shapeIndex++)
        {
            var shape = _shapes[shapeIndex];

            if (IsIgnored(shape.Entity, ignoreEntityA, ignoreEntityB))
            {
                continue;
            }

            if (!VisibilityGeometry.SegmentIntersectsAabb(origin, end, shape.MinX, shape.MinY, shape.MaxX, shape.MaxY))
            {
                continue;
            }

            for (var edgeIndex = 0; edgeIndex < shape.PointCount; edgeIndex++)
            {
                var start = _points[shape.PointStart + edgeIndex];
                var edgeEnd = _points[shape.PointStart + ((edgeIndex + 1) % shape.PointCount)];

                if (VisibilityGeometry.TrySegmentIntersection(origin, end, start, edgeEnd, out var t) && t < nearestT)
                {
                    nearestT = t;
                    nearestEntity = shape.Entity;
                    found = true;
                }
            }
        }

        if (!found || nearestEntity is null)
        {
            hit = default;
            return false;
        }

        var point = origin + ((end - origin) * nearestT);
        hit = new VisibilityHit2D(Vector2.Distance(origin, point), point, nearestEntity);
        return true;
    }

    public bool SegmentBlocked(
        Vector2 origin,
        Vector2 target,
        Entity? ignoreEntityA,
        Entity? ignoreEntityB) =>
        TryRaycastSegment(origin, target, out _, ignoreEntityA, ignoreEntityB);

    private void AddShape(Entity entity, ReadOnlySpan<Vector2> localPoints)
    {
        var matrix = entity.Transform.WorldMatrix;
        var start = _points.Count;
        var minX = float.PositiveInfinity;
        var minY = float.PositiveInfinity;
        var maxX = float.NegativeInfinity;
        var maxY = float.NegativeInfinity;

        for (var index = 0; index < localPoints.Length; index++)
        {
            var world = VisibilityGeometry.TransformPoint(localPoints[index], matrix);

            if (!float.IsFinite(world.X) || !float.IsFinite(world.Y))
            {
                _points.RemoveRange(start, index);
                return;
            }

            _points.Add(world);
            minX = MathF.Min(minX, world.X);
            minY = MathF.Min(minY, world.Y);
            maxX = MathF.Max(maxX, world.X);
            maxY = MathF.Max(maxY, world.Y);
        }

        if (localPoints.Length >= 3)
        {
            _shapes.Add(new OccluderShape(entity, start, localPoints.Length, minX, minY, maxX, maxY));
        }
        else
        {
            _points.RemoveRange(start, localPoints.Length);
        }
    }

    private static bool IsIgnored(Entity entity, Entity? first, Entity? second) =>
        ReferenceEquals(entity, first) || ReferenceEquals(entity, second);

    private readonly record struct OccluderShape(
        Entity Entity,
        int PointStart,
        int PointCount,
        float MinX,
        float MinY,
        float MaxX,
        float MaxY);
}
