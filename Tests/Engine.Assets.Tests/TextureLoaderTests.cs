using Engine.Assets;
using Engine.Core;
using Engine.Graphics;

namespace Engine.Assets.Tests;

public class TextureLoaderTests
{
    // A 2x2 PNG: row 0 = red, green; row 1 = blue, white (RGBA8).
    private const string TinyPngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAYAAABytg0kAAAAEklEQVR42mP4z8DwHwyBNBgAAEnICfcD2WTxAAAAAElFTkSuQmCC";

    [Fact]
    public void Constructor_RejectsNullAndUninitializedDevice()
    {
        Assert.Throws<ArgumentNullException>(() => new TextureLoader(null!));

        var uninitialized = new FakeGraphicsDevice { IsInitialized = false };
        Assert.Throws<InvalidOperationException>(() => new TextureLoader(uninitialized));
    }

    [Fact]
    public void Load_DecodesImageAndCreatesTextureWithRequestedFilter()
    {
        var path = WriteTinyPng();
        try
        {
            var device = new FakeGraphicsDevice();
            var loader = new TextureLoader(device, TextureFilter.Nearest);

            using var asset = loader.Load(path);

            Assert.Equal(2, asset.Width);
            Assert.Equal(2, asset.Height);
            Assert.Single(device.CreatedTextures);
            var description = device.CreatedTextures[0].Description;
            Assert.Equal(2, description.Width);
            Assert.Equal(2, description.Height);
            Assert.Equal(16, description.Pixels.Length);
            Assert.Equal(TextureFilter.Nearest, description.Filter);
            Assert.Equal(TextureFormat.Rgba8, description.Format);

            var texture = device.CreatedTextures[0];
            asset.Dispose();
            asset.Dispose();
            Assert.Equal(1, texture.DisposeCount);
            Assert.True(asset.IsDisposed);
            Assert.Throws<ObjectDisposedException>(() => asset.Texture);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_MissingFile_ThrowsAssetLoadException_WithoutCreatingTexture()
    {
        var device = new FakeGraphicsDevice();
        var loader = new TextureLoader(device);

        Assert.Throws<AssetLoadException>(() => loader.Load(Path.Combine(Root(), "missing.png")));
        Assert.Empty(device.CreatedTextures);
    }

    [Fact]
    public void Load_ArgumentsAreValidated()
    {
        var loader = new TextureLoader(new FakeGraphicsDevice());

        Assert.Throws<ArgumentException>(() => loader.Load(string.Empty));
    }

    [Fact]
    public void AssetManagerWithTextureLoader_LoadsOnce_AndDisposesOnLastHandle()
    {
        var root = Root();
        Directory.CreateDirectory(Path.Combine(root, "Textures"));
        var imagePath = Path.Combine(root, "Textures", "tiny.png");
        File.WriteAllBytes(imagePath, Convert.FromBase64String(TinyPngBase64));

        try
        {
            var device = new FakeGraphicsDevice();
            var manager = new AssetManager(root);
            manager.RegisterLoader(new TextureLoader(device));

            var first = manager.Load<TextureAsset>("Textures\\tiny.png");
            var second = manager.Load<TextureAsset>("Textures/tiny.png");

            Assert.Same(first.Asset, second.Asset);
            Assert.Single(device.CreatedTextures);
            var texture = device.CreatedTextures[0];

            first.Dispose();
            Assert.Equal(0, texture.DisposeCount);
            Assert.Equal(1, manager.LoadedAssetCount);

            second.Dispose();
            Assert.Equal(1, texture.DisposeCount);
            Assert.Equal(0, manager.LoadedAssetCount);

            manager.Dispose();
            Assert.Equal(1, texture.DisposeCount);
        }
        finally
        {
            File.Delete(imagePath);
            Directory.Delete(Path.Combine(root, "Textures"));
        }
    }

    private static string Root()
    {
        var root = Path.Combine(Path.GetTempPath(), "mygameengine-texture-tests");
        Directory.CreateDirectory(root);
        return root;
    }

    private static string WriteTinyPng()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.png");
        File.WriteAllBytes(path, Convert.FromBase64String(TinyPngBase64));
        return path;
    }

    private sealed class FakeTexture : ITexture
    {
        public FakeTexture(TextureDescription description)
        {
            Description = description;
        }

        public TextureDescription Description { get; }

        public int Width => Description.Width;

        public int Height => Description.Height;

        public int DisposeCount { get; private set; }

        public void Bind(int slot)
        {
        }

        public void UpdateRegion(int x, int y, int width, int height, ReadOnlyMemory<byte> pixels)
        {
        }

        public void Dispose() => DisposeCount++;
    }

    private sealed class FakeGraphicsDevice : IGraphicsDevice
    {
        public bool IsInitialized { get; set; } = true;

        public GraphicsDeviceInfo Info => new()
        {
            Backend = "Fake",
            ApiVersion = new Version(1, 0),
            VersionString = "Fake 1.0",
            Vendor = "Test",
            Renderer = "Test",
            ShadingLanguageVersion = "100",
        };

        public int FramebufferWidth => 1;

        public int FramebufferHeight => 1;

        public List<FakeTexture> CreatedTextures { get; } = new();

        public void Initialize()
        {
        }

        public void Clear(Engine.Mathematics.Color color)
        {
        }

        public void Present()
        {
        }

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

        public IShader CreateShader(ShaderDescription description) => throw new NotSupportedException();

        public IBuffer CreateBuffer(BufferDescription description) => throw new NotSupportedException();

        public ITexture CreateTexture(TextureDescription description)
        {
            var texture = new FakeTexture(description);
            CreatedTextures.Add(texture);
            return texture;
        }

        public IVertexArray CreateVertexArray(VertexArrayDescription description) => throw new NotSupportedException();

        public void DrawIndexed(int indexCount)
        {
        }

        public void Dispose()
        {
        }
    }
}
