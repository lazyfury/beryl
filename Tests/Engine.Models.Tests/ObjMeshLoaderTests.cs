using System.Numerics;
using System.Runtime.InteropServices;
using Engine.Assets;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Models;
using Engine.Rendering;

namespace Engine.Models.Tests;

public class ObjMeshLoaderTests
{
    private const string TriangleObj = """
        # simple triangle
        v 0 0 0
        v 1 0 0
        v 0 1 0
        vt 0 0
        vt 1 0
        vt 0 1
        vn 0 0 1
        f 1/1/1 2/2/1 3/3/1
        """;

    [Fact]
    public void Constructor_ValidatesDevice()
    {
        Assert.Throws<ArgumentNullException>(() => new ObjMeshLoader(null!));
        Assert.Throws<InvalidOperationException>(() => new ObjMeshLoader(new FakeGraphicsDevice { IsInitialized = false }));
    }

    [Fact]
    public void Parse_ExceedingLimitsOrHugeCoordinates_ThrowsAssetLoadException()
    {
        var device = new FakeGraphicsDevice();

        Assert.Throws<AssetLoadException>(() =>
            ObjMeshLoader.Parse(device, TriangleObj, limits: new AssetLoadLimits(maxObjLines: 2)));
        Assert.Throws<AssetLoadException>(() =>
            ObjMeshLoader.Parse(device, TriangleObj, limits: new AssetLoadLimits(maxObjLineLength: 4)));
        Assert.Throws<AssetLoadException>(() =>
            ObjMeshLoader.Parse(device, TriangleObj, limits: new AssetLoadLimits(maxObjPositions: 2)));
        Assert.Throws<AssetLoadException>(() =>
            ObjMeshLoader.Parse(device, TriangleObj, limits: new AssetLoadLimits(maxObjTexCoords: 2)));

        var twoNormals = """
            v 0 0 0
            v 1 0 0
            v 0 1 0
            vn 0 0 1
            vn 0 1 0
            f 1//1 2//1 3//2
            """;
        Assert.Throws<AssetLoadException>(() =>
            ObjMeshLoader.Parse(device, twoNormals, limits: new AssetLoadLimits(maxObjNormals: 1)));

        var quad = """
            v 0 0 0
            v 1 0 0
            v 1 1 0
            v 0 1 0
            f 1 2 3 4
            """;
        Assert.Throws<AssetLoadException>(() =>
            ObjMeshLoader.Parse(device, quad, limits: new AssetLoadLimits(maxObjFaceCorners: 3)));

        var huge = "v 0 0 0\nv 1 0 0\nv 0 1e20 0\nf 1 2 3";
        Assert.Throws<AssetLoadException>(() => ObjMeshLoader.Parse(device, huge));
    }

    [Fact]
    public void Parse_Triangle_ReadsPositionsNormalsUvsAndBounds()
    {
        var device = new FakeGraphicsDevice();
        using var asset = ObjMeshLoader.Parse(device, TriangleObj, "triangle.obj");

        Assert.Equal(3, asset.VertexCount);
        Assert.Equal(3, asset.IndexCount);
        Assert.Equal(new Vector3(0f, 0f, 0f), asset.BoundsMin);
        Assert.Equal(new Vector3(1f, 1f, 0f), asset.BoundsMax);
        Assert.Equal(new Vector3(1f, 1f, 0f), asset.BoundsSize);

        var vertices = MemoryMarshal.Cast<byte, MeshVertex>(device.Buffers[0].Updates[^1]).ToArray();
        var indices = MemoryMarshal.Cast<byte, ushort>(device.Buffers[1].Updates[^1]).ToArray();
        Assert.Equal(new MeshVertex(new Vector3(0f, 0f, 0f), Vector3.UnitZ, Color.White, new Vector2(0f, 0f)), vertices[0]);
        Assert.Equal(new MeshVertex(new Vector3(1f, 0f, 0f), Vector3.UnitZ, Color.White, new Vector2(1f, 0f)), vertices[1]);
        Assert.Equal(new MeshVertex(new Vector3(0f, 1f, 0f), Vector3.UnitZ, Color.White, new Vector2(0f, 1f)), vertices[2]);
        Assert.Equal(new ushort[] { 0, 1, 2 }, indices);

        asset.Dispose();
        asset.Dispose();
        Assert.True(asset.IsDisposed);
        Assert.All(device.Buffers, buffer => Assert.True(buffer.IsDisposed));
        Assert.True(device.VertexArrays[0].IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => asset.Mesh);
    }

