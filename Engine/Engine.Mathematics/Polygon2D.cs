using System.Collections.ObjectModel;
using System.Numerics;

namespace Engine.Mathematics;

/// <summary>
/// Immutable 2D polygon defined by ordered local-space vertices (closed implicitly; do not repeat
/// the first point). Supports convex and concave simple polygons; self-intersection is not validated.
/// </summary>
public sealed class Polygon2D
{
    private readonly Vector2[] _points;
    private readonly ReadOnlyCollection<Vector2> _pointsView;

    /// <summary>Creates a validated polygon from ordered local-space points.</summary>
    /// <param name="points">At least three finite points; first/last edge closes implicitly.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="points"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when fewer than three points or the polygon has zero area.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a point component is not finite.</exception>
    public Polygon2D(IReadOnlyList<Vector2> points)
    {
        ArgumentNullException.ThrowIfNull(points);

        if (points.Count < 3)
        {
            throw new ArgumentException("A polygon requires at least three points.", nameof(points));
        }

        _points = new Vector2[points.Count];
        var doubleArea = 0f;

        for (var index = 0; index < points.Count; index++)
        {
            var point = points[index];

            if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
            {
                throw new ArgumentOutOfRangeException(nameof(points), point, "Polygon points must be finite.");
            }

            _points[index] = point;
            var next = points[(index + 1) % points.Count];
            doubleArea += (point.X * next.Y) - (next.X * point.Y);
        }

        if (MathF.Abs(doubleArea) < 1e-8f)
        {
            throw new ArgumentException("Polygon has zero area (degenerate or collinear points).", nameof(points));
        }

        var area = MathF.Abs(doubleArea) * 0.5f;

        if (!float.IsFinite(area))
        {
            throw new ArgumentException("Polygon area must be finite.", nameof(points));
        }

        _pointsView = Array.AsReadOnly(_points);
        Area = area;
    }

    /// <summary>Gets the number of vertices/edges.</summary>
    public int Count => _points.Length;

    /// <summary>Gets the ordered polygon vertices as a read-only list.</summary>
    public IReadOnlyList<Vector2> Points => _pointsView;

    /// <summary>Gets the polygon area (unsigned).</summary>
    public float Area { get; }

    /// <summary>Gets a read-only span over the ordered vertices for allocation-free iteration.</summary>
    public ReadOnlySpan<Vector2> PointSpan => _points;

    /// <summary>Gets the closed edge starting at <paramref name="edgeIndex"/>.</summary>
    /// <param name="edgeIndex">Edge index in [0, <see cref="Count"/>).</param>
    /// <returns>The edge start and end vertices (last edge closes to vertex 0).</returns>
    public (Vector2 Start, Vector2 End) GetEdge(int edgeIndex)
    {
        if (edgeIndex < 0 || edgeIndex >= _points.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(edgeIndex), edgeIndex, "Edge index is outside the polygon.");
        }

        return (_points[edgeIndex], _points[(edgeIndex + 1) % _points.Length]);
    }
}
