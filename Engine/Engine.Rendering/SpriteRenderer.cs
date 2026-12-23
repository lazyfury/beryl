using System.Numerics;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Scene;

namespace Engine.Rendering;

/// <summary>
/// Component describing a sprite drawn by <see cref="Renderer2D"/>.
/// The entity's <see cref="Transform"/> positions, rotates and scales the sprite quad.
/// </summary>
public sealed class SpriteRenderer : Component
{
    /// <summary>
    /// Gets or sets the optional texture. When <see langword="null"/>, the sprite is drawn as a
    /// solid-color quad.
    /// </summary>
    public ITexture? Texture { get; set; }

    /// <summary>Gets or sets the tint color; multiplied with the texture. Defaults to white.</summary>
    public Color Color { get; set; } = Color.White;

    /// <summary>
    /// Gets or sets the quad size in local world units before the transform's scale is applied.
    /// Defaults to 1x1, centered on the transform origin.
    /// </summary>
    public Vector2 Size { get; set; } = Vector2.One;

    /// <summary>
    /// Gets or sets the optional pixel-space texture region drawn by this sprite.
    /// When <see langword="null"/>, the full texture is used; ignored when <see cref="Texture"/> is
    /// <see langword="null"/>.
    /// </summary>
    public TextureRegion? SourceRegion { get; set; }

    /// <summary>
    /// Gets or sets the explicit draw order used by <see cref="Renderer2D.DrawSprites"/>. Lower
    /// values draw first. Sprites with equal order keep their scene/creation order (stable).
    /// Defaults to 0.
    /// </summary>
    public int SortingOrder { get; set; }

    /// <summary>Gets or sets whether texture coordinates are mirrored horizontally. Defaults to false.</summary>
    public bool FlipX { get; set; }

    /// <summary>Gets or sets whether texture coordinates are mirrored vertically. Defaults to false.</summary>
    public bool FlipY { get; set; }
}
