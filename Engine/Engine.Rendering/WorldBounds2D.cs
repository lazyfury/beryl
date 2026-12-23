using System.Numerics;

namespace Engine.Rendering;

/// <summary>Axis-aligned rectangle in 2D world space, used for camera visibility and culling.</summary>
/// <param name="MinX">Minimum X coordinate.</param>
/// <param name="MinY">Minimum Y coordinate.</param>
/// <param name="MaxX">Maximum X coordinate.</param>
/// <param name="MaxY">Maximum Y coordinate.</param>
public readonly record struct WorldBounds2D(float MinX, float MinY, float MaxX, float MaxY)
{
    /// <summary>Gets the minimum corner.</summary>
    public Vector2 Min => new(MinX, MinY);

    /// <summary>Gets the maximum corner.</summary>
    public Vector2 Max => new(MaxX, MaxY);

    /// <summary>Gets the width and height.</summary>
    public Vector2 Size => new(MaxX - MinX, MaxY - MinY);

    /// <summary>Gets whether <paramref name="point"/> lies inside or on the boundary.</summary>
    /// <param name="point">World-space point.</param>
    public bool Contains(Vector2 point) =>
        point.X >= MinX && point.X <= MaxX && point.Y >= MinY && point.Y <= MaxY;

    /// <summary>
    /// Gets whether this rectangle overlaps <paramref name="other"/>, including touching edges.
    /// </summary>
    /// <param name="other">Rectangle to test against.</param>
    public bool Intersects(in WorldBounds2D other) =>
        MinX <= other.MaxX &&
        MaxX >= other.MinX &&
        MinY <= other.MaxY &&
        MaxY >= other.MinY;
}
