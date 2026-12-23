using Engine.Graphics;

namespace Engine.Assets.Tests;

public class SpriteAtlasTests
{
    private static ImageData Solid(int width, int height, byte r, byte g, byte b, byte a = 255)
    {
        var pixels = new byte[width * height * 4];
        for (var i = 0; i < width * height; i++)
        {
            pixels[i * 4] = r;
            pixels[i * 4 + 1] = g;
            pixels[i * 4 + 2] = b;
            pixels[i * 4 + 3] = a;
        }

        return new ImageData(width, height, pixels);
    }

    [Fact]
    public void ConstructorAndAdd_ValidateArguments()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpriteAtlasBuilder(maxWidth: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpriteAtlasBuilder(maxHeight: 4097));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpriteAtlasBuilder(padding: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpriteAtlasBuilder(padding: 4097));

        var hugePaddingBuilder = new SpriteAtlasBuilder(4096, 4096, padding: 4096);
        hugePaddingBuilder.Add("a", Solid(1, 1, 1, 2, 3));
        Assert.Throws<InvalidOperationException>(() => hugePaddingBuilder.Build(new FakeGraphicsDevice()));

        var builder = new SpriteAtlasBuilder(16, 16, padding: 1);
        Assert.Equal(16, builder.MaxWidth);
        Assert.Equal(16, builder.MaxHeight);
        Assert.Equal(1, builder.Padding);
        Assert.Equal(TextureFilter.Linear, builder.Filter);
        Assert.Equal(TextureWrap.ClampToEdge, builder.Wrap);
        Assert.Equal(0, builder.Count);

