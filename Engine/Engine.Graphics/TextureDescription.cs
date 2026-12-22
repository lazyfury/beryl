namespace Engine.Graphics;

/// <summary>Pixel format of an uncompressed texture.</summary>
public enum TextureFormat
{
    /// <summary>Four 8-bit channels in RGBA order (4 bytes per pixel).</summary>
    Rgba8,
}

/// <summary>Texture sampling filter.</summary>
public enum TextureFilter
{
    /// <summary>Nearest-neighbor sampling (no blending).</summary>
    Nearest,

    /// <summary>Bilinear sampling.</summary>
    Linear,
}

/// <summary>Texture coordinate wrapping mode.</summary>
public enum TextureWrap
{
    /// <summary>Coordinates outside [0, 1] clamp to the edge.</summary>
    ClampToEdge,

    /// <summary>Coordinates outside [0, 1] repeat.</summary>
    Repeat,
}

/// <summary>CPU-side description of a 2D texture.</summary>
public sealed class TextureDescription
{
    /// <summary>Texture width in pixels; must be positive.</summary>
    public required int Width { get; init; }

    /// <summary>Texture height in pixels; must be positive.</summary>
    public required int Height { get; init; }

    /// <summary>
    /// Raw pixel data in row-major order starting at the top-left pixel.
    /// Length must equal <c>Width * Height * bytesPerPixel</c> for <see cref="Format"/>.
    /// </summary>
    public required ReadOnlyMemory<byte> Pixels { get; init; }

    /// <summary>Pixel format. Defaults to <see cref="TextureFormat.Rgba8"/>.</summary>
    public TextureFormat Format { get; init; } = TextureFormat.Rgba8;

    /// <summary>Sampling filter. Defaults to <see cref="TextureFilter.Linear"/>.</summary>
    public TextureFilter Filter { get; init; } = TextureFilter.Linear;

    /// <summary>Wrapping mode for both axes. Defaults to <see cref="TextureWrap.ClampToEdge"/>.</summary>
    public TextureWrap Wrap { get; init; } = TextureWrap.ClampToEdge;
}
