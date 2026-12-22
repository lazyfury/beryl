using System.Numerics;

namespace Engine.UI;

/// <summary>Axis-aligned rectangle in logical screen pixels (top-left origin, +Y down).</summary>
/// <param name="X">Left edge.</param>
/// <param name="Y">Top edge.</param>
/// <param name="Width">Width (non-negative when resolved).</param>
/// <param name="Height">Height (non-negative when resolved).</param>
public readonly record struct UIRect(float X, float Y, float Width, float Height)
{
    /// <summary>Gets the right edge (<see cref="X"/> + <see cref="Width"/>).</summary>
    public float Right => X + Width;

    /// <summary>Gets the bottom edge (<see cref="Y"/> + <see cref="Height"/>).</summary>
    public float Bottom => Y + Height;

    /// <summary>Gets the top-left corner.</summary>
    public Vector2 Position => new(X, Y);

    /// <summary>Gets the size.</summary>
    public Vector2 Size => new(Width, Height);

    /// <summary>Gets whether <paramref name="point"/> lies inside the half-open rectangle (left/top inclusive, right/bottom exclusive).</summary>
    public bool Contains(Vector2 point) =>
        point.X >= X && point.X < Right && point.Y >= Y && point.Y < Bottom;
}
