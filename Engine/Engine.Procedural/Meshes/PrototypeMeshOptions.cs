using Engine.Mathematics;

namespace Engine.Procedural.Meshes;

/// <summary>Parameters for prototype mesh generation. Defaults produce unit-sized neutral gray meshes.</summary>
public sealed class PrototypeMeshOptions
{
    /// <summary>Gets the X extent (positive finite; used by Cube/Plane/Ramp/Stairs/Pillar/Wall/Doorway). Defaults to 1.</summary>
    public float Width { get; init; } = 1f;

    /// <summary>Gets the Y extent (positive finite; used by Cube/Ramp/Stairs/Pillar/Wall/Doorway/Cylinder). Defaults to 1.</summary>
    public float Height { get; init; } = 1f;

    /// <summary>Gets the Z extent (positive finite; used by Cube/Plane/Ramp/Stairs/Pillar/Wall/Doorway). Defaults to 1.</summary>
    public float Depth { get; init; } = 1f;

    /// <summary>Gets the sphere/cylinder radius (positive finite). Defaults to 0.5.</summary>
    public float Radius { get; init; } = 0.5f;

    /// <summary>Gets the stair step count (1-32). Defaults to 4.</summary>
    public int Steps { get; init; } = 4;

    /// <summary>Gets the doorway frame thickness (positive finite, smaller than half width and height). Defaults to 0.2.</summary>
    public float WallThickness { get; init; } = 0.2f;

    /// <summary>Gets the sphere/cylinder radial segment count (3-64). Defaults to 16.</summary>
    public int Segments { get; init; } = 16;

    /// <summary>Gets the sphere vertical ring count (2-64). Defaults to 8.</summary>
    public int Rings { get; init; } = 8;

    /// <summary>Gets the vertex color applied to generated vertices. Defaults to white.</summary>
    public Color Color { get; init; } = Color.White;
}
