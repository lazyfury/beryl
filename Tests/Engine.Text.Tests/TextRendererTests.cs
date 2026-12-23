using System.Numerics;
using Engine.Core;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Rendering;
using Engine.Scene;
using Engine.Text;
using SceneType = Engine.Scene.Scene;

namespace Engine.Text.Tests;

public class TextRendererTests
{
    private static readonly string FontPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", "Lato-Regular.ttf");

    [Fact]
    public void DrawScreenLayout_UploadsGlyphsAndDrawsQuads()
    {
        var device = new FakeGraphicsDevice();
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var font = TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath));
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        var layout = TextLayoutEngine.Layout(font, "Hi", new TextLayoutOptions { FontSize = 24f, RasterScale = 2f });

        renderer.BeginScreen(800f, 600f);
        textRenderer.DrawScreenLayout(renderer, font, layout, new Vector2(10f, 20f), Color.White, 600f);
        renderer.End();

        Assert.Equal(layout.Glyphs.Count, renderer.Stats.QuadCount);
        Assert.Equal(1, renderer.Stats.DrawCallCount);
        Assert.NotEmpty(device.DrawIndexCounts);
        // One atlas page plus the renderer's 1x1 white texture.
        Assert.Equal(2, device.Textures.Count);
        var atlasTexture = device.Textures.Single(texture => texture.Description.Width == 1024);
        Assert.Equal(2, atlasTexture.RegionUpdates.Count);
        Assert.All(atlasTexture.RegionUpdates, update => Assert.True(update.Width > 0 && update.Height > 0));
    }

    [Fact]
    public void GlyphCache_ReusesAtlasRegionAcrossDraws()
    {
        var device = new FakeGraphicsDevice();
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var font = TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath));
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        var layout = TextLayoutEngine.Layout(font, "AA", new TextLayoutOptions { FontSize = 20f });

        renderer.BeginScreen(200f, 100f);
        textRenderer.DrawScreenLayout(renderer, font, layout, Vector2.Zero, Color.White, 100f);
        renderer.End();

        renderer.BeginScreen(200f, 100f);
        textRenderer.DrawScreenLayout(renderer, font, layout, Vector2.Zero, Color.White, 100f);
        renderer.End();

        var atlasTexture = device.Textures.Single(texture => texture.Description.Width == 1024);
        Assert.Single(atlasTexture.RegionUpdates);
        Assert.Equal(2, renderer.Stats.QuadCount);
    }

    [Fact]
    public void DrawWorldLabels_DrawsLabelsAndSkipsEmptyOrFontless()
    {
        var device = new FakeGraphicsDevice();
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var font = TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath));
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        var scene = new SceneType("labels");

        var labelEntity = scene.CreateEntity("Label");
        labelEntity.Transform.LocalPosition = new Vector3(2f, 3f, 0f);
        var label = labelEntity.AddComponent<TextLabel>();
        label.Font = font;
        label.Text = "Go";
        label.FontSize = 1f;

        var emptyEntity = scene.CreateEntity("Empty");
        var empty = emptyEntity.AddComponent<TextLabel>();
        empty.Font = font;
        empty.Text = string.Empty;

        var fontlessEntity = scene.CreateEntity("Fontless");
        fontlessEntity.AddComponent<TextLabel>().Text = "NoFont";

        var expectedGlyphs = TextLayoutEngine.Layout(font, "Go", new TextLayoutOptions
        {
            FontSize = 1f,
            RasterScale = 64f,
        }).Glyphs.Count;

        var camera = new Camera2D();
        renderer.Begin(camera);
        textRenderer.DrawWorldLabels(renderer, scene);
        renderer.End();

        Assert.Equal(expectedGlyphs, renderer.Stats.QuadCount);
        Assert.Equal(1, renderer.Stats.DrawCallCount);
    }

    [Fact]
    public void DrawWorldLabels_CachesLayoutsAndInvalidatesOnChanges()
    {
        var device = new FakeGraphicsDevice();
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var font = TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath));
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        var scene = new SceneType("labels");
        var entity = scene.CreateEntity("Label");
        var label = entity.AddComponent<TextLabel>();
        label.Font = font;
        label.Text = "Go";
        label.FontSize = 1f;
        var camera = new Camera2D();

        void Draw()
        {
            renderer.Begin(camera);
            textRenderer.DrawWorldLabels(renderer, scene);
            renderer.End();
        }

        Draw();
        Assert.Equal(new TextRendererStats(1, 0), textRenderer.LastWorldLayoutStats);

        Draw();
        Assert.Equal(new TextRendererStats(0, 1), textRenderer.LastWorldLayoutStats);

        // Non-layout property change keeps the cached layout.
        label.Color = Color.FromBytes(255, 200, 100);
        Draw();
        Assert.Equal(new TextRendererStats(0, 1), textRenderer.LastWorldLayoutStats);

        label.Text = "Go!";
        Draw();
        Assert.Equal(new TextRendererStats(1, 0), textRenderer.LastWorldLayoutStats);

        label.FontSize = 2f;
        Draw();
        Assert.Equal(new TextRendererStats(1, 0), textRenderer.LastWorldLayoutStats);

        label.PixelsPerUnit = 32f;
        Draw();
        Assert.Equal(new TextRendererStats(1, 0), textRenderer.LastWorldLayoutStats);

        label.HorizontalAlignment = TextHorizontalAlignment.Center;
        Draw();
        Assert.Equal(new TextRendererStats(1, 0), textRenderer.LastWorldLayoutStats);

        label.WordWrap = true;
        label.WrapWidth = 4f;
        Draw();
        Assert.Equal(new TextRendererStats(1, 0), textRenderer.LastWorldLayoutStats);

        Draw();
        Assert.Equal(new TextRendererStats(0, 1), textRenderer.LastWorldLayoutStats);
    }

    [Fact]
    public void Dispose_ReleasesAtlasTextures_AndRejectsFurtherDraws()
    {
        var device = new FakeGraphicsDevice();
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var font = TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath));
        var textRenderer = new TextRenderer(device, new FakeLogger());
        var layout = TextLayoutEngine.Layout(font, "A", new TextLayoutOptions { FontSize = 20f });

        renderer.BeginScreen(100f, 100f);
        textRenderer.DrawScreenLayout(renderer, font, layout, Vector2.Zero, Color.White, 100f);
        renderer.End();
        var atlasTexture = device.Textures.Single(texture => texture.Description.Width == 1024);

        textRenderer.Dispose();
        textRenderer.Dispose();

        Assert.True(atlasTexture.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() =>
        {
            renderer.BeginScreen(100f, 100f);
            try
            {
                textRenderer.DrawScreenLayout(renderer, font, layout, Vector2.Zero, Color.White, 100f);
            }
            finally
            {
                renderer.End();
            }
        });
    }

    [Fact]
    public void ManyLargeGlyphs_AllocateAdditionalAtlasPage()
    {
        var device = new FakeGraphicsDevice();
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var font = TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath));
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        var layout = TextLayoutEngine.Layout(
            font,
            "ABCDEFGHIJKLMNOPQRSTUVWXYZ",
            new TextLayoutOptions { FontSize = 96f, RasterScale = 4f });

        renderer.BeginScreen(8192f, 1024f);
        textRenderer.DrawScreenLayout(renderer, font, layout, Vector2.Zero, Color.White, 1024f);
        renderer.End();

        Assert.Equal(384, layout.RasterPixelSize);
        Assert.True(device.Textures.Count(texture => texture.Description.Width == 1024) >= 2);
        Assert.True(renderer.Stats.QuadCount >= 20);
    }

    [Fact]
    public void ReleaseFont_DisposesOnlyThatFontAtlas_AndAllowsReuse()
    {
        var device = new FakeGraphicsDevice();
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var fontA = TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath));
        using var fontB = TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath));
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        var layoutA = TextLayoutEngine.Layout(fontA, "A", new TextLayoutOptions { FontSize = 20f });
        var layoutB = TextLayoutEngine.Layout(fontB, "B", new TextLayoutOptions { FontSize = 20f });

        void Draw(FontFace font, TextLayoutResult layout)
        {
            renderer.BeginScreen(200f, 100f);
            textRenderer.DrawScreenLayout(renderer, font, layout, Vector2.Zero, Color.White, 100f);
            renderer.End();
        }

        Draw(fontA, layoutA);
        Draw(fontB, layoutB);
        var atlasTextures = device.Textures.Where(texture => texture.Description.Width == 1024).ToList();
        Assert.Equal(2, atlasTextures.Count);

        Assert.True(textRenderer.ReleaseFont(fontA));
        Assert.False(textRenderer.ReleaseFont(fontA));
        Assert.True(atlasTextures[0].IsDisposed);
        Assert.False(atlasTextures[1].IsDisposed);

        Draw(fontA, layoutA);
        Assert.Equal(3, device.Textures.Count(texture => texture.Description.Width == 1024));
        var newAtlas = device.Textures.Last(texture => texture.Description.Width == 1024);
        Assert.False(newAtlas.IsDisposed);
    }

    [Fact]
    public void PurgeDisposedFonts_ReleasesOnlyDisposedAtlases_AndWorldDrawPurgesAutomatically()
    {
        var device = new FakeGraphicsDevice();
        using var renderer = new Renderer2D(device, new FakeLogger());
        using var fontA = TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath));
        using var fontB = TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath));
        using var textRenderer = new TextRenderer(device, new FakeLogger());
        var layoutA = TextLayoutEngine.Layout(fontA, "A", new TextLayoutOptions { FontSize = 20f });
        var layoutB = TextLayoutEngine.Layout(fontB, "B", new TextLayoutOptions { FontSize = 20f });

        renderer.BeginScreen(200f, 100f);
        textRenderer.DrawScreenLayout(renderer, fontA, layoutA, Vector2.Zero, Color.White, 100f);
        textRenderer.DrawScreenLayout(renderer, fontB, layoutB, Vector2.Zero, Color.White, 100f);
        renderer.End();

        var atlases = device.Textures.Where(texture => texture.Description.Width == 1024).ToList();
        Assert.Equal(2, atlases.Count);

        fontA.Dispose();
        Assert.Equal(1, textRenderer.PurgeDisposedFonts());
        Assert.Equal(0, textRenderer.PurgeDisposedFonts());
        Assert.True(atlases[0].IsDisposed);
        Assert.False(atlases[1].IsDisposed);

        // World label drawing purges atlases of disposed fonts automatically.
        var fontC = TrueTypeFontLoader.LoadFromMemory(File.ReadAllBytes(FontPath));
        using var holder = fontC;
        var scene = new SceneType("labels");
        var label = scene.CreateEntity("Label").AddComponent<TextLabel>();
        label.Font = fontC;
        label.Text = "C";
        label.FontSize = 1f;
        var camera = new Camera2D();

        renderer.Begin(camera);
        textRenderer.DrawWorldLabels(renderer, scene);
        renderer.End();

        label.Font = null;
        fontC.Dispose();
        renderer.Begin(camera);
        textRenderer.DrawWorldLabels(renderer, scene);
        renderer.End();

        var fontCAtlas = device.Textures.Last(texture => texture.Description.Width == 1024);
        Assert.True(fontCAtlas.IsDisposed);
    }

    [Fact]
    public void Constructor_RequiresInitializedDevice()
    {
        var uninitialized = new FakeGraphicsDevice { IsInitialized = false };
        Assert.Throws<InvalidOperationException>(() => new TextRenderer(uninitialized, new FakeLogger()));
        Assert.Throws<ArgumentNullException>(() => new TextRenderer(new FakeGraphicsDevice(), null!));
    }

    private sealed class FakeLogger : ILogger
    {
        public bool IsEnabled(LogLevel level) => false;

        public void Log(LogLevel level, string message, Exception? exception = null)
        {
        }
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

        public int FramebufferWidth { get; set; } = 1280;

        public int FramebufferHeight { get; set; } = 720;

        public List<int> DrawIndexCounts { get; } = [];

        public List<FakeShader> Shaders { get; } = [];

        public List<FakeBuffer> Buffers { get; } = [];

        public List<FakeTexture> Textures { get; } = [];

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

        public IShader CreateShader(ShaderDescription description)
        {
            var shader = new FakeShader(description);
            Shaders.Add(shader);
            return shader;
        }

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

        public void DrawIndexed(int indexCount) => DrawIndexCounts.Add(indexCount);

        public void Dispose()
        {
        }
    }

    private sealed class FakeShader(ShaderDescription description) : IShader
    {
        public ShaderDescription Description { get; } = description;

        public List<(string Name, object Value)> Uniforms { get; } = [];

        public bool IsDisposed { get; private set; }

        public void Bind()
        {
        }

        public void SetUniform(string name, int value) => Uniforms.Add((name, value));

        public void SetUniform(string name, float value) => Uniforms.Add((name, value));
        public void SetUniform(string name, Vector2 value) => Uniforms.Add((name, value));

        public void SetUniform(string name, Vector3 value) => Uniforms.Add((name, value));

        public void SetUniform(string name, Matrix4x4 value) => Uniforms.Add((name, value));

        public void Dispose() => IsDisposed = true;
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

        public List<(int X, int Y, int Width, int Height, int Length)> RegionUpdates { get; } = [];

        public bool IsDisposed { get; private set; }

        public void Bind(int slot)
        {
        }

        public void UpdateRegion(int x, int y, int width, int height, ReadOnlyMemory<byte> pixels)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            Assert.Equal(width * height * 4, pixels.Length);
            RegionUpdates.Add((x, y, width, height, pixels.Length));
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