    [Fact]
    public void Parse_Quad_FanTriangulatesAndUsesExplicitNormals()
    {
        var device = new FakeGraphicsDevice();
        var obj = """
            v 0 0 0
            v 1 0 0
            v 1 1 0
            v 0 1 0
            vt 0 0
            vt 1 0
            vt 1 1
            vt 0 1
            vn 0 0 1
            f 1/1/1 2/2/1 3/3/1 4/4/1
            """;
        using var asset = ObjMeshLoader.Parse(device, obj);

        Assert.Equal(4, asset.VertexCount);
        Assert.Equal(6, asset.IndexCount);
        var indices = MemoryMarshal.Cast<byte, ushort>(device.Buffers[1].Updates[^1]).ToArray();
        Assert.Equal(new ushort[] { 0, 1, 2, 0, 2, 3 }, indices);
    }

    [Fact]
    public void Parse_SupportsNegativeIndicesAndVertexOnlyFaces()
    {
        var device = new FakeGraphicsDevice();
        var obj = """
            v 0 0 0
            v 1 0 0
            v 0 1 0
            vn 0 0 1
            f -3//1 -2//1 -1//1
            """;
        using var asset = ObjMeshLoader.Parse(device, obj);

        var vertices = MemoryMarshal.Cast<byte, MeshVertex>(device.Buffers[0].Updates[^1]).ToArray();
        Assert.Equal(3, vertices.Length);
        Assert.All(vertices, vertex =>
        {
            Assert.Equal(Vector3.UnitZ, vertex.Normal);
            Assert.Equal(Vector2.Zero, vertex.TexCoord);
            Assert.Equal(Color.White, vertex.Color);
        });
    }

