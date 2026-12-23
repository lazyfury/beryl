using System.Collections.ObjectModel;
using Engine.Graphics;

namespace Engine.Assets;

/// <summary>
/// Packed sprite atlas owning one GPU texture plus named <see cref="TextureRegion"/> entries.
/// All regions reference the same <see cref="Texture"/>, so sprites using different atlas entries
/// can be batched together by <c>Renderer2D</c>. Disposing the atlas disposes the owned texture asset
/// and must happen on the graphics-context thread before the device is disposed.
/// </summary>
public sealed class SpriteAtlas : IDisposable
{
    private TextureAsset? _textureAsset;
    private readonly ReadOnlyDictionary<string, TextureRegion> _regions;

    internal SpriteAtlas(TextureAsset textureAsset, Dictionary<string, TextureRegion> regions)
    {
        ArgumentNullException.ThrowIfNull(textureAsset);
        ArgumentNullException.ThrowIfNull(regions);

        _textureAsset = textureAsset;
        _regions = new ReadOnlyDictionary<string, TextureRegion>(regions);
        Width = textureAsset.Width;
        Height = textureAsset.Height;
    }

    /// <summary>Gets the atlas texture width in pixels.</summary>
    public int Width { get; }

    /// <summary>Gets the atlas texture height in pixels.</summary>
    public int Height { get; }

    /// <summary>Gets the number of packed entries.</summary>
    public int Count => _regions.Count;

    /// <summary>Gets the read-only map of entry keys to pixel-space regions.</summary>
    public IReadOnlyDictionary<string, TextureRegion> Regions => _regions;

    /// <summary>Gets whether the atlas texture has been disposed.</summary>
    public bool IsDisposed => _textureAsset is null;

    /// <summary>Gets the owned texture asset.</summary>
    /// <exception cref="ObjectDisposedException">Thrown when the atlas has been disposed.</exception>
    public TextureAsset TextureAsset =>
        _textureAsset ?? throw new ObjectDisposedException(nameof(SpriteAtlas));

    /// <summary>Gets the owned GPU texture (for assigning to sprite renderers).</summary>
    /// <exception cref="ObjectDisposedException">Thrown when the atlas has been disposed.</exception>
    public ITexture Texture => TextureAsset.Texture;

    /// <summary>Gets the region for <paramref name="key"/>.</summary>
    /// <param name="key">Entry key used when adding the image.</param>
    /// <returns>The packed pixel-space region.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="key"/> is null or empty.</exception>
    /// <exception cref="KeyNotFoundException">Thrown when the key is not present.</exception>
    public TextureRegion GetRegion(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        return _regions.TryGetValue(key, out var region)
            ? region
            : throw new KeyNotFoundException($"Sprite atlas does not contain an entry named '{key}'.");
    }

    /// <summary>Attempts to get the region for <paramref name="key"/>.</summary>
    /// <param name="key">Entry key used when adding the image.</param>
    /// <param name="region">The packed pixel-space region when found.</param>
    /// <returns>True when the key exists; otherwise false.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="key"/> is null or empty.</exception>
    public bool TryGetRegion(string key, out TextureRegion region)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        return _regions.TryGetValue(key, out region);
    }

    /// <summary>Disposes the owned texture asset. Idempotent; regions remain queryable.</summary>
    public void Dispose()
    {
        var textureAsset = _textureAsset;
        if (textureAsset is null)
        {
            return;
        }

        _textureAsset = null;
        textureAsset.Dispose();
    }
}
