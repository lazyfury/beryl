using System.Numerics;
using System.Runtime.InteropServices;
using Engine.Graphics;
using Engine.Mathematics;

namespace Engine.Rendering;

/// <summary>Interleaved 3D mesh vertex: position, normal, color and texture coordinate (48 bytes).</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct MeshVertex
{
    /// <summary>Size of one vertex in bytes.</summary>
    public const int SizeInBytes = 48;

    /// <summary>Vertex attribute layout matching the default 3D lit shader (locations 0-3).</summary>
    public static readonly VertexLayoutDescription Layout = new(
        SizeInBytes,
        [
            new VertexAttributeDescription(0, 3, 0),
            new VertexAttributeDescription(1, 3, 12),
            new VertexAttributeDescription(2, 4, 24),
            new VertexAttributeDescription(3, 2, 40),
        ]);

    /// <summary>Creates a mesh vertex.</summary>
    public MeshVertex(Vector3 position, Vector3 normal, Color color, Vector2 texCoord)
    {
        Position = position;
        Normal = normal;
        Color = color;
        TexCoord = texCoord;
    }

    /// <summary>Gets the position.</summary>
    public Vector3 Position { get; }

    /// <summary>Gets the normal.</summary>
    public Vector3 Normal { get; }

    /// <summary>Gets the vertex color.</summary>
    public Color Color { get; }

    /// <summary>Gets the texture coordinate.</summary>
    public Vector2 TexCoord { get; }
}

/// <summary>
/// Immutable indexed triangle mesh owning GPU buffers and a vertex array created through
/// <see cref="IGraphicsDevice"/>. Uses 16-bit unsigned indices (at most 65535 vertices). Must be
/// created, drawn and disposed on the graphics-context thread; dispose before the device.
/// </summary>
public sealed class Mesh : IDisposable
{
    private readonly IBuffer _vertexBuffer;
    private readonly IBuffer _indexBuffer;
    private readonly IVertexArray _vertexArray;
    private bool _disposed;

    private Mesh(IBuffer vertexBuffer, IBuffer indexBuffer, IVertexArray vertexArray, int vertexCount, int indexCount)
    {
        _vertexBuffer = vertexBuffer;
        _indexBuffer = indexBuffer;
        _vertexArray = vertexArray;
        VertexCount = vertexCount;
        IndexCount = indexCount;
    }

    /// <summary>Gets the number of vertices.</summary>
    public int VertexCount { get; }

    /// <summary>Gets the number of indices (three per triangle).</summary>
    public int IndexCount { get; }

    /// <summary>Creates a mesh from vertices and 16-bit triangle indices.</summary>
    /// <param name="device">Initialized graphics device.</param>
    /// <param name="vertices">Non-empty vertex data (at most 65535 vertices).</param>
    /// <param name="indices">Non-empty triangle index list (length multiple of 3; each index valid).</param>
    /// <returns>The created mesh.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="device"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the device is not initialized.</exception>
    /// <exception cref="ArgumentException">Thrown when vertex/index data is empty or invalid.</exception>
    public static Mesh Create(IGraphicsDevice device, ReadOnlySpan<MeshVertex> vertices, ReadOnlySpan<ushort> indices)
    {
        ArgumentNullException.ThrowIfNull(device);

        if (!device.IsInitialized)
        {
            throw new InvalidOperationException("The graphics device must be initialized before creating a mesh.");
        }

        if (vertices.IsEmpty)
        {
            throw new ArgumentException("A mesh must contain at least one vertex.", nameof(vertices));
        }

        if (vertices.Length > ushort.MaxValue)
        {
            throw new ArgumentException("Mesh vertex count exceeds the 16-bit index limit (65535).", nameof(vertices));
        }

        if (indices.IsEmpty || indices.Length % 3 != 0)
        {
            throw new ArgumentException("Mesh indices must be non-empty and a multiple of 3.", nameof(indices));
        }

        for (var index = 0; index < indices.Length; index++)
        {
            if (indices[index] >= vertices.Length)
            {
                throw new ArgumentException(
                    $"Mesh index {indices[index]} at position {index} is out of range for {vertices.Length} vertices.",
                    nameof(indices));
            }
        }

        IBuffer? vertexBuffer = null;
        IBuffer? indexBuffer = null;
        IVertexArray? vertexArray = null;

        try
        {
            vertexBuffer = device.CreateBuffer(
                new BufferDescription(vertices.Length * MeshVertex.SizeInBytes, BufferUsage.Static));
            vertexBuffer.UpdateData(MemoryMarshal.AsBytes(vertices));

            indexBuffer = device.CreateBuffer(
                new BufferDescription(indices.Length * sizeof(ushort), BufferUsage.Static));
            indexBuffer.UpdateData(MemoryMarshal.AsBytes(indices));

            vertexArray = device.CreateVertexArray(
                new VertexArrayDescription(vertexBuffer, MeshVertex.Layout, indexBuffer));

            return new Mesh(vertexBuffer, indexBuffer, vertexArray, vertices.Length, indices.Length);
        }
        catch
        {
            vertexArray?.Dispose();
            indexBuffer?.Dispose();
            vertexBuffer?.Dispose();
            throw;
        }
    }

