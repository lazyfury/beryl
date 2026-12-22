using Engine.Graphics;

namespace Engine.Assets;

/// <summary>
/// Asset wrapper owning a GPU <see cref="ITexture"/>. Disposing the asset (or releasing its last
/// <see cref="AssetHandle{T}"/>) disposes the texture; this must happen while the graphics context
/// is still current.
/// </summary>
public sealed class TextureAsset : IDisposable
{
    private ITexture? _texture;

    /// <summary>Creates a texture asset that takes ownership of <paramref name="texture"/>.</summary>
    /// <param name="texture">Texture to own; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="texture"/> is null.</exception>
    public TextureAsset(ITexture texture)
    {
        ArgumentNullException.ThrowIfNull(texture);

        _texture = texture;
        Width = texture.Width;
        Height = texture.Height;
    }

    /// <summary>Gets the texture width in pixels.</summary>
    public int Width { get; }

    /// <summary>Gets the texture height in pixels.</summary>
    public int Height { get; }

    /// <summary>Gets whether this asset has been disposed.</summary>
    public bool IsDisposed => _texture is null;

    /// <summary>Gets the owned GPU texture.</summary>
    /// <exception cref="ObjectDisposedException">Thrown when the asset has been disposed.</exception>
    public ITexture Texture => _texture ?? throw new ObjectDisposedException(nameof(TextureAsset));

    /// <summary>Disposes the owned texture. Idempotent.</summary>
    public void Dispose()
    {
        var texture = _texture;
        if (texture is null)
        {
            return;
        }

        _texture = null;
        texture.Dispose();
    }
}
