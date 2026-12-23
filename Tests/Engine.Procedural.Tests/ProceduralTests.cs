using System.Numerics;
using System.Runtime.InteropServices;
using Engine.Assets;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Procedural.Meshes;
using Engine.Procedural.Prototypes;
using Engine.Procedural.Textures;
using Engine.Rendering;
using Engine.Scene;
using SceneType = Engine.Scene.Scene;

namespace Engine.Procedural.Tests;

public class ProceduralTests
{
    private static Color Pixel(ImageData image, int x, int y)
    {
        var pixels = image.RgbaPixels.Span;
        var i = ((y * image.Width) + x) * 4;
        return new Color(pixels[i] / 255f, pixels[i + 1] / 255f, pixels[i + 2] / 255f, pixels[i + 3] / 255f);
    }

    [Fact]
    public void SolidColor_FillsAllPixelsWithPrimary()
    {
        var primary = Color.FromBytes(10, 20, 30, 255);
        var image = ProceduralTextures.CreateImage(
            ProceduralTextureKind.SolidColor,
            new ProceduralTextureOptions { Width = 8, Height = 4, PrimaryColor = primary });

        Assert.Equal(8, image.Width);
        Assert.Equal(4, image.Height);
        Assert.Equal(8 * 4 * 4, image.RgbaPixels.Length);
        Assert.All(Enumerable.Range(0, 8 * 4), index =>
        {
            var pixel = Pixel(image, index % 8, index / 8);
            Assert.Equal(primary, pixel);
        });
    }

    [Fact]
    public void Checker_AlternatesCells_AndIsDeterministic()
    {
        var options = new ProceduralTextureOptions
        {
            Width = 8,
            Height = 8,
            CellSize = 4,
            PrimaryColor = Color.White,
            SecondaryColor = Color.Black,
        };
        var first = ProceduralTextures.CreateImage(ProceduralTextureKind.Checker, options);
        var second = ProceduralTextures.CreateImage(ProceduralTextureKind.Checker, options);

        Assert.Equal(first.RgbaPixels.ToArray(), second.RgbaPixels.ToArray());
        Assert.Equal(Color.White, Pixel(first, 0, 0));
        Assert.Equal(Color.Black, Pixel(first, 4, 0));
        Assert.Equal(Color.Black, Pixel(first, 0, 4));
        Assert.Equal(Color.White, Pixel(first, 4, 4));
    }

    [Fact]
    public void GridAndUvGrid_DrawLinesAndAccentAxes()
    {
        var options = new ProceduralTextureOptions
        {
            Width = 16,
            Height = 16,
            CellSize = 8,
            LineWidth = 1,
            PrimaryColor = Color.FromBytes(200, 200, 200),
            SecondaryColor = Color.FromBytes(50, 50, 50),
            AccentColor = Color.FromBytes(240, 20, 20),
            DrawAxisLines = true,
        };

        var grid = ProceduralTextures.CreateImage(ProceduralTextureKind.Grid, options);
        var uv = ProceduralTextures.CreateImage(ProceduralTextureKind.UvGrid, options);

        Assert.Equal(options.SecondaryColor, Pixel(grid, 0, 3));
        Assert.Equal(options.PrimaryColor, Pixel(grid, 2, 2));
        Assert.Equal(options.SecondaryColor, Pixel(uv, 0, 3));
        Assert.Equal(options.AccentColor, Pixel(uv, 8, 3));
        Assert.Equal(options.AccentColor, Pixel(uv, 3, 8));
        Assert.Equal(options.PrimaryColor, Pixel(uv, 2, 2));
    }

    [Fact]
    public void Noise_IsDeterministicPerSeed_AndChangesWithSeed()
    {
        var options = new ProceduralTextureOptions
        {
            Width = 16,
            Height = 16,
            CellSize = 4,
            Seed = 7,
            PrimaryColor = Color.Black,
            SecondaryColor = Color.White,
        };

        var a = ProceduralTextures.CreateImage(ProceduralTextureKind.Noise, options);
        var b = ProceduralTextures.CreateImage(ProceduralTextureKind.Noise, options);
        var c = ProceduralTextures.CreateImage(
            ProceduralTextureKind.Noise,
            new ProceduralTextureOptions
            {
                Width = 16,
                Height = 16,
                CellSize = 4,
                Seed = 8,
                PrimaryColor = Color.Black,
                SecondaryColor = Color.White,
            });

        Assert.Equal(a.RgbaPixels.ToArray(), b.RgbaPixels.ToArray());
        Assert.NotEqual(a.RgbaPixels.ToArray(), c.RgbaPixels.ToArray());
        var distinct = a.RgbaPixels.ToArray().Select((value, index) => (value, index)).Where(t => t.index % 4 == 0).Select(t => t.value).Distinct().Count();
        Assert.True(distinct > 1);
    }

