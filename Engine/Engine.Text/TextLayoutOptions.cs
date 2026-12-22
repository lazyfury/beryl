namespace Engine.Text;

/// <summary>Options controlling text measurement, wrapping and alignment.</summary>
public sealed class TextLayoutOptions
{
    /// <summary>Gets the em font size in logical units (UI pixels or world units). Defaults to 16.</summary>
    public float FontSize { get; init; } = 16f;

    /// <summary>
    /// Gets the rasterization scale in glyph-atlas pixels per logical unit (e.g., 1 for logical
    /// pixels, 2 for Retina, or pixels-per-world-unit for world labels). Defaults to 1.
    /// </summary>
    public float RasterScale { get; init; } = 1f;

    /// <summary>Gets the horizontal text alignment. Defaults to left.</summary>
    public TextHorizontalAlignment HorizontalAlignment { get; init; } = TextHorizontalAlignment.Left;

    /// <summary>Gets the vertical text alignment (meaningful when a container size is supplied). Defaults to top.</summary>
    public TextVerticalAlignment VerticalAlignment { get; init; } = TextVerticalAlignment.Top;

    /// <summary>Gets whether lines wrap to <see cref="WrapWidth"/> (or the container width if omitted).</summary>
    public bool WordWrap { get; init; }

    /// <summary>
    /// Gets the wrap/layout width in logical units. Positive values constrain wrapping and alignment;
    /// zero means unspecified.
    /// </summary>
    public float WrapWidth { get; init; }

    /// <summary>Gets the line spacing multiplier applied to natural line height. Defaults to 1.</summary>
    public float LineSpacing { get; init; } = 1f;
}
