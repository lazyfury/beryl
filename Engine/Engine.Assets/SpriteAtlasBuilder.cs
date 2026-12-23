using System.Numerics;
using Engine.Graphics;

namespace Engine.Assets;

/// <summary>
/// Deterministic shelf packer that combines multiple CPU <see cref="ImageData"/> images (or
/// sub-regions) into one GPU <see cref="SpriteAtlas"/>. Packing uses at most the specified
/// maximum dimensions, trims the final texture to the used area and extrudes edge pixels into the
/// padding border to avoid linear-filter bleeding between neighboring entries.
/// </summary>
public sealed class SpriteAtlasBuilder
{
    private const int MaxDimension = 4096;

    private readonly List<AtlasEntry> _entries = [];
    private readonly HashSet<string> _keys = new(StringComparer.Ordinal);

    /// <summary>Creates a builder with the maximum atlas dimensions, padding and sampling settings.</summary>
    /// <param name="maxWidth">Maximum atlas width in pixels (1–4096). Defaults to 2048.</param>
    /// <param name="maxHeight">Maximum atlas height in pixels (1–4096). Defaults to 2048.</param>
    /// <param name="padding">Edge extrusion padding in pixels around each entry (non-negative). Defaults to 1.</param>
    /// <param name="filter">Sampling filter applied to the created atlas texture. Defaults to Linear.</param>
    /// <param name="wrap">Wrapping mode applied to the created atlas texture. Defaults to ClampToEdge.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when dimensions or padding are invalid.</exception>
    public SpriteAtlasBuilder(
        int maxWidth = 2048,
        int maxHeight = 2048,
        int padding = 1,
        TextureFilter filter = TextureFilter.Linear,
        TextureWrap wrap = TextureWrap.ClampToEdge)
    {
        if (maxWidth is <= 0 or > MaxDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(maxWidth), maxWidth, $"Max width must be between 1 and {MaxDimension}.");
        }