    /// <summary>Creates a centered unit cube primitive (24 vertices, 36 indices) with outward normals.</summary>
    /// <param name="device">Initialized graphics device.</param>
    /// <param name="size">Cube edge length (finite, greater than zero). Defaults to 1.</param>
    public static Mesh CreateCube(IGraphicsDevice device, float size = 1f)
    {
        if (!float.IsFinite(size) || size <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "Cube size must be finite and greater than zero.");
        }

        var h = size * 0.5f;
        var vertices = new List<MeshVertex>(24);
        var indices = new List<ushort>(36);

        void AddFace(Vector3 normal, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
        {
            var baseIndex = (ushort)vertices.Count;
            var white = Color.White;
            vertices.Add(new MeshVertex(p0, normal, white, new Vector2(0f, 1f)));
            vertices.Add(new MeshVertex(p1, normal, white, new Vector2(1f, 1f)));
            vertices.Add(new MeshVertex(p2, normal, white, new Vector2(1f, 0f)));
            vertices.Add(new MeshVertex(p3, normal, white, new Vector2(0f, 0f)));
            indices.Add(baseIndex);
            indices.Add((ushort)(baseIndex + 1));
            indices.Add((ushort)(baseIndex + 2));
            indices.Add(baseIndex);
            indices.Add((ushort)(baseIndex + 2));
            indices.Add((ushort)(baseIndex + 3));
        }

        // +Z
        AddFace(Vector3.UnitZ, new Vector3(-h, -h, h), new Vector3(h, -h, h), new Vector3(h, h, h), new Vector3(-h, h, h));
        // -Z
        AddFace(-Vector3.UnitZ, new Vector3(h, -h, -h), new Vector3(-h, -h, -h), new Vector3(-h, h, -h), new Vector3(h, h, -h));
        // +X
        AddFace(Vector3.UnitX, new Vector3(h, -h, h), new Vector3(h, -h, -h), new Vector3(h, h, -h), new Vector3(h, h, h));
        // -X
        AddFace(-Vector3.UnitX, new Vector3(-h, -h, -h), new Vector3(-h, -h, h), new Vector3(-h, h, h), new Vector3(-h, h, -h));
        // +Y
        AddFace(Vector3.UnitY, new Vector3(-h, h, h), new Vector3(h, h, h), new Vector3(h, h, -h), new Vector3(-h, h, -h));
        // -Y
        AddFace(-Vector3.UnitY, new Vector3(-h, -h, -h), new Vector3(h, -h, -h), new Vector3(h, -h, h), new Vector3(-h, -h, h));

        return Create(device, vertices.ToArray(), indices.ToArray());
    }

    /// <summary>Creates a horizontal (XZ) plane primitive at Y=0 with +Y normals (4 vertices, 6 indices).</summary>
    /// <param name="device">Initialized graphics device.</param>
    /// <param name="width">Extent along X (finite, greater than zero).</param>
    /// <param name="depth">Extent along Z (finite, greater than zero).</param>
    public static Mesh CreatePlane(IGraphicsDevice device, float width, float depth)
    {
        if (!float.IsFinite(width) || width <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "Plane width must be finite and greater than zero.");
        }