    [Fact]
    public void Gradient_EndpointsMatchColorsForAngles()
    {
        var horizontal = ProceduralTextures.CreateImage(
            ProceduralTextureKind.Gradient,
            new ProceduralTextureOptions
            {
                Width = 8,
                Height = 4,
                PrimaryColor = Color.Black,
                SecondaryColor = Color.White,
                GradientAngleDegrees = 0f,
            });
        Assert.Equal(Color.Black, Pixel(horizontal, 0, 2));
        Assert.Equal(Color.White, Pixel(horizontal, 7, 2));
        Assert.True(Pixel(horizontal, 4, 2).R is > 0.4f and < 0.6f);

        var vertical = ProceduralTextures.CreateImage(
            ProceduralTextureKind.Gradient,
            new ProceduralTextureOptions
            {
                Width = 8,
                Height = 8,
                PrimaryColor = Color.Black,
                SecondaryColor = Color.White,
                GradientAngleDegrees = 90f,
            });
        Assert.Equal(Color.Black, Pixel(vertical, 4, 0));
        Assert.Equal(Color.White, Pixel(vertical, 4, 7));
    }

    [Fact]
    public void Markers_HaveTransparentBackgroundsAndVisibleShapes()
    {
        var options = new ProceduralTextureOptions
        {
            Width = 32,
            Height = 32,
            LineWidth = 2,
            PrimaryColor = Color.FromBytes(200, 200, 200),
            AccentColor = Color.FromBytes(240, 80, 80),
        };

        var cross = ProceduralTextures.CreateImage(ProceduralTextureKind.MarkerCrosshair, options);
        Assert.Equal(0f, Pixel(cross, 1, 1).A);
        Assert.Equal(options.PrimaryColor, Pixel(cross, 16, 3));
        Assert.Equal(options.AccentColor, Pixel(cross, 16, 16));

        var arrow = ProceduralTextures.CreateImage(ProceduralTextureKind.MarkerArrow, options);
        Assert.Equal(0f, Pixel(arrow, 1, 1).A);
        Assert.Equal(options.PrimaryColor, Pixel(arrow, 16, 16));

        var circle = ProceduralTextures.CreateImage(ProceduralTextureKind.MarkerCircle, options);
        Assert.Equal(0f, Pixel(circle, 0, 0).A);
        Assert.True(Pixel(circle, 16, 16).A > 0f);

        var box = ProceduralTextures.CreateImage(ProceduralTextureKind.MarkerBox, options);
        Assert.Equal(0f, Pixel(box, 16, 16).A);
        Assert.Equal(options.PrimaryColor, Pixel(box, 4, 16));
    }

    [Theory]
    [InlineData(ProceduralTextureKind.MarkerArrow)]
    [InlineData(ProceduralTextureKind.MarkerCircle)]
    public void Markers_UseSupersampledAntiAliasedCoverage(ProceduralTextureKind kind)
    {
        var image = ProceduralTextures.CreateImage(kind, new ProceduralTextureOptions
        {
            Width = 128,
            Height = 128,
            LineWidth = 4,
            PrimaryColor = Color.White,
            AccentColor = Color.FromBytes(240, 80, 80),
        });

        var partialAlpha = 0;
        for (var i = 3; i < image.RgbaPixels.Length; i += 4)
        {
            var alpha = image.RgbaPixels.Span[i];
            if (alpha is > 0 and < 255)
            {
                partialAlpha++;
            }
        }

        Assert.True(partialAlpha > 0, $"{kind} should contain fractional-alpha anti-aliased edge pixels.");
        Assert.Contains(0, Enumerable.Range(0, image.RgbaPixels.Length / 4).Select(i => (int)image.RgbaPixels.Span[(i * 4) + 3]));
    }

