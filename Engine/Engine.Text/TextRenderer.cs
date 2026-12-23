using System.Numerics;
using Engine.Core;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Rendering;
using SceneType = Engine.Scene.Scene;

namespace Engine.Text;

/// <summary>
/// Owns dynamic glyph atlases (GPU textures) and draws laid-out text through <see cref="Renderer2D"/>.
/// Supports world-space text (transformed by an entity/transform matrix in the world pass) and
/// screen-space text (drawn inside a <see cref="Renderer2D.BeginScreen"/> pass). Must be created,
/// used and disposed on the graphics-context thread while the device is initialized.
/// </summary>
public sealed class TextRenderer : IDisposable
{
    private const int AtlasPageSize = 1024;
    private const int GlyphPadding = 1;
    private const int MaxAtlasPagesPerFontAndScale = 16;

    private readonly IGraphicsDevice _device;
    private readonly ILogger _logger;
    private readonly Dictionary<AtlasKey, FontAtlas> _atlases = [];
    private bool _disposed;

    /// <summary>Creates a text renderer bound to an initialized graphics device.</summary>
    /// <param name="device">Initialized graphics device (context current).</param>
    /// <param name="logger">Logger for diagnostics.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the device is not initialized.</exception>
    public TextRenderer(IGraphicsDevice device, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(logger);

        if (!device.IsInitialized)
        {
            throw new InvalidOperationException("The graphics device must be initialized before creating a TextRenderer.");
        }

        _device = device;
        _logger = logger;
    }

    /// <summary>Gets diagnostics (layout rebuilds vs cache hits) for the last <see cref="DrawWorldLabels"/> call.</summary>
    public TextRendererStats LastWorldLayoutStats { get; private set; }

