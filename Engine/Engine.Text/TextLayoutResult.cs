using System.Numerics;

namespace Engine.Text;

/// <summary>One glyph quad positioned in text-layout space (top-left origin, +Y down, logical units).</summary>
/// <param name="Codepoint">Resolved Unicode codepoint (missing glyphs mapped to fallback).</param>
/// <param name="Position">Top-left corner of the glyph quad relative to the layout box origin.</param>
/// <param name="Size">Quad size in logical units.</param>
public readonly record struct TextGlyphPlacement(int Codepoint, Vector2 Position, Vector2 Size);

/// <summary>Immutable result of laying out a string with a <see cref="FontFace"/>.</summary>
public sealed class TextLayoutResult
{
    internal TextLayoutResult(
        Vector2 size,
        int lineCount,
        int rasterPixelSize,
        TextGlyphPlacement[] glyphs)
    {
        Size = size;
        LineCount = lineCount;
        RasterPixelSize = rasterPixelSize;
        Glyphs = Array.AsReadOnly(glyphs);
    }

    /// <summary>Gets the resolved layout box size in logical units.</summary>
    public Vector2 Size { get; }

    /// <summary>Gets the number of lines (at least 1 for non-null input).</summary>
    public int LineCount { get; }

    /// <summary>Gets the glyph rasterization height in pixels used for atlas lookups.</summary>
    public int RasterPixelSize { get; }

    /// <summary>Gets the positioned glyph quads in layout order.</summary>
    public IReadOnlyList<TextGlyphPlacement> Glyphs { get; }
}
