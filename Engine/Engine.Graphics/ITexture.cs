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

    /// <summary>
    /// Replaces a rectangular sub-region of the texture with RGBA8 pixel data (row-major, top-left
    /// origin). Used by dynamic atlases (for example glyph atlases). Must be called while the graphics
    /// context is current.
    /// </summary>
    /// <param name="x">Left edge of the region in pixels (non-negative).</param>
    /// <param name="y">Top edge of the region in pixels (non-negative).</param>
    /// <param name="width">Region width in pixels (positive).</param>
    /// <param name="height">Region height in pixels (positive).</param>
    /// <param name="pixels">RGBA8 pixel data; length must be <c>width * height * 4</c>.</param>
    void UpdateRegion(int x, int y, int width, int height, ReadOnlyMemory<byte> pixels);
}
