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
    /// <summary>Gets or sets the mesh to draw; null skips drawing.</summary>
    public Mesh? Mesh { get; set; }

    /// <summary>Gets or sets the optional texture; null uses the shared white fallback texture.</summary>
    public ITexture? Texture { get; set; }

    /// <summary>Gets or sets the RGB tint multiplied with vertex color and texture. Defaults to white.</summary>
    public Color Color { get; set; } = Color.White;

    /// <summary>Gets or sets whether the mesh is drawn. Defaults to true.</summary>
    public bool Visible { get; set; } = true;
}
