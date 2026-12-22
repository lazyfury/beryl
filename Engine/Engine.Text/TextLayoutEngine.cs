using System.Numerics;

namespace Engine.Text;

/// <summary>
/// Deterministic CPU text layout: UTF-16/codepoint decoding, newlines, word wrapping, kerning,
/// horizontal/vertical alignment and missing-glyph fallback. Coordinates are top-left origin,
/// +X right, +Y down in logical units; glyph rasterization size is derived from
/// <see cref="TextLayoutOptions.FontSize"/> × <see cref="TextLayoutOptions.RasterScale"/>.
/// </summary>
public static class TextLayoutEngine
{
    /// <summary>Lays out <paramref name="text"/> using <paramref name="font"/>.</summary>
    /// <param name="font">Font face providing metrics/rasterization information.</param>
    /// <param name="text">Text to lay out; empty text produces one empty line with line height.</param>
    /// <param name="options">Layout options; defaults are used when null.</param>
    /// <param name="containerSize">
    /// Optional layout box size in logical units. Supplying a width constrains wrapping when
    /// <see cref="TextLayoutOptions.WordWrap"/> is enabled and provides the alignment box; supplying a
    /// height enables vertical alignment.
    /// </param>
    /// <returns>The layout result.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="font"/> or <paramref name="text"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the font has been disposed.</exception>
    /// <exception cref="ArgumentException">Thrown when options or container size are invalid.</exception>
    public static TextLayoutResult Layout(
        FontFace font,
        string text,
        TextLayoutOptions? options = null,
        Vector2? containerSize = null)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(text);

        if (font.IsDisposed)
        {
            throw new ObjectDisposedException(nameof(FontFace));
        }

        var opts = options ?? new TextLayoutOptions();

        ValidateOptions(opts, containerSize);

        var rasterPixelSize = Math.Max(1, (int)MathF.Round(opts.FontSize * opts.RasterScale));
        var fontMetrics = font.GetMetrics(rasterPixelSize, opts.FontSize);
        var lineHeight = (fontMetrics.Ascent - fontMetrics.Descent + fontMetrics.LineGap) * opts.LineSpacing;

        if (!float.IsFinite(lineHeight) || lineHeight <= 0f)
        {
            throw new InvalidOperationException("The font produced an invalid line height.");
        }

        var wrapWidth = ResolveWrapWidth(opts, containerSize);
        var lines = BuildLines(font, text, opts, rasterPixelSize, fontMetrics.Ascent, wrapWidth);

        var maxLineWidth = 0f;
        foreach (var line in lines)
        {
            if (line.Width > maxLineWidth)
            {
                maxLineWidth = line.Width;
            }
        }

        var contentHeight = lines.Count * lineHeight;
        var layoutWidth = containerSize?.X ?? wrapWidth ?? maxLineWidth;
        var layoutHeight = containerSize?.Y ?? contentHeight;

        var verticalOffset = opts.VerticalAlignment switch
        {
            TextVerticalAlignment.Top => 0f,
            TextVerticalAlignment.Middle => (layoutHeight - contentHeight) * 0.5f,
            TextVerticalAlignment.Bottom => layoutHeight - contentHeight,
            _ => throw new ArgumentException("Unknown vertical alignment.", nameof(options)),
        };

        var placements = new List<TextGlyphPlacement>();

        for (var lineIndex = 0; lineIndex < lines.Count; lineIndex++)
        {
            var line = lines[lineIndex];
            var horizontalOffset = opts.HorizontalAlignment switch
            {
                TextHorizontalAlignment.Left => 0f,
                TextHorizontalAlignment.Center => (layoutWidth - line.Width) * 0.5f,
                TextHorizontalAlignment.Right => layoutWidth - line.Width,
                _ => throw new ArgumentException("Unknown horizontal alignment.", nameof(options)),
            };

            var lineTop = verticalOffset + (lineIndex * lineHeight);

            foreach (var glyph in line.Glyphs)
            {
                placements.Add(new TextGlyphPlacement(
                    glyph.Codepoint,
                    new Vector2(horizontalOffset + glyph.X, lineTop + glyph.Y),
                    new Vector2(glyph.Width, glyph.Height)));
            }
        }