        if (!float.IsFinite(depth) || depth <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(depth), depth, "Plane depth must be finite and greater than zero.");
        }

        var hw = width * 0.5f;
        var hd = depth * 0.5f;
        var normal = Vector3.UnitY;
        var white = Color.White;
        var vertices = new[]
        {
            new MeshVertex(new Vector3(-hw, 0f, -hd), normal, white, new Vector2(0f, 1f)),
            new MeshVertex(new Vector3(-hw, 0f, hd), normal, white, new Vector2(0f, 0f)),
            new MeshVertex(new Vector3(hw, 0f, hd), normal, white, new Vector2(1f, 0f)),
            new MeshVertex(new Vector3(hw, 0f, -hd), normal, white, new Vector2(1f, 1f)),
        };
        var indices = new ushort[] { 0, 1, 2, 0, 2, 3 };

        return Create(device, vertices, indices);
    }

    /// <summary>
    /// Creates a procedural die mesh: a rounded/chamfered cube (rounded-box surface with smooth bevel
    /// normals along cylindrical edges and spherical corners) with mathematically generated pip discs
    /// on all six flat faces (opposite faces sum to 7; pips are polygonal discs slightly lifted from
    /// the face plane, colored separately from the body). No texture is required.
    /// </summary>
    /// <param name="device">Initialized graphics device.</param>
    /// <param name="size">Cube edge length (finite, greater than zero). Defaults to 1.</param>
    /// <param name="faceColor">Optional body color; defaults to ivory.</param>
    /// <param name="pipColor">Optional pip color; defaults to dark charcoal.</param>
    /// <param name="pipSegments">Number of polygon edges per pip disc (3-64). Defaults to 10.</param>
    /// <param name="edgeBevel">Edge/corner roundness as a fraction of <paramref name="size"/> (0 = sharp cube, 0.14 default, max 0.25).</param>
    /// <param name="bevelSegments">Subdivisions across each rounded edge band (1-16). Defaults to 4.</param>
    public static Mesh CreateDice(
        IGraphicsDevice device,
        float size = 1f,
        Color? faceColor = null,
        Color? pipColor = null,
        int pipSegments = 10,
        float edgeBevel = 0.14f,
        int bevelSegments = 4)
    {
        if (!float.IsFinite(size) || size <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "Die size must be finite and greater than zero.");
        }

        if (pipSegments is < 3 or > 64)
        {
            throw new ArgumentOutOfRangeException(nameof(pipSegments), pipSegments, "Pip segment count must be between 3 and 64.");
        }

        if (!float.IsFinite(edgeBevel) || edgeBevel < 0f || edgeBevel > 0.25f)
        {
            throw new ArgumentOutOfRangeException(nameof(edgeBevel), edgeBevel, "Edge bevel fraction must be between 0 and 0.25.");
        }

        if (bevelSegments is < 1 or > 16)
        {
            throw new ArgumentOutOfRangeException(nameof(bevelSegments), bevelSegments, "Bevel segment count must be between 1 and 16.");
        }

        var bodyColor = faceColor ?? Color.FromBytes(245, 242, 232);
        var inkColor = pipColor ?? Color.FromBytes(30, 36, 52);
        var half = size * 0.5f;
        var bevelRadius = edgeBevel * size;
        var innerHalf = half - bevelRadius;
        var flatFraction = 0.5f - edgeBevel;
        var pipRadius = size * flatFraction * 0.17f;
        var pipLift = MathF.Max(size * 0.0025f, 0.001f);

        // Non-uniform face grid: dense samples across the rounded bands, one cell covering the flat
        // interior (sharp cube with bevel=0 uses a single 2x2 grid).
        float[] axisSamples;

        if (bevelRadius <= 1e-6f)
        {
            axisSamples = [-half, half];
        }
        else
        {
            var sampleList = new List<float>(2 * bevelSegments + 2);

            for (var i = 0; i <= bevelSegments; i++)
            {
                sampleList.Add(-half + (bevelRadius * i / bevelSegments));
            }

            sampleList.Add(innerHalf);

            for (var i = 1; i <= bevelSegments; i++)
            {
                sampleList.Add(innerHalf + (bevelRadius * i / bevelSegments));
            }

            axisSamples = sampleList.ToArray();
        }

        var gridSize = axisSamples.Length;
        var cellsPerAxis = gridSize - 1;
        var faceVertexCount = 6 * gridSize * gridSize;
        var faceIndexCount = 6 * cellsPerAxis * cellsPerAxis * 6;
        var vertices = new List<MeshVertex>(faceVertexCount + (21 * (pipSegments + 1)));
        var indices = new List<ushort>(faceIndexCount + (21 * pipSegments * 3));

        var faces = new (Vector3 Normal, Vector3 U, Vector3 V, int Pips)[]
        {
            (Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY, 1),
            (-Vector3.UnitZ, -Vector3.UnitX, Vector3.UnitY, 6),
            (Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY, 2),
            (-Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY, 5),
            (Vector3.UnitY, Vector3.UnitX, -Vector3.UnitZ, 3),
            (-Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ, 4),
        };

        foreach (var face in faces)
        {
            var faceCenter = face.Normal * half;
            var baseIndex = (ushort)vertices.Count;

            // Rounded-box mapping: face grid points are pushed onto the surface of the inner box
            // expanded by the bevel radius (flat interior, cylindrical edges, spherical corners).
            for (var row = 0; row < gridSize; row++)
            {
                var v = axisSamples[row];

                for (var column = 0; column < gridSize; column++)
                {
                    var u = axisSamples[column];
                    var point = faceCenter + (face.U * u) + (face.V * v);
                    var core = new Vector3(
                        Math.Clamp(point.X, -innerHalf, innerHalf),
                        Math.Clamp(point.Y, -innerHalf, innerHalf),
                        Math.Clamp(point.Z, -innerHalf, innerHalf));
                    var delta = point - core;
                    Vector3 position;
                    Vector3 normal;

                    if (delta.LengthSquared() > 1e-12f)
                    {
                        normal = Vector3.Normalize(delta);
                        position = core + (normal * bevelRadius);
                    }
                    else
                    {
                        normal = face.Normal;
                        position = point;
                    }

                    var uv = new Vector2((u + half) / size, 1f - ((v + half) / size));
                    vertices.Add(new MeshVertex(position, normal, bodyColor, uv));
                }
            }

            for (var row = 0; row < cellsPerAxis; row++)
            {
                for (var column = 0; column < cellsPerAxis; column++)
                {
                    var topLeft = (ushort)(baseIndex + (row * gridSize) + column);
                    var topRight = (ushort)(topLeft + 1);
                    var bottomLeft = (ushort)(topLeft + gridSize);
                    var bottomRight = (ushort)(bottomLeft + 1);
                    indices.Add(topLeft);
                    indices.Add(topRight);
                    indices.Add(bottomRight);
                    indices.Add(topLeft);
                    indices.Add(bottomRight);
                    indices.Add(bottomLeft);
                }
            }

            var pips = GetPipLayouts(face.Pips, flatFraction);

            foreach (var pip in pips)
            {
                var center = faceCenter + (face.U * (pip.X * size)) + (face.V * (pip.Y * size)) + (face.Normal * pipLift);
                var centerIndex = (ushort)vertices.Count;
                vertices.Add(new MeshVertex(center, face.Normal, inkColor, new Vector2(0.5f, 0.5f)));

                var ringStart = (ushort)vertices.Count;

                for (var segment = 0; segment < pipSegments; segment++)
                {
                    var angle = (MathF.PI * 2f * segment) / pipSegments;
                    var offset = (face.U * (MathF.Cos(angle) * pipRadius)) + (face.V * (MathF.Sin(angle) * pipRadius));
                    vertices.Add(new MeshVertex(center + offset, face.Normal, inkColor, new Vector2(0.5f, 0.5f)));
                }

                for (var segment = 0; segment < pipSegments; segment++)
                {
                    var next = (segment + 1) % pipSegments;
                    indices.Add(centerIndex);
                    indices.Add((ushort)(ringStart + segment));
                    indices.Add((ushort)(ringStart + next));
                }
            }
        }

        return Create(device, vertices.ToArray(), indices.ToArray());
    }

    private static Vector2[] GetPipLayouts(int pipCount, float flatFraction)
    {
        var corner = flatFraction * 0.72f;
        var colU = flatFraction * 0.66f;
        var colV = flatFraction * 0.78f;

        return pipCount switch
        {
            1 => [new Vector2(0f, 0f)],
            2 => [new Vector2(-corner, -corner), new Vector2(corner, corner)],
            3 => [new Vector2(-corner, -corner), new Vector2(0f, 0f), new Vector2(corner, corner)],
            4 =>
            [
                new Vector2(-corner, -corner), new Vector2(corner, -corner),
                new Vector2(-corner, corner), new Vector2(corner, corner),
            ],
            5 =>
            [
                new Vector2(-corner, -corner), new Vector2(corner, -corner), new Vector2(0f, 0f),
                new Vector2(-corner, corner), new Vector2(corner, corner),
            ],
            6 =>
            [
                new Vector2(-colU, -colV), new Vector2(colU, -colV),
                new Vector2(-colU, 0f), new Vector2(colU, 0f),
                new Vector2(-colU, colV), new Vector2(colU, colV),
            ],
            _ => throw new ArgumentOutOfRangeException(nameof(pipCount), pipCount, "Die faces support 1-6 pips."),
        };
    }

    internal void Bind()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _vertexArray.Bind();
    }

    /// <summary>Releases the GPU buffers and vertex array. Idempotent.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _vertexArray.Dispose();
        _indexBuffer.Dispose();
        _vertexBuffer.Dispose();
    }
}
