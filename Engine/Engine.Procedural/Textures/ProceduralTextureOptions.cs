using Engine.Graphics;
using Engine.Mathematics;

namespace Engine.Procedural.Textures;

/// <summary>Parameters for procedural texture generation. Defaults produce a neutral 64×64 graybox texture.</summary>
public sealed class ProceduralTextureOptions
{
    /// <summary>Gets the texture width in pixels (positive, at most 4096). Defaults to 64.</summary>
    public int Width { get; init; } = 64;

    /// <summary>Gets the texture height in pixels (positive, at most 4096). Defaults to 64.</summary>
    public int Height { get; init; } = 64;

    /// <summary>Gets the primary/base color. Defaults to light gray.</summary>
    public Color PrimaryColor { get; init; } = Color.FromBytes(200, 206, 216);

    /// <summary>Gets the secondary/line/pattern color. Defaults to dark slate.</summary>
    public Color SecondaryColor { get; init; } = Color.FromBytes(62, 72, 92);

    /// <summary>Gets the accent color used for axis/marker highlights. Defaults to red-orange.</summary>
    public Color AccentColor { get; init; } = Color.FromBytes(230, 100, 80);

    /// <summary>Gets the pattern cell size in pixels (positive, used by checker/grid/noise). Defaults to 16.</summary>
    public int CellSize { get; init; } = 16;

    /// <summary>Gets the grid/marker line width in pixels (positive). Defaults to 1.</summary>
    public int LineWidth { get; init; } = 1;

    /// <summary>Gets the deterministic noise seed (any integer). Defaults to 1.</summary>
    public int Seed { get; init; } = 1;

    /// <summary>
    /// Gets the linear gradient angle in degrees: 0 = left-to-right, 90 = top-to-bottom, 180/270 reversed.
    /// Defaults to 0.
    /// </summary>
    public float GradientAngleDegrees { get; init; }

    /// <summary>Gets whether <see cref="ProceduralTextureKind.UvGrid"/> draws center axis lines. Defaults to true.</summary>
    public bool DrawAxisLines { get; init; } = true;

    /// <summary>Gets the GPU texture sampling filter. Defaults to linear.</summary>
    public TextureFilter Filter { get; init; } = TextureFilter.Linear;

    /// <summary>Gets the GPU texture wrapping mode. Defaults to clamp-to-edge.</summary>
    public TextureWrap Wrap { get; init; } = TextureWrap.ClampToEdge;
}
