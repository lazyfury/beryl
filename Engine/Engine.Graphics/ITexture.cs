namespace Engine.Graphics;

/// <summary>
/// Backend-agnostic 2D texture. Owned and disposed by the caller while the graphics context
/// is current, before the graphics device is disposed.
/// </summary>
public interface ITexture : IDisposable
{
    /// <summary>Gets the texture width in pixels.</summary>
    int Width { get; }

    /// <summary>Gets the texture height in pixels.</summary>
    int Height { get; }

    /// <summary>Binds this texture to the given texture slot for subsequent draw calls.</summary>
    /// <param name="slot">Zero-based texture unit, typically 0.</param>
    void Bind(int slot);
}
