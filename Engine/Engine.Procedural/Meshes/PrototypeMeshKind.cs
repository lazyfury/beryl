namespace Engine.Procedural.Meshes;

/// <summary>Kind of prototype/graybox mesh produced by <see cref="PrototypeMeshes"/>.</summary>
public enum PrototypeMeshKind
{
    /// <summary>Centered box of Width×Height×Depth.</summary>
    Cube,

    /// <summary>Horizontal XZ plane at Y=0 of Width×Depth.</summary>
    Plane,

    /// <summary>Wedge ramp rising toward +Z, base at Y=0.</summary>
    Ramp,

    /// <summary>Staircase rising toward +Z, base at Y=0, using Steps steps.</summary>
    Stairs,

    /// <summary>Vertical box pillar centered on X/Z, base at Y=0.</summary>
    Pillar,

    /// <summary>Wall box of Width×Height×Depth, base at Y=0.</summary>
    Wall,

    /// <summary>Door frame (two posts + lintel) of Width×Height×Depth with WallThickness.</summary>
    Doorway,

    /// <summary>UV sphere centered at origin with Radius, Segments and Rings.</summary>
    Sphere,

    /// <summary>Capped vertical cylinder with Radius, Height and Segments, base at Y=0.</summary>
    Cylinder,
}