    [Fact]
    public void Parse_MissingNormals_ComputesFlatFaceNormals()
    {
        var device = new FakeGraphicsDevice();
        var obj = """
            v 0 0 0
            v 1 0 0
            v 0 1 0
            v 0 0 1
            f 1 2 3
            f 1 2 4
            """;
        using var asset = ObjMeshLoader.Parse(device, obj);

        var vertices = MemoryMarshal.Cast<byte, MeshVertex>(device.Buffers[0].Updates[^1]).ToArray();
        Assert.Equal(6, vertices.Length);
        Assert.Equal(Vector3.UnitZ, vertices[0].Normal);
        Assert.Equal(Vector3.UnitZ, vertices[1].Normal);
        Assert.Equal(Vector3.UnitZ, vertices[2].Normal);
        Assert.Equal(-Vector3.UnitY, vertices[3].Normal);
        Assert.Equal(-Vector3.UnitY, vertices[4].Normal);
        Assert.Equal(-Vector3.UnitY, vertices[5].Normal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("v 0 0 0\n")]
    [InlineData("v 0 0 NaN\nv 1 0 0\nv 0 1 0\nf 1 2 3")]
    [InlineData("v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2")]
    [InlineData("v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 4")]
    [InlineData("v 0 0 0\nv 1 0 0\nv 0 1 0\nf 0 1 2")]
    [InlineData("v 0 0 0\nv 1 0 0\nv 0 1 0\nvn 0 0 0\nf 1//1 2//1 3//1")]
    [InlineData("v 0 0 0\nv 1 0 0\nv 2 0 0\nf 1 2 3")]
    [InlineData("v 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3")]
    [InlineData("v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1/1/1/1 2 3")]
    public void Parse_MalformedInput_ThrowsAssetLoadException(string content)
    {
        var device = new FakeGraphicsDevice();
        var exception = Assert.Throws<AssetLoadException>(() => ObjMeshLoader.Parse(device, content, "bad.obj"));
        Assert.Contains("bad.obj", exception.Message);
        Assert.Empty(device.Buffers);
    }

    [Fact]
    public void Load_ReadsFileAndWrapsMissingFileErrors()
    {
        var device = new FakeGraphicsDevice();
        var loader = new ObjMeshLoader(device);
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.obj");
        File.WriteAllText(path, TriangleObj);

        try
        {
            using var asset = loader.Load(path);
            Assert.Equal(3, asset.VertexCount);
        }
        finally
        {
            File.Delete(path);
        }

        Assert.Throws<ArgumentException>(() => loader.Load(string.Empty));
        Assert.Throws<AssetLoadException>(() => loader.Load(path));
    }

    [Fact]
    public void AssetManager_CachesMeshAssetAndDisposesOnLastHandle()
    {
        var root = Path.Combine(Path.GetTempPath(), $"mygameengine-model-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        var modelPath = Path.Combine(root, "triangle.obj");
        File.WriteAllText(modelPath, TriangleObj);

        try
        {
            var device = new FakeGraphicsDevice();
            var manager = new AssetManager(root);
            manager.RegisterLoader(new ObjMeshLoader(device));

            var first = manager.Load<MeshAsset>("triangle.obj");
            var second = manager.Load<MeshAsset>("triangle.obj");
            var meshAsset = first.Asset;
            Assert.Same(meshAsset, second.Asset);
            Assert.Equal(2, device.Buffers.Count);

            first.Dispose();
            Assert.False(meshAsset.IsDisposed);
            second.Dispose();
            Assert.True(meshAsset.IsDisposed);
            Assert.Equal(0, manager.LoadedAssetCount);
            manager.Dispose();
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void MeshAsset_ValidatesBounds()
    {
        var device = new FakeGraphicsDevice();
        using var mesh = Mesh.CreateCube(device);
        Assert.Throws<ArgumentNullException>(() => new MeshAsset(null!, Vector3.Zero, Vector3.One));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshAsset(mesh, Vector3.One, Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshAsset(mesh, new Vector3(float.NaN, 0f, 0f), Vector3.One));
    }

    private sealed class FakeGraphicsDevice : IGraphicsDevice
    {
        public bool IsInitialized { get; set; } = true;

        public GraphicsDeviceInfo Info { get; } = new()
        {
            Backend = "Fake",
            ApiVersion = new Version(3, 3),
            VersionString = "fake",
            Vendor = "fake",
            Renderer = "fake",
            ShadingLanguageVersion = "330",
        };

        public int FramebufferWidth => 1280;

        public int FramebufferHeight => 720;

        public List<FakeBuffer> Buffers { get; } = [];

        public List<FakeVertexArray> VertexArrays { get; } = [];

        public void Initialize() => IsInitialized = true;

        public void SetScissor(int x, int y, int width, int height)
        {
        }

        public void ResetScissor()
        {
        }

        public void EnableDepthTest(bool enabled)
        {
        }

        public void EnableCulling(bool enabled)
        {
        }

        public void SetCullFace(CullFaceMode mode)
        {
        }

        public void Clear(Color color)
        {
        }

        public void Present()
        {
        }

        public IShader CreateShader(ShaderDescription description) => throw new NotSupportedException();

        public IBuffer CreateBuffer(BufferDescription description)
        {
            var buffer = new FakeBuffer(description);
            Buffers.Add(buffer);
            return buffer;
        }

        public ITexture CreateTexture(TextureDescription description) => throw new NotSupportedException();

        public IVertexArray CreateVertexArray(VertexArrayDescription description)
        {
            var vertexArray = new FakeVertexArray(description);
            VertexArrays.Add(vertexArray);
            return vertexArray;
        }

        public void DrawIndexed(int indexCount)
        {
        }

        public void Dispose()
        {
        }
    }

    private sealed class FakeBuffer(BufferDescription description) : IBuffer
    {
        public BufferDescription Description { get; } = description;

        public int SizeInBytes => Description.SizeInBytes;

        public List<byte[]> Updates { get; } = [];

        public bool IsDisposed { get; private set; }

        public void UpdateData(ReadOnlySpan<byte> data)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            Updates.Add(data.ToArray());
        }

        public void Dispose() => IsDisposed = true;
    }

    private sealed class FakeVertexArray(VertexArrayDescription description) : IVertexArray
    {
        public VertexArrayDescription Description { get; } = description;

        public bool IsDisposed { get; private set; }

        public void Bind()
        {
        }

        public void Dispose() => IsDisposed = true;
    }
}
