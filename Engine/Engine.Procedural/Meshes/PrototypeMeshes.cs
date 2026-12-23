using System.Numerics;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Rendering;

namespace Engine.Procedural.Meshes;

/// <summary>
/// Deterministic prototype/graybox mesh generators built on <see cref="Mesh"/> and
/// <see cref="MeshVertex"/> (16-bit indices, outward normals, UVs and vertex colors). All meshes are
/// owned by the caller and must be disposed on the graphics-context thread before the device.
/// </summary>
public static class PrototypeMeshes
{
    /// <summary>Generates a prototype mesh of the requested kind.</summary>
    /// <param name="device">Initialized graphics device.</param>
    /// <param name="kind">Mesh kind.</param>
    /// <param name="options">Generation options; defaults are used when null.</param>
    /// <returns>The generated mesh.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="device"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when options are invalid for the kind.</exception>
    /// <exception cref="ArgumentException">Thrown when the generated mesh exceeds the 16-bit index limit.</exception>
    public static Mesh Create(IGraphicsDevice device, PrototypeMeshKind kind, PrototypeMeshOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(device);

        if (!device.IsInitialized)
        {
            throw new InvalidOperationException("The graphics device must be initialized before creating meshes.");
        }

        var opts = options ?? new PrototypeMeshOptions();
        ValidateCommon(opts);
        var builder = new MeshBuilder();

        switch (kind)
        {
            case PrototypeMeshKind.Cube:
                ValidatePositive(opts.Width, nameof(opts.Width));
                ValidatePositive(opts.Height, nameof(opts.Height));
                ValidatePositive(opts.Depth, nameof(opts.Depth));
                builder.AddBox(
                    new Vector3(-opts.Width * 0.5f, -opts.Height * 0.5f, -opts.Depth * 0.5f),
                    new Vector3(opts.Width * 0.5f, opts.Height * 0.5f, opts.Depth * 0.5f),
                    opts.Color);
                break;

            case PrototypeMeshKind.Plane:
                ValidatePositive(opts.Width, nameof(opts.Width));
                ValidatePositive(opts.Depth, nameof(opts.Depth));
                AddHorizontalQuad(builder, opts.Width, opts.Depth, opts.Color);
                break;

            case PrototypeMeshKind.Ramp:
                ValidatePositive(opts.Width, nameof(opts.Width));
                ValidatePositive(opts.Height, nameof(opts.Height));
                ValidatePositive(opts.Depth, nameof(opts.Depth));
                AddRamp(builder, opts);
                break;

            case PrototypeMeshKind.Stairs:
                ValidatePositive(opts.Width, nameof(opts.Width));
                ValidatePositive(opts.Height, nameof(opts.Height));
                ValidatePositive(opts.Depth, nameof(opts.Depth));

                if (opts.Steps is < 1 or > 32)
                {
                    throw new ArgumentOutOfRangeException(nameof(opts.Steps), opts.Steps, "Steps must be between 1 and 32.");
                }

                AddStairs(builder, opts);
                break;

            case PrototypeMeshKind.Pillar:
                ValidatePositive(opts.Width, nameof(opts.Width));
                ValidatePositive(opts.Height, nameof(opts.Height));
                ValidatePositive(opts.Depth, nameof(opts.Depth));
                builder.AddBox(
                    new Vector3(-opts.Width * 0.5f, 0f, -opts.Depth * 0.5f),
                    new Vector3(opts.Width * 0.5f, opts.Height, opts.Depth * 0.5f),
                    opts.Color);
                break;

            case PrototypeMeshKind.Wall:
                ValidatePositive(opts.Width, nameof(opts.Width));
                ValidatePositive(opts.Height, nameof(opts.Height));
                ValidatePositive(opts.Depth, nameof(opts.Depth));
                builder.AddBox(
                    new Vector3(-opts.Width * 0.5f, 0f, -opts.Depth * 0.5f),
                    new Vector3(opts.Width * 0.5f, opts.Height, opts.Depth * 0.5f),
                    opts.Color);
                break;

            case PrototypeMeshKind.Doorway:
                ValidateDoorway(opts);
                AddDoorway(builder, opts);
                break;

            case PrototypeMeshKind.Sphere:
                ValidatePositive(opts.Radius, nameof(opts.Radius));

                if (opts.Segments is < 3 or > 64)
                {
                    throw new ArgumentOutOfRangeException(nameof(opts.Segments), opts.Segments, "Segments must be between 3 and 64.");
                }

                if (opts.Rings is < 2 or > 64)
                {
                    throw new ArgumentOutOfRangeException(nameof(opts.Rings), opts.Rings, "Rings must be between 2 and 64.");
                }

                AddSphere(builder, opts);
                break;

            case PrototypeMeshKind.Cylinder:
                ValidatePositive(opts.Radius, nameof(opts.Radius));
                ValidatePositive(opts.Height, nameof(opts.Height));

                if (opts.Segments is < 3 or > 64)
                {
                    throw new ArgumentOutOfRangeException(nameof(opts.Segments), opts.Segments, "Segments must be between 3 and 64.");
                }

                AddCylinder(builder, opts);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown prototype mesh kind.");
        }

        return Mesh.Create(device, builder.Vertices.ToArray(), builder.Indices.ToArray());
    }

