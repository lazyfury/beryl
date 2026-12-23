using StbTrueTypeSharp;

namespace Engine.Text;

/// <summary>
/// Immutable CPU TrueType font data loaded from a TTF/OTF file. Provides font metrics, kerning and
/// glyph rasterization to the text layout/atlas pipeline; StbTrueTypeSharp types stay internal.
/// Owned by the caller (typically via an <see cref="Engine.Assets.AssetHandle{T}"/>).
/// </summary>
public sealed unsafe class FontFace : IDisposable
{
    private StbTrueType.stbtt_fontinfo? _info;

    private FontFace(StbTrueType.stbtt_fontinfo info)
    {
        _info = info;
    }

    /// <summary>Gets whether this font face has been disposed.</summary>
    public bool IsDisposed => _info is null;

    internal static FontFace Create(byte[] data)
    {
        if (data.Length < 12)
        {
            throw new Engine.Assets.AssetLoadException("Font data is too small to be a valid TrueType font.");
        }

        StbTrueType.stbtt_fontinfo? info;

        try
        {
            info = StbTrueType.CreateFont(data, 0);
        }
        catch (Exception exception)
        {
            throw new Engine.Assets.AssetLoadException($"Failed to parse TrueType font data: {exception.Message}", exception);
        }

#pragma warning disable CA1508 // StbTrueTypeSharp's CreateFont return is not nullable-annotated but can be null.
        if (info is null)
        {
            throw new Engine.Assets.AssetLoadException("Failed to parse TrueType font data: unsupported or invalid font file.");
        }
#pragma warning restore CA1508

        // Validate basic metrics so malformed fonts fail at load rather than during layout.
        try
        {
            float scale = StbTrueType.stbtt_ScaleForPixelHeight(info, 16f);
            int ascent;
            int descent;
            int lineGap;
            StbTrueType.stbtt_GetFontVMetrics(info, &ascent, &descent, &lineGap);

            if (!float.IsFinite(scale) || scale <= 0f || ascent <= descent)
            {
                info.Dispose();
                throw new Engine.Assets.AssetLoadException("Font data is not a valid TrueType font (invalid metrics).");
            }
        }
        catch (Engine.Assets.AssetLoadException)
        {
            throw;
        }
        catch (Exception exception)
        {
            info.Dispose();
            throw new Engine.Assets.AssetLoadException($"Failed to read TrueType font metrics: {exception.Message}", exception);
        }

        return new FontFace(info);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        var info = _info;
        if (info is null)
        {
            return;
        }

        _info = null;
        info.Dispose();
    }

    internal FontMetrics GetMetrics(int rasterPixelSize, float logicalFontSize)
    {
        var info = GetInfo();
        var scale = StbTrueType.stbtt_ScaleForPixelHeight(info, rasterPixelSize);
        var pixelToLogical = logicalFontSize / rasterPixelSize;

        int ascent;
        int descent;
        int lineGap;
        StbTrueType.stbtt_GetFontVMetrics(info, &ascent, &descent, &lineGap);

        return new FontMetrics(
            ascent * scale * pixelToLogical,
            descent * scale * pixelToLogical,
            lineGap * scale * pixelToLogical,
            pixelToLogical,
            scale);
    }

    internal GlyphMetrics GetGlyphMetrics(int codepoint, int rasterPixelSize, float logicalFontSize)
    {
        var info = GetInfo();
        var scale = StbTrueType.stbtt_ScaleForPixelHeight(info, rasterPixelSize);
        var pixelToLogical = logicalFontSize / rasterPixelSize;
        var resolved = ResolveCodepointInternal(info, codepoint);

        int advanceWidth;
        int leftSideBearing;
        StbTrueType.stbtt_GetCodepointHMetrics(info, resolved, &advanceWidth, &leftSideBearing);

        int x0;
        int y0;
        int x1;
        int y1;
        StbTrueType.stbtt_GetCodepointBitmapBox(info, resolved, scale, scale, &x0, &y0, &x1, &y1);

        return new GlyphMetrics(
            resolved,
            advanceWidth * scale * pixelToLogical,
            leftSideBearing * scale * pixelToLogical,
            x0 * pixelToLogical,
            y0 * pixelToLogical,
            (x1 - x0) * pixelToLogical,
            (y1 - y0) * pixelToLogical);
    }

    internal float GetKerning(int firstCodepoint, int secondCodepoint, int rasterPixelSize, float logicalFontSize)
    {
        if (firstCodepoint == 0 || secondCodepoint == 0)
        {
            return 0f;
        }

        var info = GetInfo();
        var scale = StbTrueType.stbtt_ScaleForPixelHeight(info, rasterPixelSize);
        var pixelToLogical = logicalFontSize / rasterPixelSize;
        var first = ResolveCodepointInternal(info, firstCodepoint);
        var second = ResolveCodepointInternal(info, secondCodepoint);
        var kern = StbTrueType.stbtt_GetCodepointKernAdvance(info, first, second);
        return kern * scale * pixelToLogical;
    }

    internal int ResolveCodepoint(int codepoint)
    {
        return ResolveCodepointInternal(GetInfo(), codepoint);
    }

    internal RasterizedGlyph RasterizeGlyph(int codepoint, int rasterPixelSize)
    {
        var info = GetInfo();
        var scale = StbTrueType.stbtt_ScaleForPixelHeight(info, rasterPixelSize);
        var resolved = ResolveCodepointInternal(info, codepoint);

        int width;
        int height;
        int offsetX;
        int offsetY;
        byte* bitmap = StbTrueType.stbtt_GetCodepointBitmap(
            info,
            scale,
            scale,
            resolved,
            &width,
            &height,
            &offsetX,
            &offsetY);

        if (bitmap == null || width <= 0 || height <= 0)
        {
            if (bitmap != null)
            {
                StbTrueType.stbtt_FreeBitmap(bitmap, null);
            }

            return new RasterizedGlyph(resolved, 0, 0, []);
        }

        var pixels = new byte[width * height];
        try
        {
            new ReadOnlySpan<byte>(bitmap, pixels.Length).CopyTo(pixels);
        }
        finally
        {
            StbTrueType.stbtt_FreeBitmap(bitmap, null);
        }

        return new RasterizedGlyph(resolved, width, height, pixels);
    }

    private StbTrueType.stbtt_fontinfo GetInfo()
    {
        return _info ?? throw new ObjectDisposedException(nameof(FontFace));
    }

    private static int ResolveCodepointInternal(StbTrueType.stbtt_fontinfo info, int codepoint)
    {
        if (StbTrueType.stbtt_FindGlyphIndex(info, codepoint) != 0)
        {
            return codepoint;
        }

        if (StbTrueType.stbtt_FindGlyphIndex(info, '?') != 0)
        {
            return '?';
        }

        if (StbTrueType.stbtt_FindGlyphIndex(info, 0xFFFD) != 0)
        {
            return 0xFFFD;
        }

        return codepoint;
    }
}

internal readonly record struct FontMetrics(
    float Ascent,
    float Descent,
    float LineGap,
    float PixelToLogical,
    float ScaleToRasterPixels);

internal readonly record struct GlyphMetrics(
    int ResolvedCodepoint,
    float Advance,
    float LeftSideBearing,
    float OffsetX,
    float OffsetY,
    float Width,
    float Height);

internal readonly record struct RasterizedGlyph(int Codepoint, int Width, int Height, byte[] Alpha);
