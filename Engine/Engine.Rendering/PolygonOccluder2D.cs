using System.Numerics;
using Engine.Mathematics;
using Engine.Scene;

namespace Engine.Rendering;

/// <summary>
/// Polygon-shaped 2D shadow occluder for <see cref="Lighting2DRenderer"/>. Vertices are edited in
/// local space (at least 3 points, convex or concave simple polygon) and transformed to world space
/// by the owning entity's transform; every polygon edge can cast a hard shadow. Invisible by itself;
/// pair it with a <see cref="SpriteRenderer"/> or other visuals. Defaults to a unit square.
/// </summary>
public sealed class PolygonOccluder2D : Component
{
    private static readonly Vector2[] DefaultPoints =
    [
        new(-0.5f, -0.5f),
        new(0.5f, -0.5f),
        new(0.5f, 0.5f),
        new(-0.5f, 0.5f),
    ];

    private Polygon2D _polygon;

    /// <summary>Creates a unit-square polygon occluder.</summary>
    public PolygonOccluder2D()
    {
        _polygon = new Polygon2D(DefaultPoints);
    }

    /// <summary>Creates a polygon occluder from ordered local-space points.</summary>
    /// <param name="points">At least three finite points; first/last edge closes implicitly.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="points"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when fewer than three points or zero area.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a point is not finite.</exception>
    public PolygonOccluder2D(IReadOnlyList<Vector2> points)
    {
        _polygon = new Polygon2D(points);
    }

    /// <summary>Gets the number of local-space vertices.</summary>
    public int PointCount => _polygon.Count;

    /// <summary>Gets the local-space polygon vertices as a read-only list.</summary>
    public IReadOnlyList<Vector2> Points => _polygon.Points;

    /// <summary>Gets the polygon area in square local units.</summary>
    public float Area => _polygon.Area;

    internal ReadOnlySpan<Vector2> LocalPointSpan => _polygon.PointSpan;

    /// <summary>Replaces all local-space polygon points.</summary>
    /// <param name="points">At least three finite points; first/last edge closes implicitly.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="points"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when fewer than three points or zero area.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a point is not finite.</exception>
    public void SetPoints(IReadOnlyList<Vector2> points)
    {
        var polygon = new Polygon2D(points);
        _polygon = polygon;
    }

    /// <summary>Moves one polygon vertex to a new local-space position.</summary>
    /// <param name="index">Vertex index in [0, <see cref="PointCount"/>).</param>
    /// <param name="point">New finite local-space position.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when the index is out of range or the point is not finite.
    /// </exception>
    /// <exception cref="ArgumentException">Thrown when the edited polygon becomes degenerate (zero area).</exception>
    public void SetPoint(int index, Vector2 point)
    {
        if (index < 0 || index >= _polygon.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Point index is outside the polygon.");
        }

        var updated = new Vector2[_polygon.Count];
        _polygon.PointSpan.CopyTo(updated);
        updated[index] = point;
        var polygon = new Polygon2D(updated);
        _polygon = polygon;
    }

    /// <summary>Appends a new vertex to the polygon (inserted between the last and first edge).</summary>
    /// <param name="point">Finite local-space position.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the point is not finite.</exception>
    /// <exception cref="ArgumentException">Thrown when the resulting polygon is degenerate.</exception>
    public void AddPoint(Vector2 point)
    {
        var updated = new Vector2[_polygon.Count + 1];
        _polygon.PointSpan.CopyTo(updated);
        updated[^1] = point;
        var polygon = new Polygon2D(updated);
        _polygon = polygon;
    }

    /// <summary>Removes a vertex; the polygon must keep at least three points.</summary>
    /// <param name="index">Vertex index in [0, <see cref="PointCount"/>).</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the index is out of range.</exception>
    /// <exception cref="InvalidOperationException">Thrown when removing would leave fewer than three points.</exception>
    /// <exception cref="ArgumentException">Thrown when the resulting polygon is degenerate.</exception>
    public void RemovePoint(int index)
    {
        if (index < 0 || index >= _polygon.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Point index is outside the polygon.");
        }

        if (_polygon.Count <= 3)
        {
            throw new InvalidOperationException("A polygon must keep at least three points.");
        }

        var updated = new Vector2[_polygon.Count - 1];
        var target = 0;

        for (var source = 0; source < _polygon.Count; source++)
        {
            if (source != index)
            {
                updated[target++] = _polygon.Points[source];
            }
        }

        var polygon = new Polygon2D(updated);
        _polygon = polygon;
    }
}