        var image = Solid(4, 4, 10, 20, 30);
        Assert.ThrowsAny<ArgumentException>(() => builder.Add(null!, image));
        Assert.ThrowsAny<ArgumentException>(() => builder.Add("", image));
        Assert.Throws<ArgumentNullException>(() => builder.Add("a", (ImageData)null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Add("a", image, -1, 0, 2, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Add("a", image, 0, -1, 2, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Add("a", image, 0, 0, 0, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Add("a", image, 0, 0, 2, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Add("a", image, 3, 0, 2, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Add("a", image, 0, 3, 2, 2));

        builder.Add("a", image);
        Assert.Equal(1, builder.Count);
        Assert.Throws<ArgumentException>(() => builder.Add("a", image));
    }

    [Fact]
    public void Build_ValidatesDeviceAndEntries()
    {
        var builder = new SpriteAtlasBuilder();
        var device = new FakeGraphicsDevice();

        Assert.Throws<ArgumentNullException>(() => builder.Build(null!));
        Assert.Throws<InvalidOperationException>(() => builder.Build(device));
        Assert.Empty(device.Textures);

        builder.Add("a", Solid(2, 2, 255, 0, 0));
        Assert.Throws<InvalidOperationException>(() => builder.Build(new FakeGraphicsDevice { IsInitialized = false }));
        Assert.Empty(device.Textures);
    }

    [Fact]
    public void Build_PacksWithPaddingExtrusionAndReportsRegionsAndTextureSettings()
    {
        var builder = new SpriteAtlasBuilder(16, 16, padding: 1, TextureFilter.Nearest, TextureWrap.Repeat);
        var imageA = new ImageData(2, 2, new byte[]
        {
            255, 0, 0, 255, 0, 255, 0, 255,
            0, 0, 255, 255, 255, 255, 255, 255,
        });
        var imageB = new ImageData(3, 1, new byte[]
        {
            255, 255, 0, 255, 255, 0, 255, 255, 0, 255, 255, 255,
        });

        builder.Add("A", imageA);
        builder.Add("B", imageB);
        var device = new FakeGraphicsDevice();
        using var atlas = builder.Build(device);

        // A outer = 4x4 at (0,0); B outer = 5x3 at (4,0); trimmed atlas = 9x4.
        Assert.Equal(9, atlas.Width);
        Assert.Equal(4, atlas.Height);
        Assert.Equal(2, atlas.Count);
        Assert.Equal(new TextureRegion(1, 1, 2, 2), atlas.GetRegion("A"));
        Assert.Equal(new TextureRegion(5, 1, 3, 1), atlas.GetRegion("B"));
        Assert.True(atlas.TryGetRegion("A", out var regionA));
        Assert.Equal(new TextureRegion(1, 1, 2, 2), regionA);
        Assert.False(atlas.TryGetRegion("Missing", out _));
        Assert.Throws<KeyNotFoundException>(() => atlas.GetRegion("Missing"));
        Assert.ThrowsAny<ArgumentException>(() => atlas.GetRegion(""));

        var texture = Assert.Single(device.Textures);
        Assert.Equal(9, texture.Description.Width);
        Assert.Equal(4, texture.Description.Height);
        Assert.Equal(TextureFilter.Nearest, texture.Description.Filter);
        Assert.Equal(TextureWrap.Repeat, texture.Description.Wrap);
        var pixels = texture.Description.Pixels.ToArray();

        // Actual region pixels match the sources.
        Assert.Equal([255, 0, 0, 255], ReadPixel(pixels, 9, 1, 1));
        Assert.Equal([0, 255, 0, 255], ReadPixel(pixels, 9, 2, 1));
        Assert.Equal([0, 0, 255, 255], ReadPixel(pixels, 9, 1, 2));
        Assert.Equal([255, 255, 255, 255], ReadPixel(pixels, 9, 2, 2));
        Assert.Equal([255, 255, 0, 255], ReadPixel(pixels, 9, 5, 1));
        Assert.Equal([255, 0, 255, 255], ReadPixel(pixels, 9, 6, 1));
        Assert.Equal([0, 255, 255, 255], ReadPixel(pixels, 9, 7, 1));

        // Edge extrusion fills the padding around A with clamped edge pixels.
        Assert.Equal([255, 0, 0, 255], ReadPixel(pixels, 9, 0, 0));
        Assert.Equal([0, 255, 0, 255], ReadPixel(pixels, 9, 3, 1));
        Assert.Equal([0, 0, 255, 255], ReadPixel(pixels, 9, 0, 2));
        Assert.Equal([255, 255, 255, 255], ReadPixel(pixels, 9, 2, 3));

        // B's left padding samples B's left edge; unused area remains transparent.
        Assert.Equal([255, 255, 0, 255], ReadPixel(pixels, 9, 4, 1));
        Assert.Equal([0, 255, 255, 255], ReadPixel(pixels, 9, 8, 1));
        Assert.Equal([0, 0, 0, 0], ReadPixel(pixels, 9, 8, 3));
    }

    [Fact]
    public void Build_WrapsToNextShelf_IsDeterministic_AndDisposesOwnedTexture()
    {
        var builder = new SpriteAtlasBuilder(8, 8, padding: 0, TextureFilter.Nearest);
        builder.Add("A", Solid(4, 4, 255, 0, 0));
        builder.Add("B", Solid(4, 4, 0, 255, 0));
        builder.Add("C", Solid(4, 4, 0, 0, 255));

        var device = new FakeGraphicsDevice();
        var first = builder.Build(device);
        var second = builder.Build(device);

        Assert.Equal(new TextureRegion(0, 0, 4, 4), first.GetRegion("A"));
        Assert.Equal(new TextureRegion(4, 0, 4, 4), first.GetRegion("B"));
        Assert.Equal(new TextureRegion(0, 4, 4, 4), first.GetRegion("C"));
        Assert.Equal(8, first.Width);
        Assert.Equal(8, first.Height);
        Assert.Equal(first.Regions, second.Regions);
        Assert.Equal(device.Textures[0].Description.Pixels.ToArray(), device.Textures[1].Description.Pixels.ToArray());

        first.Dispose();
        first.Dispose();
        Assert.True(first.IsDisposed);
        Assert.True(device.Textures[0].IsDisposed);
        Assert.False(device.Textures[1].IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => first.Texture);
        Assert.Throws<ObjectDisposedException>(() => first.TextureAsset);
        Assert.Equal(new TextureRegion(0, 0, 4, 4), first.GetRegion("A"));

        second.Dispose();
        Assert.True(device.Textures[1].IsDisposed);
    }

    [Fact]
    public void AddRegion_ExtractsSubImage()
    {
        // 4x4 source with unique channel values per pixel coordinate: r=x*10, g=y*10, b=7.
        var pixels = new byte[4 * 4 * 4];
        for (var y = 0; y < 4; y++)
        {
            for (var x = 0; x < 4; x++)
            {
                var i = ((y * 4) + x) * 4;
                pixels[i] = (byte)(x * 10);
                pixels[i + 1] = (byte)(y * 10);
                pixels[i + 2] = 7;
                pixels[i + 3] = 255;
            }
        }

        var source = new ImageData(4, 4, pixels);
        var original = source.RgbaPixels.ToArray();
        var builder = new SpriteAtlasBuilder(16, 16, padding: 0, TextureFilter.Nearest);
        builder.Add("Sub", source, 1, 2, 2, 1);

        var device = new FakeGraphicsDevice();
        using var atlas = builder.Build(device);

        Assert.Equal(2, atlas.Width);
        Assert.Equal(1, atlas.Height);
        Assert.Equal(new TextureRegion(0, 0, 2, 1), atlas.GetRegion("Sub"));
        var atlasPixels = device.Textures[0].Description.Pixels.ToArray();
        Assert.Equal([10, 20, 7, 255], ReadPixel(atlasPixels, 2, 0, 0));
        Assert.Equal([20, 20, 7, 255], ReadPixel(atlasPixels, 2, 1, 0));
        Assert.Equal(original, source.RgbaPixels.ToArray());
    }

    [Fact]
    public void Build_CapacityExceeded_ThrowsWithoutCreatingTexture()
    {
        var device = new FakeGraphicsDevice();
        var tooBig = new SpriteAtlasBuilder(4, 4, padding: 0);
        tooBig.Add("Big", Solid(5, 5, 1, 2, 3));
        Assert.Throws<InvalidOperationException>(() => tooBig.Build(device));

        var wrapsOverflow = new SpriteAtlasBuilder(4, 4, padding: 0);
        wrapsOverflow.Add("A", Solid(3, 3, 1, 2, 3));
        wrapsOverflow.Add("B", Solid(3, 3, 4, 5, 6));
        Assert.Throws<InvalidOperationException>(() => wrapsOverflow.Build(device));

        var paddedOverflow = new SpriteAtlasBuilder(4, 4, padding: 1);
        paddedOverflow.Add("A", Solid(2, 2, 1, 2, 3)); // outer 4x4 fits exactly, second wraps out
        paddedOverflow.Add("B", Solid(1, 1, 4, 5, 6));
        Assert.Throws<InvalidOperationException>(() => paddedOverflow.Build(device));

        Assert.Empty(device.Textures);
    }

    private static byte[] ReadPixel(byte[] pixels, int width, int x, int y)
    {
        var i = ((y * width) + x) * 4;
        return [pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]];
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

        public void Clear(Engine.Mathematics.Color color)
        {
        }

        public void Present()
        {
        }

        public IShader CreateShader(ShaderDescription description) => throw new NotSupportedException();

        public IBuffer CreateBuffer(BufferDescription description) => throw new NotSupportedException();

        public ITexture CreateTexture(TextureDescription description)
        {
            var texture = new FakeTexture(description);
            Textures.Add(texture);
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