        return new TextLayoutResult(
            new Vector2(layoutWidth, layoutHeight),
            lines.Count,
            rasterPixelSize,
            placements.ToArray());
    }

    private static void ValidateOptions(TextLayoutOptions options, Vector2? containerSize)
    {
        if (!float.IsFinite(options.FontSize) || options.FontSize <= 0f)
        {
            throw new ArgumentException("FontSize must be finite and greater than zero.", nameof(options));
        }

        if (!float.IsFinite(options.RasterScale) || options.RasterScale <= 0f)
        {
            throw new ArgumentException("RasterScale must be finite and greater than zero.", nameof(options));
        }

        if (!float.IsFinite(options.LineSpacing) || options.LineSpacing <= 0f)
        {
            throw new ArgumentException("LineSpacing must be finite and greater than zero.", nameof(options));
        }

        if (!float.IsFinite(options.WrapWidth) || options.WrapWidth < 0f)
        {
            throw new ArgumentException("WrapWidth must be finite and non-negative.", nameof(options));
        }

        if (containerSize is { } size)
        {
            if (!float.IsFinite(size.X) || !float.IsFinite(size.Y) || size.X < 0f || size.Y < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(containerSize), size, "Container size must be finite and non-negative.");
            }
        }
    }

    private static float? ResolveWrapWidth(TextLayoutOptions options, Vector2? containerSize)
    {
        if (options.WordWrap)
        {
            if (options.WrapWidth > 0f)
            {
                return options.WrapWidth;
            }

            if (containerSize is { X: > 0f } container)
            {
                return container.X;
            }

            throw new ArgumentException("WordWrap requires a positive WrapWidth or container width.", nameof(options));
        }

        return options.WrapWidth > 0f ? options.WrapWidth : null;
    }

    private static List<LineBuilder> BuildLines(
        FontFace font,
        string text,
        TextLayoutOptions options,
        int rasterPixelSize,
        float ascent,
        float? wrapWidth)
    {
        var lines = new List<LineBuilder>();
        var currentLine = new LineBuilder();
        var pendingSpaces = new List<int>();
        var previousCodepoint = 0;
        var fontSize = options.FontSize;

        GlyphMetrics Glyph(int codepoint) => font.GetGlyphMetrics(codepoint, rasterPixelSize, fontSize);

        float Kern(int first, int second) => font.GetKerning(first, second, rasterPixelSize, fontSize);

        float Advance(float width, ref int previous, int codepoint)
        {
            var glyph = Glyph(codepoint);
            var kerning = previous != 0 ? Kern(previous, codepoint) : 0f;
            var result = width + kerning + glyph.Advance;
            previous = glyph.ResolvedCodepoint;
            return result;
        }

        void AddCodepoint(int codepoint)
        {
            var glyph = Glyph(codepoint);
            var kerning = previousCodepoint != 0 ? Kern(previousCodepoint, codepoint) : 0f;
            var x = currentLine.Width + kerning;

            if (glyph.Width > 0f && glyph.Height > 0f)
            {
                currentLine.Glyphs.Add(new LineGlyph(
                    glyph.ResolvedCodepoint,
                    x + glyph.OffsetX,
                    ascent + glyph.OffsetY,
                    glyph.Width,
                    glyph.Height));
            }

            currentLine.Width = x + glyph.Advance;
            currentLine.HasContent = true;
            previousCodepoint = glyph.ResolvedCodepoint;
        }

        void FinalizeLine()
        {
            lines.Add(currentLine);
            currentLine = new LineBuilder();
            pendingSpaces.Clear();
            previousCodepoint = 0;
        }

        void AppendWord(List<int> word)
        {
            // Try preserving pending spaces and appending the whole word on the current line.
            var trialWidth = currentLine.Width;
            var trialPrev = previousCodepoint;

            foreach (var space in pendingSpaces)
            {
                trialWidth = Advance(trialWidth, ref trialPrev, space);
            }

            foreach (var codepoint in word)
            {
                trialWidth = Advance(trialWidth, ref trialPrev, codepoint);
            }

            if (wrapWidth is not { } limit || trialWidth <= limit)
            {
                foreach (var space in pendingSpaces)
                {
                    AddCodepoint(space);
                }

                pendingSpaces.Clear();

                foreach (var codepoint in word)
                {
                    AddCodepoint(codepoint);
                }

                return;
            }

            // The word (with pending spaces) does not fit. Drop pending spaces and wrap.
            pendingSpaces.Clear();

            if (currentLine.HasContent)
            {
                FinalizeLine();
            }

            foreach (var codepoint in word)
            {
                if (wrapWidth is { } wordLimit && currentLine.HasContent)
                {
                    var candidateWidth = currentLine.Width;
                    var candidatePrev = previousCodepoint;
                    candidateWidth = Advance(candidateWidth, ref candidatePrev, codepoint);
                    AddNoSideEffects(candidateWidth, wordLimit, FinalizeLine);
                }

                AddCodepoint(codepoint);
            }
        }

        static void AddNoSideEffects(float candidateWidth, float limit, Action finalizeLine)
        {
            if (candidateWidth > limit)
            {
                finalizeLine();
            }
        }

        var index = 0;

        while (index < text.Length)
        {
            var character = text[index];

            if (character == '\r')
            {
                if (index + 1 < text.Length && text[index + 1] == '\n')
                {
                    index++;
                }

                FinalizeLine();
                index++;
                continue;
            }

            if (character == '\n')
            {
                FinalizeLine();
                index++;
                continue;
            }

            int codepoint;

            if (char.IsHighSurrogate(character) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
            {
                codepoint = char.ConvertToUtf32(character, text[index + 1]);
                index += 2;
            }
            else
            {
                codepoint = character;
                index++;
            }

            if (codepoint == '\t')
            {
                pendingSpaces.Add(' ');
                pendingSpaces.Add(' ');
                pendingSpaces.Add(' ');
                pendingSpaces.Add(' ');
                continue;
            }

            if (codepoint == ' ')
            {
                pendingSpaces.Add(codepoint);
                continue;
            }

            var word = new List<int> { codepoint };

            while (index < text.Length)
            {
                var next = text[index];

                if (next is ' ' or '\n' or '\r' or '\t')
                {
                    break;
                }

                int nextCodepoint;

                if (char.IsHighSurrogate(next) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
                {
                    nextCodepoint = char.ConvertToUtf32(next, text[index + 1]);
                    index += 2;
                }
                else
                {
                    nextCodepoint = next;
                    index++;
                }

                word.Add(nextCodepoint);
            }

            AppendWord(word);
        }

        FinalizeLine();
        return lines;
    }

    private sealed class LineBuilder
    {
        public List<LineGlyph> Glyphs { get; } = new();

        public float Width { get; set; }

        public bool HasContent { get; set; }
    }

    private readonly record struct LineGlyph(
        int Codepoint,
        float X,
        float Y,
        float Width,
        float Height);
}