    private static void ValidateCommon(PrototypeMeshOptions options)
    {
        ValidatePositive(options.Width, nameof(options.Width));
        ValidatePositive(options.Height, nameof(options.Height));
        ValidatePositive(options.Depth, nameof(options.Depth));
        ValidatePositive(options.Radius, nameof(options.Radius));

        if (!float.IsFinite(options.WallThickness) || options.WallThickness <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(options.WallThickness), options.WallThickness, "WallThickness must be finite and greater than zero.");
        }

        if (options.Steps is < 1 or > 32)
        {
            throw new ArgumentOutOfRangeException(nameof(options.Steps), options.Steps, "Steps must be between 1 and 32.");
        }

        if (options.Segments is < 3 or > 64)
        {
            throw new ArgumentOutOfRangeException(nameof(options.Segments), options.Segments, "Segments must be between 3 and 64.");
        }

        if (options.Rings is < 2 or > 64)
        {
            throw new ArgumentOutOfRangeException(nameof(options.Rings), options.Rings, "Rings must be between 2 and 64.");
        }
    }

    private static void ValidatePositive(float value, string name)
    {
        if (!float.IsFinite(value) || value <= 0f)
        {
            throw new ArgumentOutOfRangeException(name, value, "Value must be finite and greater than zero.");
        }
    }

    private static void ValidateDoorway(PrototypeMeshOptions options)
    {
        ValidatePositive(options.Width, nameof(options.Width));
        ValidatePositive(options.Height, nameof(options.Height));
        ValidatePositive(options.Depth, nameof(options.Depth));
        ValidatePositive(options.WallThickness, nameof(options.WallThickness));

        if (options.Width <= options.WallThickness * 2f)
        {
            throw new ArgumentOutOfRangeException(nameof(options.Width), options.Width, "Doorway Width must be greater than 2 * WallThickness.");
        }

        if (options.Height <= options.WallThickness)
        {
            throw new ArgumentOutOfRangeException(nameof(options.Height), options.Height, "Doorway Height must be greater than WallThickness.");
        }
    }

    private static void AddHorizontalQuad(MeshBuilder builder, float width, float depth, Color color)
    {
        var hw = width * 0.5f;
        var hd = depth * 0.5f;
        var normal = Vector3.UnitY;
        builder.AddQuad(
            new Vector3(-hw, 0f, -hd),
            new Vector3(-hw, 0f, hd),
            new Vector3(hw, 0f, hd),
            new Vector3(hw, 0f, -hd),
            normal,
            color);
    }

    private static void AddRamp(MeshBuilder builder, PrototypeMeshOptions options)
    {
        var hw = options.Width * 0.5f;
        var hd = options.Depth * 0.5f;
        var h = options.Height;
        var c = options.Color;
        var bl0 = new Vector3(-hw, 0f, -hd);
        var br0 = new Vector3(hw, 0f, -hd);
        var bl1 = new Vector3(-hw, 0f, hd);
        var br1 = new Vector3(hw, 0f, hd);
        var tl0 = new Vector3(-hw, h, -hd);
        var tr0 = new Vector3(hw, h, -hd);

        // Bottom (normal -Y)
        builder.AddQuad(bl0, bl1, br1, br0, -Vector3.UnitY, c);
        // Back vertical face (normal -Z)
        builder.AddQuad(br0, bl0, tl0, tr0, -Vector3.UnitZ, c);
        // Sloped top from back top edge to front bottom edge; normal points up/+Z.
        var normal = Vector3.Normalize(new Vector3(0f, options.Depth, options.Height));
        builder.AddQuad(tl0, tr0, br1, bl1, normal, c);
        // Left side triangle (normal -X) and right side triangle (normal +X)
        builder.AddTriangle(bl0, tl0, bl1, -Vector3.UnitX, c);
        builder.AddTriangle(br0, br1, tr0, Vector3.UnitX, c);
    }

    private static void AddStairs(MeshBuilder builder, PrototypeMeshOptions options)
    {
        var hw = options.Width * 0.5f;
        var hd = options.Depth * 0.5f;
        var stepHeight = options.Height / options.Steps;
        var stepDepth = options.Depth / options.Steps;

        for (var step = 0; step < options.Steps; step++)
        {
            var z0 = -hd + (step * stepDepth);
            builder.AddBox(
                new Vector3(-hw, 0f, z0),
                new Vector3(hw, (step + 1) * stepHeight, hd),
                options.Color);
        }
    }

    private static void AddDoorway(MeshBuilder builder, PrototypeMeshOptions options)
    {
        var hw = options.Width * 0.5f;
        var hd = options.Depth * 0.5f;
        var t = options.WallThickness;
        var c = options.Color;

        // Left post.
        builder.AddBox(new Vector3(-hw, 0f, -hd), new Vector3(-hw + t, options.Height, hd), c);
        // Right post.
        builder.AddBox(new Vector3(hw - t, 0f, -hd), new Vector3(hw, options.Height, hd), c);
        // Lintel across the top.
        builder.AddBox(new Vector3(-hw, options.Height - t, -hd), new Vector3(hw, options.Height, hd), c);
    }

    private static void AddSphere(MeshBuilder builder, PrototypeMeshOptions options)
    {
        var radius = options.Radius;
        var color = options.Color;
        var ringCount = options.Rings;
        var segmentCount = options.Segments;
        var baseIndex = builder.VertexCount;

        for (var ring = 0; ring <= ringCount; ring++)
        {
            var phi = MathF.PI * ring / ringCount;
            var y = MathF.Cos(phi) * radius;
            var ringRadius = MathF.Sin(phi) * radius;

            for (var segment = 0; segment <= segmentCount; segment++)
            {
                var theta = MathF.PI * 2f * segment / segmentCount;
                var x = MathF.Cos(theta) * ringRadius;
                var z = MathF.Sin(theta) * ringRadius;
                var normal = Vector3.Normalize(new Vector3(x, y, z));
                builder.AddVertex(
                    new Vector3(x, y, z),
                    normal,
                    color,
                    new Vector2((float)segment / segmentCount, (float)ring / ringCount));
            }
        }

        var stride = segmentCount + 1;

        for (var ring = 0; ring < ringCount; ring++)
        {
            for (var segment = 0; segment < segmentCount; segment++)
            {
                var a = (ushort)(baseIndex + (ring * stride) + segment);
                var b = (ushort)(a + 1);
                var c = (ushort)(a + stride);
                var d = (ushort)(c + 1);
                builder.AddIndexedTriangle(a, b, d);
                builder.AddIndexedTriangle(a, d, c);
            }
        }
    }

    private static void AddCylinder(MeshBuilder builder, PrototypeMeshOptions options)
    {
        var radius = options.Radius;
        var height = options.Height;
        var color = options.Color;
        var segmentCount = options.Segments;

        // Side wall (duplicated seam).
        var sideBase = builder.VertexCount;

        for (var segment = 0; segment <= segmentCount; segment++)
        {
            var theta = MathF.PI * 2f * segment / segmentCount;
            var x = MathF.Cos(theta) * radius;
            var z = MathF.Sin(theta) * radius;
            var normal = Vector3.Normalize(new Vector3(x, 0f, z));
            var u = (float)segment / segmentCount;

            builder.AddVertex(new Vector3(x, 0f, z), normal, color, new Vector2(u, 1f));
            builder.AddVertex(new Vector3(x, height, z), normal, color, new Vector2(u, 0f));
        }

        for (var segment = 0; segment < segmentCount; segment++)
        {
            var bottom = (ushort)(sideBase + (segment * 2));
            var top = (ushort)(bottom + 1);
            var nextBottom = (ushort)(bottom + 2);
            var nextTop = (ushort)(bottom + 3);
            builder.AddIndexedTriangle(bottom, nextBottom, nextTop);
            builder.AddIndexedTriangle(bottom, nextTop, top);
        }

        // Top cap (+Y) and bottom cap (-Y) as triangle fans with own normals/UVs.
        AddCap(builder, radius, height, segmentCount, Vector3.UnitY, color, true);
        AddCap(builder, radius, 0f, segmentCount, -Vector3.UnitY, color, false);
    }

    private static void AddCap(
        MeshBuilder builder,
        float radius,
        float y,
        int segmentCount,
        Vector3 normal,
        Color color,
        bool top)
    {
        var centerIndex = (ushort)builder.VertexCount;
        builder.AddVertex(new Vector3(0f, y, 0f), normal, color, new Vector2(0.5f, 0.5f));

        for (var segment = 0; segment < segmentCount; segment++)
        {
            var theta = MathF.PI * 2f * segment / segmentCount;
            var x = MathF.Cos(theta) * radius;
            var z = MathF.Sin(theta) * radius;
            builder.AddVertex(new Vector3(x, y, z), normal, color, new Vector2(0.5f + (x / (radius * 2f)), 0.5f + (z / (radius * 2f))));
        }

        for (var segment = 0; segment < segmentCount; segment++)
        {
            var current = (ushort)(centerIndex + 1 + segment);
            var next = (ushort)(centerIndex + 1 + ((segment + 1) % segmentCount));

            if (top)
            {
                builder.AddIndexedTriangle(centerIndex, next, current);
            }
            else
            {
                builder.AddIndexedTriangle(centerIndex, current, next);
            }
        }
    }

    private sealed class MeshBuilder
    {
        public List<MeshVertex> Vertices { get; } = new();

        public List<ushort> Indices { get; } = new();

        public ushort VertexCount => (ushort)Vertices.Count;

        public ushort AddVertex(Vector3 position, Vector3 normal, Color color, Vector2 uv)
        {
            if (Vertices.Count >= ushort.MaxValue)
            {
                throw new ArgumentException("Generated mesh exceeds the 16-bit vertex/index limit (65535 vertices).");
            }

            var index = (ushort)Vertices.Count;
            Vertices.Add(new MeshVertex(position, normal, color, uv));
            return index;
        }

        public void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, Color color)
        {
            var baseIndex = AddVertex(p0, normal, color, new Vector2(0f, 1f));
            AddVertex(p1, normal, color, new Vector2(1f, 1f));
            AddVertex(p2, normal, color, new Vector2(1f, 0f));
            AddVertex(p3, normal, color, new Vector2(0f, 0f));
            AddIndexedTriangle(baseIndex, (ushort)(baseIndex + 1), (ushort)(baseIndex + 2));
            AddIndexedTriangle(baseIndex, (ushort)(baseIndex + 2), (ushort)(baseIndex + 3));
        }

        public void AddTriangle(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 normal, Color color)
        {
            var baseIndex = AddVertex(p0, normal, color, new Vector2(0f, 1f));
            AddVertex(p1, normal, color, new Vector2(1f, 1f));
            AddVertex(p2, normal, color, new Vector2(0.5f, 0f));
            AddIndexedTriangle(baseIndex, (ushort)(baseIndex + 1), (ushort)(baseIndex + 2));
        }

        public void AddIndexedTriangle(ushort a, ushort b, ushort c)
        {
            Indices.Add(a);
            Indices.Add(b);
            Indices.Add(c);
        }

        public void AddBox(Vector3 min, Vector3 max, Color color)
        {
            // +Z / -Z
            AddQuad(
                new Vector3(min.X, min.Y, max.Z), new Vector3(max.X, min.Y, max.Z),
                new Vector3(max.X, max.Y, max.Z), new Vector3(min.X, max.Y, max.Z),
                Vector3.UnitZ, color);
            AddQuad(
                new Vector3(max.X, min.Y, min.Z), new Vector3(min.X, min.Y, min.Z),
                new Vector3(min.X, max.Y, min.Z), new Vector3(max.X, max.Y, min.Z),
                -Vector3.UnitZ, color);
            // +X / -X
            AddQuad(
                new Vector3(max.X, min.Y, max.Z), new Vector3(max.X, min.Y, min.Z),
                new Vector3(max.X, max.Y, min.Z), new Vector3(max.X, max.Y, max.Z),
                Vector3.UnitX, color);
            AddQuad(
                new Vector3(min.X, min.Y, min.Z), new Vector3(min.X, min.Y, max.Z),
                new Vector3(min.X, max.Y, max.Z), new Vector3(min.X, max.Y, min.Z),
                -Vector3.UnitX, color);
            // +Y / -Y
            AddQuad(
                new Vector3(min.X, max.Y, max.Z), new Vector3(max.X, max.Y, max.Z),
                new Vector3(max.X, max.Y, min.Z), new Vector3(min.X, max.Y, min.Z),
                Vector3.UnitY, color);
            AddQuad(
                new Vector3(min.X, min.Y, min.Z), new Vector3(max.X, min.Y, min.Z),
                new Vector3(max.X, min.Y, max.Z), new Vector3(min.X, min.Y, max.Z),
                -Vector3.UnitY, color);
        }
    }
}
