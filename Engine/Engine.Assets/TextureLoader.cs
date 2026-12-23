using Engine.Graphics;

namespace Engine.Assets;

/// <summary>
/// Loads encoded image files into GPU-backed <see cref="TextureAsset"/> instances using
/// <see cref="ImageLoader"/> and an initialized <see cref="IGraphicsDevice"/>. Synchronous and
/// single-threaded: must be called while the graphics context is current.
/// </summary>
public sealed class TextureLoader : IAssetLoader<TextureAsset>
{
    private readonly IGraphicsDevice _device;
    private readonly TextureFilter _filter;
    private readonly TextureWrap _wrap;
    private readonly AssetLoadLimits _limits;

    /// <summary>Creates a texture loader bound to an initialized graphics device.</summary>
    /// <param name="device">Initialized graphics device (context current on the calling thread).</param>
    /// <param name="filter">Sampling filter applied to created textures. Defaults to Linear.</param>
    /// <param name="wrap">Texture coordinate wrapping applied to created textures. Defaults to ClampToEdge.</param>
    /// <param name="limits">Optional image decoding limits; defaults to <see cref="AssetLoadLimits.Default"/>.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="device"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the graphics device is not initialized.</exception>
    public TextureLoader(
        IGraphicsDevice device,
        TextureFilter filter = TextureFilter.Linear,
        TextureWrap wrap = TextureWrap.ClampToEdge,
        AssetLoadLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(device);

        if (!device.IsInitialized)
        {
            throw new InvalidOperationException(
                "The graphics device must be initialized before creating a texture loader.");
        }

        _device = device;
        _filter = filter;
        _wrap = wrap;
        _limits = limits ?? AssetLoadLimits.Default;
    }

    /// <summary>Decodes an image file and uploads it as an RGBA8 texture.</summary>
    /// <param name="fullPath">Resolved absolute path to the image file.</param>
    /// <returns>A texture asset owning the created GPU texture.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="fullPath"/> is null or empty.</exception>
    /// <exception cref="AssetLoadException">Thrown when the image cannot be read or decoded.</exception>
    /// <exception cref="GraphicsException">Thrown when the graphics device rejects texture creation.</exception>
    public TextureAsset Load(string fullPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(fullPath);

        var image = ImageLoader.Load(fullPath, _limits);
        ITexture? texture = null;

        try
        {
            texture = _device.CreateTexture(new TextureDescription
            {
                Width = image.Width,
                Height = image.Height,
                Pixels = image.RgbaPixels,
                Filter = _filter,
                Wrap = _wrap,
            });

            return new TextureAsset(texture);
        }
        catch
        {
            texture?.Dispose();
            throw;
        }
    }
}
