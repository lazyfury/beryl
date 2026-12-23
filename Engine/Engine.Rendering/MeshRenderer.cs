using System.Numerics;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Scene;

namespace Engine.Rendering;

/// <summary>
/// Component describing a 3D mesh drawn by <see cref="Renderer3D"/>. The entity's
/// <see cref="Transform"/> positions, rotates and scales the mesh.
/// </summary>
public sealed class MeshRenderer : Component
{
    private float _alphaCutoff;
    private Vector2 _textureTiling = Vector2.One;
    private Vector2 _textureOffset;

    /// <summary>Gets or sets the mesh to draw; null skips drawing.</summary>
    public Mesh? Mesh { get; set; }

    /// <summary>Gets or sets the optional texture; null uses the shared white fallback texture.</summary>
    public ITexture? Texture { get; set; }

    /// <summary>Gets or sets the RGB tint multiplied with vertex color and texture. Defaults to white.</summary>
    public Color Color { get; set; } = Color.White;

    /// <summary>
    /// Gets or sets the alpha cutoff threshold in [0, 1]. When greater than zero, fragments whose
    /// texture alpha is below the threshold are discarded (cutout rendering for transparent PNGs).
    /// Zero disables cutout. Defaults to 0.
    /// </summary>
    public float AlphaCutoff
    {
        get => _alphaCutoff;
        set
        {
            if (!float.IsFinite(value) || value is < 0f or > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "AlphaCutoff must be finite and in [0, 1].");
            }

            _alphaCutoff = value;
        }
    }

    /// <summary>
    /// Gets or sets the texture-coordinate scale applied in the shader. Values must be finite and
    /// positive; use a texture with <see cref="TextureWrap.Repeat"/> for tiling beyond one copy.
    /// Defaults to (1, 1).
    /// </summary>
    public Vector2 TextureTiling
    {
        get => _textureTiling;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || value.X <= 0f || value.Y <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "TextureTiling components must be finite and greater than zero.");
            }

            _textureTiling = value;
        }
    }

    /// <summary>Gets or sets the texture-coordinate offset applied in the shader. Defaults to (0, 0).</summary>
    public Vector2 TextureOffset
    {
        get => _textureOffset;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "TextureOffset components must be finite.");
            }

            _textureOffset = value;
        }
    }

    /// <summary>Gets or sets face culling mode. Defaults to <see cref="Rendering.CullMode.Back"/>.</summary>
    public CullMode CullMode { get; set; } = CullMode.Back;

    /// <summary>Gets or sets whether the mesh is drawn. Defaults to true.</summary>
    public bool Visible { get; set; } = true;
}
