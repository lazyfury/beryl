namespace Engine.Rendering;

/// <summary>Triangle face culling mode for a 3D mesh draw.</summary>
public enum CullMode
{
    /// <summary>Do not cull any triangles (double-sided).</summary>
    None,

    /// <summary>Cull back-facing triangles (default for closed meshes).</summary>
    Back,

    /// <summary>Cull front-facing triangles.</summary>
    Front,
}