    /// <summary>
    /// Releases all glyph atlases cached for <paramref name="font"/> and returns whether any were
    /// removed. Does not dispose <paramref name="font"/>. Call outside an active renderer pass so
    /// atlas textures are not disposed while queued draws may still reference them.
    /// </summary>
    /// <param name="font">Font face whose cached atlases should be released.</param>
    /// <returns><see langword="true"/> when at least one atlas was released.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the text renderer has been disposed.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="font"/> is null.</exception>
    public bool ReleaseFont(FontFace font)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(font);
        return RemoveAtlases(key => ReferenceEquals(key.Face, font)) > 0;
    }

    /// <summary>
    /// Releases glyph atlases whose <see cref="FontFace"/> has already been disposed and returns
    /// the number of atlases released. Call outside an active renderer pass so atlas textures are
    /// not disposed while queued draws may still reference them.
    /// </summary>
    /// <returns>Number of font atlas caches released.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the text renderer has been disposed.</exception>
    public int PurgeDisposedFonts()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return RemoveAtlases(static key => key.Face.IsDisposed);
    }

    /// <summary>Draws all visible <see cref="TextLabel"/> components of <paramref name="scene"/> into the current world pass.</summary>
    /// <param name="renderer">Renderer currently inside a <see cref="Renderer2D.Begin(Camera2D)"/> pass.</param>
    /// <param name="scene">Scene whose labels are drawn.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the text renderer has been disposed.</exception>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public void DrawWorldLabels(Renderer2D renderer, SceneType scene)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(scene);

        RemoveAtlases(static key => key.Face.IsDisposed);

        var buildCount = 0;
        var hitCount = 0;
        var entities = scene.Entities;

        for (var entityIndex = 0; entityIndex < entities.Count; entityIndex++)
        {
            var entity = entities[entityIndex];

            if (entity.IsDestroyed ||
                !entity.TryGetComponent<TextLabel>(out var label) ||
                label is null ||
                label.Font is null ||
                string.IsNullOrEmpty(label.Text))
            {
                continue;
            }

            var layout = label.TextCache.GetLayout(
                label.Font,
                label.Text,
                label.FontSize,
                label.PixelsPerUnit,
                label.HorizontalAlignment,
                label.VerticalAlignment,
                label.WordWrap,
                label.WrapWidth,
                label.LineSpacing,
                out var cacheHit);

            if (cacheHit)
            {
                hitCount++;
            }
            else
            {
                buildCount++;
            }

            DrawWorldLayout(renderer, label.Font, layout, entity.Transform.WorldMatrix, label.Color);
        }

        LastWorldLayoutStats = new TextRendererStats(buildCount, hitCount);
    }

    /// <summary>
    /// Draws a laid-out text block in world space. Layout coordinates are top-left/+Y down in local
    /// units; they are converted to local +Y up before composing with <paramref name="worldTransform"/>.
    /// </summary>
    /// <param name="renderer">Renderer currently in a world pass.</param>
    /// <param name="font">Font face used for the layout.</param>
    /// <param name="layout">Layout result.</param>
    /// <param name="worldTransform">World transform of the text origin (row-vector convention).</param>
    /// <param name="color">Tint color multiplied with glyph coverage.</param>
    public void DrawWorldLayout(
        Renderer2D renderer,
        FontFace font,
        TextLayoutResult layout,
        in Matrix4x4 worldTransform,
        Color color)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(layout);

        var glyphs = layout.Glyphs;

        for (var glyphIndex = 0; glyphIndex < glyphs.Count; glyphIndex++)
        {
            var glyph = glyphs[glyphIndex];
            var atlasGlyph = GetGlyph(font, layout.RasterPixelSize, glyph.Codepoint);

            if (atlasGlyph is null)
            {
                continue;
            }

            var localCenter = new Vector2(
                glyph.Position.X + (glyph.Size.X * 0.5f),
                -(glyph.Position.Y + (glyph.Size.Y * 0.5f)));

            var transform = Matrix4x4.CreateTranslation(localCenter.X, localCenter.Y, 0f) * worldTransform;
            renderer.DrawSprite(transform, glyph.Size, atlasGlyph.Value.Texture, color, atlasGlyph.Value.Region);
        }
    }

    /// <summary>
    /// Draws a laid-out text block in screen space inside a <see cref="Renderer2D.BeginScreen"/> pass.
    /// <paramref name="screenOrigin"/> uses top-left logical pixels; layout +Y down is converted to the
    /// pixel-space renderer's +Y up coordinates using <paramref name="screenHeight"/>.
    /// </summary>
    /// <param name="renderer">Renderer currently in a screen pass.</param>
    /// <param name="font">Font face used for the layout.</param>
    /// <param name="layout">Layout result (logical pixel units).</param>
    /// <param name="screenOrigin">Top-left origin of the text block in logical screen pixels.</param>
    /// <param name="color">Tint color multiplied with glyph coverage.</param>
    /// <param name="screenHeight">Logical screen height in pixels.</param>
    public void DrawScreenLayout(
        Renderer2D renderer,
        FontFace font,
        TextLayoutResult layout,
        Vector2 screenOrigin,
        Color color,
        float screenHeight)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(layout);

        if (!float.IsFinite(screenHeight) || screenHeight <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(screenHeight), screenHeight, "Screen height must be finite and positive.");
        }

        var glyphs = layout.Glyphs;

        for (var glyphIndex = 0; glyphIndex < glyphs.Count; glyphIndex++)
        {
            var glyph = glyphs[glyphIndex];
            var atlasGlyph = GetGlyph(font, layout.RasterPixelSize, glyph.Codepoint);

            if (atlasGlyph is null)
            {
                continue;
            }

            var center = new Vector2(
                screenOrigin.X + glyph.Position.X + (glyph.Size.X * 0.5f),
                screenHeight - (screenOrigin.Y + glyph.Position.Y + (glyph.Size.Y * 0.5f)));

            renderer.DrawSprite(
                Matrix4x4.CreateTranslation(center.X, center.Y, 0f),
                glyph.Size,
                atlasGlyph.Value.Texture,
                color,
                atlasGlyph.Value.Region);
        }
    }

    /// <summary>Disposes all glyph-atlas textures owned by this renderer. Idempotent.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        foreach (var atlas in _atlases.Values)
        {
            atlas.Dispose();
        }

        _atlases.Clear();
        _logger.LogDebug("TextRenderer disposed.");
    }

    private GlyphAtlasEntry? GetGlyph(FontFace face, int rasterPixelSize, int codepoint)
    {
        ObjectDisposedException.ThrowIf(face.IsDisposed, nameof(FontFace));

        var key = new AtlasKey(face, rasterPixelSize);

        if (!_atlases.TryGetValue(key, out var atlas))
        {
            RemoveAtlases(static existingKey => existingKey.Face.IsDisposed);
            atlas = new FontAtlas(key, _device);
            _atlases[key] = atlas;
        }

        return atlas.GetOrAddGlyph(codepoint);
    }

    private int RemoveAtlases(Func<AtlasKey, bool> predicate)
    {
        if (_atlases.Count == 0)
        {
            return 0;
        }

        List<AtlasKey>? keysToRemove = null;

        foreach (var pair in _atlases)
        {
            if (predicate(pair.Key))
            {
                keysToRemove ??= [];
                keysToRemove.Add(pair.Key);
            }
        }

        if (keysToRemove is null)
        {
            return 0;
        }

        foreach (var key in keysToRemove)
        {
            if (_atlases.Remove(key, out var atlas))
            {
                atlas.Dispose();
            }
        }

        return keysToRemove.Count;
    }

    private readonly record struct AtlasKey(FontFace Face, int RasterPixelSize);

    private readonly record struct GlyphAtlasEntry(ITexture Texture, TextureRegion Region);

    private sealed class FontAtlas(TextRenderer.AtlasKey key, IGraphicsDevice device) : IDisposable
    {
        private readonly AtlasKey _key = key;
        private readonly IGraphicsDevice _device = device;
        private readonly List<AtlasPage> _pages = [];
        private readonly Dictionary<int, GlyphAtlasEntry?> _glyphs = [];

        public GlyphAtlasEntry? GetOrAddGlyph(int codepoint)
        {
            if (_glyphs.TryGetValue(codepoint, out var cached))
            {
                return cached;
            }

            var raster = _key.Face.RasterizeGlyph(codepoint, _key.RasterPixelSize);

            if (raster.Width <= 0 || raster.Height <= 0)
            {
                _glyphs[codepoint] = null;
                return null;
            }

            if (raster.Width > AtlasPageSize || raster.Height > AtlasPageSize)
            {
                throw new InvalidOperationException(
                    $"Glyph {codepoint} rasterizes to {raster.Width}x{raster.Height}, exceeding atlas page size {AtlasPageSize}.");
            }

            AtlasPage? page = null;

            foreach (var candidate in _pages)
            {
                if (candidate.TryAllocate(raster.Width, raster.Height, out var pageX, out var pageY))
                {
                    page = candidate;
                    page.LastX = pageX;
                    page.LastY = pageY;
                    break;
                }
            }

            if (page is null)
            {
                if (_pages.Count >= MaxAtlasPagesPerFontAndScale)
                {
                    throw new InvalidOperationException(
                        $"Glyph atlas page limit ({MaxAtlasPagesPerFontAndScale}) exceeded for this font and raster size.");
                }

                page = new AtlasPage(_device, AtlasPageSize);
                _pages.Add(page);

                if (!page.TryAllocate(raster.Width, raster.Height, out var pageX, out var pageY))
                {
                    throw new InvalidOperationException("Failed to allocate glyph region in a new atlas page.");
                }

                page.LastX = pageX;
                page.LastY = pageY;
            }

            var pixelData = new byte[raster.Width * raster.Height * 4];

            for (var index = 0; index < raster.Alpha.Length; index++)
            {
                var target = index * 4;
                pixelData[target] = 255;
                pixelData[target + 1] = 255;
                pixelData[target + 2] = 255;
                pixelData[target + 3] = raster.Alpha[index];
            }

            var x = page.LastX;
            var y = page.LastY;
            page.Texture.UpdateRegion(x, y, raster.Width, raster.Height, pixelData);

            var entry = new GlyphAtlasEntry(page.Texture, new TextureRegion(x, y, raster.Width, raster.Height));
            _glyphs[codepoint] = entry;
            return entry;
        }

        public void Dispose()
        {
            foreach (var page in _pages)
            {
                page.Texture.Dispose();
            }

            _pages.Clear();
            _glyphs.Clear();
        }
    }

    private sealed class AtlasPage
    {
        private readonly int _width;
        private readonly int _height;
        private int _shelfX;
        private int _shelfY;
        private int _shelfHeight;

        public AtlasPage(IGraphicsDevice device, int size)
        {
            _width = size;
            _height = size;
            Texture = device.CreateTexture(new TextureDescription
            {
                Width = size,
                Height = size,
                Pixels = new byte[size * size * 4],
                Filter = TextureFilter.Linear,
                Wrap = TextureWrap.ClampToEdge,
            });
        }

        public ITexture Texture { get; }

        public int LastX { get; set; }

        public int LastY { get; set; }

        public bool TryAllocate(int width, int height, out int x, out int y)
        {
            if (_shelfX + width > _width)
            {
                _shelfY += _shelfHeight + GlyphPadding;
                _shelfX = 0;
                _shelfHeight = 0;
            }

            if (_shelfY + height > _height)
            {
                x = 0;
                y = 0;
                return false;
            }

            x = _shelfX;
            y = _shelfY;
            _shelfX += width + GlyphPadding;
            _shelfHeight = Math.Max(_shelfHeight, height);
            return true;
        }
    }
}