    [Fact]
    public void Texture_ValidationAndGpuCreation()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ProceduralTextures.CreateImage(ProceduralTextureKind.SolidColor, new ProceduralTextureOptions { Width = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ProceduralTextures.CreateImage(ProceduralTextureKind.SolidColor, new ProceduralTextureOptions { Height = 5000 }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ProceduralTextures.CreateImage(ProceduralTextureKind.Checker, new ProceduralTextureOptions { CellSize = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ProceduralTextures.CreateImage(ProceduralTextureKind.Grid, new ProceduralTextureOptions { LineWidth = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ProceduralTextures.CreateImage(ProceduralTextureKind.Gradient, new ProceduralTextureOptions { GradientAngleDegrees = float.NaN }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ProceduralTextures.CreateImage(ProceduralTextureKind.SolidColor, new ProceduralTextureOptions { PrimaryColor = new Color(float.NaN, 0f, 0f) }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ProceduralTextures.CreateImage((ProceduralTextureKind)999));

        var device = new FakeGraphicsDevice();
        var options = new ProceduralTextureOptions
        {
            Width = 16,
            Height = 8,
            Filter = TextureFilter.Nearest,
            Wrap = TextureWrap.Repeat,
        };
        using var asset = ProceduralTextures.CreateTexture(device, ProceduralTextureKind.Checker, options);

        Assert.Equal(16, asset.Width);
        Assert.Equal(8, asset.Height);
        var texture = Assert.Single(device.Textures);
        Assert.Equal(16, texture.Description.Width);
        Assert.Equal(8, texture.Description.Height);
        Assert.Equal(TextureFilter.Nearest, texture.Description.Filter);
        Assert.Equal(TextureWrap.Repeat, texture.Description.Wrap);
        Assert.Equal(16 * 8 * 4, texture.Description.Pixels.Length);
        asset.Dispose();
        Assert.True(texture.IsDisposed);

        Assert.Throws<InvalidOperationException>(() =>
            ProceduralTextures.CreateTexture(new FakeGraphicsDevice { IsInitialized = false }, ProceduralTextureKind.SolidColor));
    }

    [Theory]
    [InlineData(PrototypeMeshKind.Cube)]
    [InlineData(PrototypeMeshKind.Plane)]
    [InlineData(PrototypeMeshKind.Ramp)]
    [InlineData(PrototypeMeshKind.Stairs)]
    [InlineData(PrototypeMeshKind.Pillar)]
    [InlineData(PrototypeMeshKind.Wall)]
    [InlineData(PrototypeMeshKind.Doorway)]
    [InlineData(PrototypeMeshKind.Sphere)]
    [InlineData(PrototypeMeshKind.Cylinder)]
    public void PrototypeMeshes_CreateValidDeterministicGeometryForEveryKind(PrototypeMeshKind kind)
    {
        var firstDevice = new FakeGraphicsDevice();
        var secondDevice = new FakeGraphicsDevice();
        var options = new PrototypeMeshOptions
        {
            Width = 2f,
            Height = 1.5f,
            Depth = 1f,
            Radius = 0.75f,
            Steps = 3,
            Segments = 8,
            Rings = 4,
            WallThickness = 0.2f,
            Color = Color.FromBytes(180, 190, 200),
        };

        using var first = PrototypeMeshes.Create(firstDevice, kind, options);
        using var second = PrototypeMeshes.Create(secondDevice, kind, options);

        Assert.True(first.VertexCount > 0);
        Assert.True(first.IndexCount > 0);
        Assert.Equal(0, first.IndexCount % 3);
        Assert.Equal(first.VertexCount, second.VertexCount);
        Assert.Equal(first.IndexCount, second.IndexCount);

        var verticesBytes = firstDevice.Buffers[0].Updates[^1];
        var indicesBytes = firstDevice.Buffers[1].Updates[^1];
        var vertices = MemoryMarshal.Cast<byte, MeshVertex>(verticesBytes).ToArray();
        var indices = MemoryMarshal.Cast<byte, ushort>(indicesBytes).ToArray();

        Assert.Equal(first.VertexCount, vertices.Length);
        Assert.Equal(first.IndexCount, indices.Length);
        Assert.Equal(verticesBytes, secondDevice.Buffers[0].Updates[^1]);
        Assert.Equal(indicesBytes, secondDevice.Buffers[1].Updates[^1]);
        Assert.All(indices, index => Assert.True(index < vertices.Length));
        Assert.All(vertices, vertex =>
        {
            Assert.True(float.IsFinite(vertex.Position.X) && float.IsFinite(vertex.Position.Y) && float.IsFinite(vertex.Position.Z));
            Assert.InRange(vertex.Normal.Length(), 0.999f, 1.001f);
            Assert.Equal(options.Color, vertex.Color);
        });
    }

    [Fact]
    public void PrototypeMeshes_CountsAndBounds()
    {
        var opts = new PrototypeMeshOptions { Width = 2f, Height = 1.5f, Depth = 1f, Radius = 0.75f, Steps = 3, Segments = 8, Rings = 4 };

        static (Mesh Mesh, MeshVertex[] Vertices, ushort[] Indices, FakeGraphicsDevice Device) Build(
            PrototypeMeshKind kind,
            PrototypeMeshOptions options)
        {
            var device = new FakeGraphicsDevice();
            var mesh = PrototypeMeshes.Create(device, kind, options);
            var vertices = MemoryMarshal.Cast<byte, MeshVertex>(device.Buffers[0].Updates[^1]).ToArray();
            var indices = MemoryMarshal.Cast<byte, ushort>(device.Buffers[1].Updates[^1]).ToArray();
            return (mesh, vertices, indices, device);
        }

        var (cube, cubeVertices, _, cubeDevice) = Build(PrototypeMeshKind.Cube, opts);
        using (cube)
        {
            Assert.Equal(24, cube.VertexCount);
            Assert.Equal(36, cube.IndexCount);
            Assert.All(cubeVertices, v =>
            {
                Assert.Equal(1f, MathF.Abs(v.Position.X), 3);
                Assert.Equal(0.75f, MathF.Abs(v.Position.Y), 3);
                Assert.Equal(0.5f, MathF.Abs(v.Position.Z), 3);
            });
            cube.Dispose();
            Assert.All(cubeDevice.Buffers, b => Assert.True(b.IsDisposed));
            Assert.True(cubeDevice.VertexArrays[0].IsDisposed);
        }

        var (plane, planeVertices, _, _) = Build(PrototypeMeshKind.Plane, opts);
        using (plane)
        {
            Assert.Equal(4, plane.VertexCount);
            Assert.Equal(6, plane.IndexCount);
            Assert.All(planeVertices, v =>
            {
                Assert.Equal(0f, v.Position.Y);
                Assert.Equal(Vector3.UnitY, v.Normal);
            });
        }

        var (stairs, stairsVertices, _, _) = Build(PrototypeMeshKind.Stairs, opts);
        using (stairs)
        {
            Assert.Equal(3 * 24, stairs.VertexCount);
            Assert.Equal(3 * 36, stairs.IndexCount);
            Assert.Equal(0f, stairsVertices.Min(v => v.Position.Y), 3);
            Assert.Equal(1.5f, stairsVertices.Max(v => v.Position.Y), 3);
        }

        var (doorway, doorwayVertices, _, _) = Build(PrototypeMeshKind.Doorway, opts);
        using (doorway)
        {
            Assert.Equal(3 * 24, doorway.VertexCount);
            Assert.Equal(3 * 36, doorway.IndexCount);
            Assert.Equal(0f, doorwayVertices.Min(v => v.Position.Y), 3);
            Assert.Equal(1.5f, doorwayVertices.Max(v => v.Position.Y), 3);
        }

        var (sphere, sphereVertices, sphereIndices, _) = Build(PrototypeMeshKind.Sphere, opts);
        using (sphere)
        {
            Assert.Equal(9 * 5, sphere.VertexCount);
            Assert.Equal(4 * 8 * 2 * 3, sphere.IndexCount);
            Assert.InRange(sphereVertices.Max(v => v.Position.Length()), 0.74f, 0.76f);
        }
        _ = sphereIndices;

        var (cylinder, cylinderVertices, _, _) = Build(PrototypeMeshKind.Cylinder, opts);
        using (cylinder)
        {
            Assert.Equal(36, cylinder.VertexCount);
            Assert.Equal(96, cylinder.IndexCount);
            Assert.Equal(0f, cylinderVertices.Min(v => v.Position.Y), 3);
            Assert.Equal(1.5f, cylinderVertices.Max(v => v.Position.Y), 3);
            Assert.InRange(cylinderVertices.Max(v => MathF.Sqrt((v.Position.X * v.Position.X) + (v.Position.Z * v.Position.Z))), 0.74f, 0.76f);
        }
    }

    [Fact]
    public void PrototypeMeshes_ValidationRejectsInvalidOptions()
    {
        var device = new FakeGraphicsDevice();

        Assert.Throws<ArgumentNullException>(() => PrototypeMeshes.Create(null!, PrototypeMeshKind.Cube));
        Assert.Throws<InvalidOperationException>(() => PrototypeMeshes.Create(new FakeGraphicsDevice { IsInitialized = false }, PrototypeMeshKind.Cube));
        Assert.Throws<ArgumentOutOfRangeException>(() => PrototypeMeshes.Create(device, PrototypeMeshKind.Cube, new PrototypeMeshOptions { Width = 0f }));
        Assert.Throws<ArgumentOutOfRangeException>(() => PrototypeMeshes.Create(device, PrototypeMeshKind.Cube, new PrototypeMeshOptions { Height = float.NaN }));
        Assert.Throws<ArgumentOutOfRangeException>(() => PrototypeMeshes.Create(device, PrototypeMeshKind.Stairs, new PrototypeMeshOptions { Steps = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => PrototypeMeshes.Create(device, PrototypeMeshKind.Stairs, new PrototypeMeshOptions { Steps = 33 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => PrototypeMeshes.Create(device, PrototypeMeshKind.Sphere, new PrototypeMeshOptions { Segments = 2 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => PrototypeMeshes.Create(device, PrototypeMeshKind.Sphere, new PrototypeMeshOptions { Rings = 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => PrototypeMeshes.Create(device, PrototypeMeshKind.Cylinder, new PrototypeMeshOptions { Radius = -1f }));
        Assert.Throws<ArgumentOutOfRangeException>(() => PrototypeMeshes.Create(device, PrototypeMeshKind.Doorway, new PrototypeMeshOptions { Width = 0.4f, WallThickness = 0.2f }));
        Assert.Throws<ArgumentOutOfRangeException>(() => PrototypeMeshes.Create(device, PrototypeMeshKind.Doorway, new PrototypeMeshOptions { Height = 0.2f, WallThickness = 0.2f }));
        Assert.Throws<ArgumentOutOfRangeException>(() => PrototypeMeshes.Create(device, (PrototypeMeshKind)999));
    }

    [Fact]
    public void Prototype2D_CreatesQuadsWithGeneratedTextures()
    {
        var device = new FakeGraphicsDevice();
        var scene = new SceneType("prototype");
        using var generated = ProceduralTextures.CreateTexture(device, ProceduralTextureKind.Grid);

        var entity = Prototype2D.CreateQuad(
            scene,
            "Floor",
            new Vector3(1f, 2f, 0f),
            new Vector2(4f, 2f),
            generated,
            new TextureRegion(0, 0, 16, 16),
            Color.FromBytes(200, 220, 240));

        Assert.Same(scene, entity.Scene);
        var sprite = entity.GetComponent<SpriteRenderer>();
        Assert.NotNull(sprite);
        Assert.Same(generated.Texture, sprite!.Texture);
        Assert.Equal(new TextureRegion(0, 0, 16, 16), sprite.SourceRegion);
        Assert.Equal(new Vector2(4f, 2f), sprite.Size);
        Assert.Equal(Color.FromBytes(200, 220, 240), sprite.Color);
        Assert.Equal(new Vector3(1f, 2f, 0f), entity.Transform.LocalPosition);

        var (generatedEntity, generatedTexture) = Prototype2D.CreateGeneratedQuad(
            device,
            scene,
            "Marker",
            Vector3.Zero,
            Vector2.One,
            ProceduralTextureKind.MarkerCircle);
        using (generatedTexture)
        {
            Assert.Same(generatedTexture.Texture, generatedEntity.GetComponent<SpriteRenderer>()!.Texture);
        }

        Assert.Throws<ArgumentNullException>(() => Prototype2D.CreateQuad(null!, "x", Vector3.Zero, Vector2.One, generated));
        Assert.Throws<ArgumentNullException>(() => Prototype2D.CreateQuad(scene, "x", Vector3.Zero, Vector2.One, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => Prototype2D.CreateQuad(scene, "x", Vector3.Zero, Vector2.Zero, generated));
        Assert.True(PrototypePalette.LightGray.R >= 0f);
        Assert.True(PrototypePalette.DefaultTextureSize > 0);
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

        public List<FakeTexture> Textures { get; } = [];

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

        public void SetCullFace(Engine.Graphics.CullFaceMode mode)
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

        public ITexture CreateTexture(TextureDescription description)
        {
            var texture = new FakeTexture(description);
            Textures.Add(texture);
            return texture;
        }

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

    private sealed class FakeTexture(TextureDescription description) : ITexture
    {
        public TextureDescription Description { get; } = description;

        public int Width => Description.Width;

        public int Height => Description.Height;

        public bool IsDisposed { get; private set; }

        public void Bind(int slot)
        {
        }

        public void UpdateRegion(int x, int y, int width, int height, ReadOnlyMemory<byte> pixels)
        {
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