        if (maxHeight is <= 0 or > MaxDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(maxHeight), maxHeight, $"Max height must be between 1 and {MaxDimension}.");
        }

        if (padding < 0 || padding > MaxDimension)
        {
            throw new ArgumentOutOfRangeException(
                nameof(padding),
                padding,
                $"Padding must be between 0 and {MaxDimension}.");
        }

        MaxWidth = maxWidth;
        MaxHeight = maxHeight;
        Padding = padding;
        Filter = filter;
        Wrap = wrap;
    }

    /// <summary>Gets the maximum atlas width in pixels.</summary>
    public int MaxWidth { get; }

    /// <summary>Gets the maximum atlas height in pixels.</summary>
    public int MaxHeight { get; }

    /// <summary>Gets the extrusion padding in pixels around each entry.</summary>
    public int Padding { get; }

    /// <summary>Gets the texture filter applied to the atlas.</summary>
    public TextureFilter Filter { get; }

    /// <summary>Gets the texture wrap mode applied to the atlas.</summary>
    public TextureWrap Wrap { get; }

    /// <summary>Gets the number of entries added so far.</summary>
    public int Count => _entries.Count;

    /// <summary>Adds a full image under <paramref name="key"/>.</summary>
    /// <param name="key">Unique non-empty entry key (ordinal comparison).</param>
    /// <param name="image">Source image; the builder references it until <see cref="Build"/> completes.</param>
    /// <exception cref="ArgumentException">Thrown when the key is invalid or already exists.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="image"/> is null.</exception>
    public void Add(string key, ImageData image)
    {
        ArgumentNullException.ThrowIfNull(image);
        Add(key, image, 0, 0, image.Width, image.Height);
    }

    /// <summary>Adds a pixel-space sub-region of <paramref name="image"/> under <paramref name="key"/>.</summary>
    /// <param name="key">Unique non-empty entry key (ordinal comparison).</param>
    /// <param name="image">Source image; the builder references it until <see cref="Build"/> completes.</param>
    /// <param name="x">Source region left edge in pixels.</param>
    /// <param name="y">Source region top edge in pixels.</param>
    /// <param name="width">Source region width in pixels.</param>
    /// <param name="height">Source region height in pixels.</param>
    /// <exception cref="ArgumentException">Thrown when the key is invalid or already exists.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="image"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the region is invalid or exceeds the image bounds.</exception>
    public void Add(string key, ImageData image, int x, int y, int width, int height)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(image);

        if (x < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(x), x, "Region X must not be negative.");
        }

        if (y < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(y), y, "Region Y must not be negative.");
        }

        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "Region width must be greater than zero.");
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "Region height must be greater than zero.");
        }

        if ((long)x + width > image.Width || (long)y + height > image.Height)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width),
                $"Source region ({x},{y} {width}x{height}) exceeds image bounds {image.Width}x{image.Height}.");
        }

        if (!_keys.Add(key))
        {
            throw new ArgumentException($"Sprite atlas entry key '{key}' has already been added.", nameof(key));
        }

        _entries.Add(new AtlasEntry(key, image, x, y, width, height));
    }

    /// <summary>
    /// Packs all added entries and uploads the atlas texture through <paramref name="device"/>.
    /// The returned atlas owns the created texture; the builder keeps its entries and can be built
    /// again deterministically.
    /// </summary>
    /// <param name="device">Initialized graphics device (context current on the calling thread).</param>
    /// <returns>The built sprite atlas; caller owns and disposes it.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="device"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the device is not initialized, no entries were added, or the entries do not fit.</exception>
    public SpriteAtlas Build(IGraphicsDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);

        if (!device.IsInitialized)
        {
            throw new InvalidOperationException("The graphics device must be initialized before building a sprite atlas.");
        }

        if (_entries.Count == 0)
        {
            throw new InvalidOperationException("Add at least one image before building a sprite atlas.");
        }

        var placements = Pack();
        var atlasPixelData = Compose(placements, out var atlasWidth, out var atlasHeight);
        var regions = new Dictionary<string, TextureRegion>(placements.Count, StringComparer.Ordinal);

        foreach (var placement in placements)
        {
            regions[placement.Entry.Key] = new TextureRegion(
                placement.ActualX,
                placement.ActualY,
                placement.Entry.Width,
                placement.Entry.Height);
        }

        ITexture? texture = null;
        try
        {
            texture = device.CreateTexture(new TextureDescription
            {
                Width = atlasWidth,
                Height = atlasHeight,
                Pixels = atlasPixelData,
                Filter = Filter,
                Wrap = Wrap,
            });

            var textureAsset = new TextureAsset(texture);
            texture = null;
            return new SpriteAtlas(textureAsset, regions);
        }
        finally
        {
            texture?.Dispose();
        }
    }

    private List<Placement> Pack()
    {
        var placements = new List<Placement>(_entries.Count);
        var shelfX = 0;
        var shelfY = 0;
        var shelfHeight = 0;
        var usedWidth = 0;
        var usedHeight = 0;

        foreach (var entry in _entries)
        {
            var outerWidth = (long)entry.Width + ((long)Padding * 2);
            var outerHeight = (long)entry.Height + ((long)Padding * 2);

            if (outerWidth > MaxWidth || outerHeight > MaxHeight)
            {
                throw new InvalidOperationException(
                    $"Sprite atlas entry '{entry.Key}' ({entry.Width}x{entry.Height} + padding {Padding}) " +
                    $"does not fit within the {MaxWidth}x{MaxHeight} atlas.");
            }

            if (shelfX > 0 && shelfX + outerWidth > MaxWidth)
            {
                shelfY += shelfHeight;
                shelfX = 0;
                shelfHeight = 0;
            }

            if (shelfY + outerHeight > MaxHeight)
            {
                throw new InvalidOperationException(
                    $"Sprite atlas capacity exceeded while packing entry '{entry.Key}' into {MaxWidth}x{MaxHeight}.");
            }

            var width = (int)outerWidth;
            var height = (int)outerHeight;
            placements.Add(new Placement(entry, shelfX + Padding, shelfY + Padding, shelfX, shelfY, width, height));
            shelfX += width;
            shelfHeight = Math.Max(shelfHeight, height);
            usedWidth = Math.Max(usedWidth, shelfX);
            usedHeight = Math.Max(usedHeight, shelfY + shelfHeight);
        }

        return placements;
    }

    private static byte[] Compose(List<Placement> placements, out int atlasWidth, out int atlasHeight)
    {
        atlasWidth = 0;
        atlasHeight = 0;

        foreach (var placement in placements)
        {
            atlasWidth = Math.Max(atlasWidth, placement.OuterX + placement.OuterWidth);
            atlasHeight = Math.Max(atlasHeight, placement.OuterY + placement.OuterHeight);
        }

        var pixels = new byte[checked(atlasWidth * atlasHeight * 4)];

        foreach (var placement in placements)
        {
            var entry = placement.Entry;
            var source = entry.Image.RgbaPixels.Span;
            var sourceStride = entry.Image.Width * 4;

            for (var oy = 0; oy < placement.OuterHeight; oy++)
            {
                var relativeY = Math.Clamp(placement.OuterY + oy - placement.ActualY, 0, entry.Height - 1);
                var sourceRow = (entry.Y + relativeY) * sourceStride;
                var destinationRow = ((placement.OuterY + oy) * atlasWidth) * 4;

                for (var ox = 0; ox < placement.OuterWidth; ox++)
                {
                    var relativeX = Math.Clamp(placement.OuterX + ox - placement.ActualX, 0, entry.Width - 1);
                    var sourceIndex = sourceRow + ((entry.X + relativeX) * 4);
                    var destinationIndex = destinationRow + ((placement.OuterX + ox) * 4);

                    pixels[destinationIndex] = source[sourceIndex];
                    pixels[destinationIndex + 1] = source[sourceIndex + 1];
                    pixels[destinationIndex + 2] = source[sourceIndex + 2];
                    pixels[destinationIndex + 3] = source[sourceIndex + 3];
                }
            }
        }

        return pixels;
    }

    private readonly record struct AtlasEntry(
        string Key,
        ImageData Image,
        int X,
        int Y,
        int Width,
        int Height);

    private readonly record struct Placement(
        AtlasEntry Entry,
        int ActualX,
        int ActualY,
        int OuterX,
        int OuterY,
        int OuterWidth,
        int OuterHeight);
}
