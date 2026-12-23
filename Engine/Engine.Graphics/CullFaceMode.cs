namespace Engine.Graphics;

/// <summary>Which triangle winding is discarded when face culling is enabled.</summary>
public enum CullFaceMode
{
    /// <summary>Cull back-facing triangles (default for closed 3D meshes).</summary>
    Back,

    /// <summary>Cull front-facing triangles.</summary>
    Front,
}
