using System.Numerics;
using Engine.Mathematics;
using Engine.Scene;

namespace Engine.Rendering;

/// <summary>
/// Marks an entity as detectable by <see cref="VisibilitySensor2D"/> systems. The shape is defined in
/// entity-local space (except circle radius, which is in world units) and sampled at representative
/// points for range, field-of-view and line-of-sight checks; the fraction of visible samples is
/// reported in <see cref="VisibilityDetection.VisibleFraction"/>.
/// </summary>
public sealed class VisibilityTarget2D : Component
{
    private static readonly Vector2[] DefaultPolygonPoints =
    [
        new(-0.5f, -0.5f),
        new(0.5f, -0.5f),
        new(0.5f, 0.5f),
        new(-0.5f, 0.5f),
    ];

    private VisibilityShapeKind _shape = VisibilityShapeKind.Circle;
    private float _circleRadius = 0.5f;
    private Vector2 _boxSize = Vector2.One;
    private Polygon2D _polygon = new(DefaultPolygonPoints);

    /// <summary>Gets or sets whether this target participates in sensor scans. Defaults to true.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Gets or sets which shape defines this target's sample points. Defaults to <see cref="VisibilityShapeKind.Circle"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not a defined shape kind.</exception>
    public VisibilityShapeKind Shape
    {
        get => _shape;
        set
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown visibility shape kind.");
            }

            _shape = value;
        }
    }

    /// <summary>Gets or sets the circle radius in world units for <see cref="VisibilityShapeKind.Circle"/> (finite, greater than zero). Defaults to 0.5.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite or not positive.</exception>
    public float CircleRadius
    {
        get => _circleRadius;
        set
        {
            if (!float.IsFinite(value) || value <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Circle radius must be finite and greater than zero.");
            }

            _circleRadius = value;
        }
    }

    /// <summary>Gets or sets the local box size for <see cref="VisibilityShapeKind.Box"/> (finite components, greater than zero). Defaults to 1×1.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a component is not finite or not positive.</exception>
    public Vector2 BoxSize
    {
        get => _boxSize;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || value.X <= 0f || value.Y <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Box size must be finite and positive.");
            }

            _boxSize = value;
        }
    }

    /// <summary>Gets or sets the local-space polygon for <see cref="VisibilityShapeKind.Polygon"/> (non-null). Defaults to a unit square.</summary>
    /// <exception cref="ArgumentNullException">Thrown when the value is null.</exception>
    public Polygon2D Polygon
    {
        get => _polygon;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _polygon = value;
        }
    }

    internal void CollectWorldSamplePoints(List<Vector2> points)
    {
        points.Clear();
        var entity = Entity;

        if (entity is null)
        {
            return;
        }

        var matrix = entity.Transform.WorldMatrix;

        switch (_shape)
        {
            case VisibilityShapeKind.Circle:
                CollectCircleSamples(matrix, points);
                break;

            case VisibilityShapeKind.Box:
                CollectBoxSamples(matrix, points);
                break;

            case VisibilityShapeKind.Polygon:
                CollectPolygonSamples(matrix, points);
                break;
        }
    }

    private void CollectCircleSamples(in Matrix4x4 matrix, List<Vector2> points)
    {
        var center = VisibilityGeometry.WorldOrigin(matrix);
        points.Add(center);

        for (var index = 0; index < 8; index++)
        {
            var angle = index * (MathF.PI / 4f);
            points.Add(center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * _circleRadius));
        }
    }

    private void CollectBoxSamples(in Matrix4x4 matrix, List<Vector2> points)
    {
        var halfX = _boxSize.X * 0.5f;
        var halfY = _boxSize.Y * 0.5f;
        Span<Vector2> local =
        [
            Vector2.Zero,
            new(-halfX, -halfY),
            new(halfX, -halfY),
            new(halfX, halfY),
            new(-halfX, halfY),
            new(-halfX, 0f),
            new(halfX, 0f),
            new(0f, -halfY),
            new(0f, halfY),
        ];

        for (var index = 0; index < local.Length; index++)
        {
            points.Add(VisibilityGeometry.TransformPoint(local[index], matrix));
        }
    }

    private void CollectPolygonSamples(in Matrix4x4 matrix, List<Vector2> points)
    {
        var span = _polygon.PointSpan;
        var sum = Vector2.Zero;

        for (var index = 0; index < span.Length; index++)
        {
            var local = span[index];
            sum += local;
            points.Add(VisibilityGeometry.TransformPoint(local, matrix));
        }

        if (span.Length > 0)
        {
            points.Add(VisibilityGeometry.TransformPoint(sum / span.Length, matrix));
        }
    }
}
