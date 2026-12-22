using System.Numerics;

namespace Engine.Mathematics;

/// <summary>
/// An RGBA color with single-precision floating-point components.
/// Components are conventionally in the range [0, 1] and are not clamped automatically.
/// </summary>
/// <param name="R">Red component.</param>
/// <param name="G">Green component.</param>
/// <param name="B">Blue component.</param>
/// <param name="A">Alpha component; defaults to 1 (opaque).</param>
public readonly record struct Color(float R, float G, float B, float A = 1f)
{
    /// <summary>Opaque black (0, 0, 0, 1).</summary>
    public static Color Black => new(0f, 0f, 0f, 1f);

    /// <summary>Opaque white (1, 1, 1, 1).</summary>
    public static Color White => new(1f, 1f, 1f, 1f);

    /// <summary>Transparent black (0, 0, 0, 0).</summary>
    public static Color Transparent => new(0f, 0f, 0f, 0f);

    /// <summary>Creates a color from 8-bit components (0–255).</summary>
    /// <param name="r">Red component.</param>
    /// <param name="g">Green component.</param>
    /// <param name="b">Blue component.</param>
    /// <param name="a">Alpha component.</param>
    public static Color FromBytes(byte r, byte g, byte b, byte a = 255) =>
        new(r / 255f, g / 255f, b / 255f, a / 255f);

    /// <summary>Converts this color to a <see cref="Vector4"/> with components (R, G, B, A).</summary>
    public Vector4 ToVector4() => new(R, G, B, A);

    /// <summary>Creates a color from a <see cref="Vector4"/> whose (X, Y, Z, W) map to (R, G, B, A).</summary>
    /// <param name="value">The vector to convert.</param>
    public static Color FromVector4(Vector4 value) => new(value.X, value.Y, value.Z, value.W);
}
