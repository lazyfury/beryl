using System.Numerics;
using Engine.Core;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Rendering;
using Engine.Scene;
using SceneType = Engine.Scene.Scene;

namespace Engine.Rendering.Tests;

public class Lighting2DTests
{
    [Fact]
    public void Components_ValidateInputsAndDefaults()
    {
        var light = new PointLight2D();
        Assert.True(light.Enabled);
        Assert.True(light.CastShadows);
        Assert.Equal(4f, light.Radius);
        Assert.Equal(1f, light.Intensity);
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Radius = 0f);
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Radius = float.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Intensity = -0.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Intensity = float.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Color = new Color(-1f, 0f, 0f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Color = new Color(0f, float.NaN, 0f, 1f));

        var occluder = new BoxOccluder2D();
        Assert.Equal(Vector2.One, occluder.Size);
        Assert.Equal(Vector2.Zero, occluder.Offset);
        Assert.Throws<ArgumentOutOfRangeException>(() => occluder.Size = new Vector2(0f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => occluder.Size = new Vector2(1f, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => occluder.Offset = new Vector2(float.PositiveInfinity, 0f));
    }

    [Fact]
    public void Render_CullsOffscreenLightsAndOccluders_AndCompositesWithMultiply()
    {
        var device = new LightingTestGraphicsDevice();
        using var renderer = new Renderer2D(device, new LightingTestLogger());
        using var lighting = new Lighting2DRenderer(device, maxLightmapDimension: 64);
        var scene = new SceneType("lighting");
        var camera = new Camera2D { OrthographicSize = 5f };

        var visibleLight = scene.CreateEntity("VisibleLight");
        visibleLight.AddComponent<PointLight2D>().Radius = 4f;

        var culledLight = scene.CreateEntity("CulledLight");
        culledLight.Transform.LocalPosition = new Vector3(50f, 0f, 0f);
        culledLight.AddComponent<PointLight2D>().Radius = 3f;

        var visibleOccluder = scene.CreateEntity("VisibleOccluder");
        visibleOccluder.Transform.LocalPosition = new Vector3(2f, 0f, 0f);
        visibleOccluder.AddComponent<BoxOccluder2D>().Size = new Vector2(1f, 1f);

        var culledOccluder = scene.CreateEntity("CulledOccluder");
        culledOccluder.Transform.LocalPosition = new Vector3(50f, 0f, 0f);
        culledOccluder.AddComponent<BoxOccluder2D>();

        renderer.Begin(camera);
        lighting.Render(renderer, scene, camera, 1f);
        renderer.End();

        var stats = lighting.Stats;
        Assert.Equal(1, stats.VisibleLightCount);
        Assert.Equal(1, stats.CulledLightCount);
        Assert.Equal(1, stats.VisibleOccluderCount);
        Assert.Equal(1, stats.CulledOccluderCount);
        Assert.True(stats.ShadowRayTests > 0);
        Assert.Equal(64, stats.LightmapWidth);
        Assert.Equal(64, stats.LightmapHeight);

        Assert.Contains(BlendMode.Multiply, device.BlendModes);
        Assert.Equal(BlendMode.Alpha, device.BlendModes[^1]);
        Assert.Contains(device.Textures, texture => texture.Description.Width == 64 && texture.Description.Height == 64 && texture.RegionUpdates.Count == 1);
    }

    [Fact]
    public void Render_CastsHardShadowBehindOccluder_AndDisablingShadowsRemovesIt()
    {
        var device = new LightingTestGraphicsDevice();
        using var renderer = new Renderer2D(device, new LightingTestLogger());
        using var lighting = new Lighting2DRenderer(device, maxLightmapDimension: 64)
        {
            AmbientColor = Color.FromBytes(20, 20, 20),
        };
        var scene = new SceneType("shadow");
        var camera = new Camera2D { OrthographicSize = 5f };

        var lightEntity = scene.CreateEntity("Light");
        var light = lightEntity.AddComponent<PointLight2D>();
        light.Color = Color.White;
        light.Radius = 7f;
        light.Intensity = 1f;

        var occluderEntity = scene.CreateEntity("Occluder");
        occluderEntity.Transform.LocalPosition = new Vector3(2f, 0f, 0f);
        occluderEntity.AddComponent<BoxOccluder2D>().Size = new Vector2(1f, 1f);

        renderer.Begin(camera);
        lighting.Render(renderer, scene, camera, 1f);
        renderer.End();

        // 64x64 lightmap over world bounds [-5,5]^2 (row 0 = world top).
        // (56,32) is at world ~(3.83, -0.08), directly behind the box from the light at origin.
        // (56,48) is at world ~(3.83, -2.58), unobstructed but still within radius.
        var shadowPixel = lighting.GetLightmapPixel(56, 32);
        var litPixel = lighting.GetLightmapPixel(56, 48);
        Assert.True(litPixel.R > 0.3f, $"Expected lit pixel, got {litPixel.R}.");
        Assert.True(shadowPixel.R < litPixel.R * 0.35f, $"Expected shadow darkness: shadow={shadowPixel.R}, lit={litPixel.R}.");

        // Disabling shadows on the light lets the formerly occluded pixel brighten.
        light.CastShadows = false;
        renderer.Begin(camera);
        lighting.Render(renderer, scene, camera, 1f);
        renderer.End();
        var unshadowedPixel = lighting.GetLightmapPixel(56, 32);
        Assert.True(unshadowedPixel.R > shadowPixel.R + 0.3f, $"Expected shadow removal: before={shadowPixel.R}, after={unshadowedPixel.R}.");
        Assert.Equal(0, lighting.Stats.ShadowRayTests);
    }

    [Fact]
    public void Render_ResizesLightmapForAspectRatio_AndValidatesState()
    {
        var device = new LightingTestGraphicsDevice();
        using var renderer = new Renderer2D(device, new LightingTestLogger());
        var lighting = new Lighting2DRenderer(device, maxLightmapDimension: 64);
        var scene = new SceneType("resize");
        var camera = new Camera2D { OrthographicSize = 5f };

        Assert.Throws<ArgumentNullException>(() => new Lighting2DRenderer(null!));
        Assert.Throws<InvalidOperationException>(() => new Lighting2DRenderer(new LightingTestGraphicsDevice { IsInitialized = false }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Lighting2DRenderer(device, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Lighting2DRenderer(device, 1025));
        Assert.Throws<InvalidOperationException>(() => lighting.GetLightmapPixel(0, 0));
        Assert.Throws<InvalidOperationException>(() => lighting.Render(renderer, scene, camera, 1f));

        renderer.Begin(camera);
        lighting.Render(renderer, scene, camera, 2f);
        renderer.End();
        Assert.Equal(64, lighting.Stats.LightmapWidth);
        Assert.Equal(32, lighting.Stats.LightmapHeight);
        Assert.Throws<ArgumentOutOfRangeException>(() => lighting.GetLightmapPixel(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => lighting.GetLightmapPixel(0, 32));

        renderer.Begin(camera);
        lighting.Render(renderer, scene, camera, 0.5f);
        renderer.End();
        Assert.Equal(32, lighting.Stats.LightmapWidth);
        Assert.Equal(64, lighting.Stats.LightmapHeight);

        lighting.Dispose();
        lighting.Dispose();
        Assert.Throws<ObjectDisposedException>(() => lighting.Render(renderer, scene, camera, 1f));
        Assert.Throws<ObjectDisposedException>(() => lighting.GetLightmapPixel(0, 0));
    }

    [Fact]
    public void PolygonOccluder2D_EditsPointsAndValidates()
    {
        var occluder = new PolygonOccluder2D();
        Assert.Equal(4, occluder.PointCount);
        Assert.Equal(1f, occluder.Area, 4);

        occluder.SetPoints([new Vector2(0f, 0f), new Vector2(2f, 0f), new Vector2(0f, 2f)]);
        Assert.Equal(3, occluder.PointCount);
        Assert.Equal(2f, occluder.Area, 4);

        occluder.SetPoint(2, new Vector2(0f, 4f));
        Assert.Equal(new Vector2(0f, 4f), occluder.Points[2]);
        Assert.Equal(4f, occluder.Area, 4);

        occluder.AddPoint(new Vector2(-2f, 4f));
        Assert.Equal(4, occluder.PointCount);
        Assert.Equal(8f, occluder.Area, 4);

        Assert.Throws<ArgumentOutOfRangeException>(() => occluder.SetPoint(99, Vector2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => occluder.RemovePoint(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => occluder.SetPoint(0, new Vector2(float.NaN, 0f)));

        var before = occluder.Points.ToArray();
        Assert.Throws<ArgumentException>(() => occluder.SetPoints([Vector2.Zero, Vector2.One]));
        Assert.Throws<ArgumentException>(() => occluder.SetPoints([Vector2.Zero, new Vector2(1f, 0f), new Vector2(2f, 0f)]));
        Assert.Equal(before, occluder.Points);

        occluder.RemovePoint(3);
        Assert.Equal(3, occluder.PointCount);
        Assert.Throws<InvalidOperationException>(() => occluder.RemovePoint(0));
    }

    [Fact]
    public void Render_CastsPolygonOccluderShadow_AndCullsPolygonOccluders()
    {
        var device = new LightingTestGraphicsDevice();
        using var renderer = new Renderer2D(device, new LightingTestLogger());
        using var lighting = new Lighting2DRenderer(device, maxLightmapDimension: 64)
        {
            AmbientColor = Color.FromBytes(20, 20, 20),
        };
        var scene = new SceneType("polygon-shadow");
        var camera = new Camera2D { OrthographicSize = 5f };

        var light = scene.CreateEntity("Light").AddComponent<PointLight2D>();
        light.Color = Color.White;
        light.Radius = 7f;
        light.Intensity = 1f;

        var polygonEntity = scene.CreateEntity("PolygonOccluder");
        polygonEntity.Transform.LocalPosition = new Vector3(2f, 0f, 0f);
        var polygon = polygonEntity.AddComponent<PolygonOccluder2D>();
        polygon.SetPoints(
        [
            new Vector2(-0.5f, -0.5f),
            new Vector2(0.5f, -0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(-0.5f, 0.5f),
        ]);

        var offscreenEntity = scene.CreateEntity("OffscreenPolygon");
        offscreenEntity.Transform.LocalPosition = new Vector3(50f, 0f, 0f);
        offscreenEntity.AddComponent<PolygonOccluder2D>();

        renderer.Begin(camera);
        lighting.Render(renderer, scene, camera, 1f);
        renderer.End();

        Assert.Equal(1, lighting.Stats.VisibleOccluderCount);
        Assert.Equal(1, lighting.Stats.CulledOccluderCount);
        Assert.True(lighting.Stats.ShadowRayTests > 0);
        var shadowPixel = lighting.GetLightmapPixel(56, 32);
        var litPixel = lighting.GetLightmapPixel(56, 48);
        Assert.True(litPixel.R > 0.3f);
        Assert.True(shadowPixel.R < litPixel.R * 0.35f);

        // Editing the polygon occluder points to a triangle that no longer covers the ray to (56,32)
        // lets that pixel become lit again.
        polygon.SetPoints(
        [
            new Vector2(2f, -0.2f),
            new Vector2(2.2f, 0.2f),
            new Vector2(2f, 0.2f),
        ]);
        renderer.Begin(camera);
        lighting.Render(renderer, scene, camera, 1f);
        renderer.End();
        var editedPixel = lighting.GetLightmapPixel(56, 32);
        Assert.True(editedPixel.R > shadowPixel.R + 0.2f);
    }

    [Fact]
    public void Render_OffscreenLightCastsShadowFromOccluderOutsideCameraBounds()
    {
        var device = new LightingTestGraphicsDevice();
        using var renderer = new Renderer2D(device, new LightingTestLogger());
        using var lighting = new Lighting2DRenderer(device, maxLightmapDimension: 64)
        {
            AmbientColor = Color.FromBytes(20, 20, 20),
        };
        var scene = new SceneType("offscreen-light-shadow");
        var camera = new Camera2D { OrthographicSize = 5f };

        // Light sits outside the camera bounds but its radius overlaps the visible area.
        var lightEntity = scene.CreateEntity("OffscreenLight");
        lightEntity.Transform.LocalPosition = new Vector3(8f, 0f, 0f);
        var light = lightEntity.AddComponent<PointLight2D>();
        light.Color = Color.White;
        light.Radius = 8f;
        light.Intensity = 1f;

        // Occluder sits between the offscreen light and visible pixels, outside camera bounds.
        var occluderEntity = scene.CreateEntity("OffscreenOccluder");
        occluderEntity.Transform.LocalPosition = new Vector3(6f, 0f, 0f);
        occluderEntity.AddComponent<BoxOccluder2D>().Size = new Vector2(1f, 1f);

        // This one is beyond both the camera and the light radius, so it is still culled.
        var farEntity = scene.CreateEntity("FarOccluder");
        farEntity.Transform.LocalPosition = new Vector3(50f, 0f, 0f);
        farEntity.AddComponent<BoxOccluder2D>();

        renderer.Begin(camera);
        lighting.Render(renderer, scene, camera, 1f);
        renderer.End();

        Assert.Equal(1, lighting.Stats.VisibleLightCount);
        Assert.Equal(0, lighting.Stats.CulledLightCount);
        Assert.Equal(1, lighting.Stats.VisibleOccluderCount);
        Assert.Equal(1, lighting.Stats.CulledOccluderCount);
        Assert.True(lighting.Stats.ShadowRayTests > 0);

        var shadowPixel = lighting.GetLightmapPixel(56, 32);
        var litPixel = lighting.GetLightmapPixel(56, 48);
        Assert.True(litPixel.R > 0.3f, $"Expected lit pixel, got {litPixel.R}.");
        Assert.True(shadowPixel.R < litPixel.R * 0.35f, $"Expected shadow darkness: shadow={shadowPixel.R}, lit={litPixel.R}.");
    }

    [Fact]
    public void Render_ClampsOverexposedLightToWhite()
    {
        var device = new LightingTestGraphicsDevice();
        using var renderer = new Renderer2D(device, new LightingTestLogger());
        using var lighting = new Lighting2DRenderer(device, maxLightmapDimension: 64)
        {
            AmbientColor = Color.FromBytes(10, 10, 10),
        };
        var scene = new SceneType("overexposed");
        var camera = new Camera2D { OrthographicSize = 5f };

        var light = scene.CreateEntity("BrightLight").AddComponent<PointLight2D>();
        light.Color = Color.White;
        light.Radius = 7f;
        light.Intensity = 1e9f;

        renderer.Begin(camera);
        lighting.Render(renderer, scene, camera, 1f);
        renderer.End();

        var centerPixel = lighting.GetLightmapPixel(32, 32);
        Assert.True(centerPixel.R > 0.99f, $"Expected clamped white, got {centerPixel.R}.");
        Assert.True(centerPixel.G > 0.99f, $"Expected clamped white, got {centerPixel.G}.");
        Assert.True(centerPixel.B > 0.99f, $"Expected clamped white, got {centerPixel.B}.");
    }

    [Fact]
    public void Render_RecoversAfterLightmapTextureCreationFailure()
    {
        var device = new LightingTestGraphicsDevice();
        using var renderer = new Renderer2D(device, new LightingTestLogger());
        using var lighting = new Lighting2DRenderer(device, maxLightmapDimension: 64);
        var scene = new SceneType("texture-failure");
        var camera = new Camera2D { OrthographicSize = 5f };

        renderer.Begin(camera);
        lighting.Render(renderer, scene, camera, 1f);
        renderer.End();

        var textureCount = device.Textures.Count;
        var originalTexture = device.Textures[^1];
        Assert.Equal(64, originalTexture.Description.Width);

        device.ThrowOnCreateTexture = true;
        renderer.Begin(camera);
        Assert.Throws<InvalidOperationException>(() => lighting.Render(renderer, scene, camera, 2f));
        renderer.End();

        // The previous lightmap texture and its state stay valid when reallocation fails.
        Assert.Equal(textureCount, device.Textures.Count);
        Assert.False(originalTexture.IsDisposed);

        device.ThrowOnCreateTexture = false;
        renderer.Begin(camera);
        lighting.Render(renderer, scene, camera, 2f);
        renderer.End();

        Assert.Equal(textureCount + 1, device.Textures.Count);
        Assert.True(originalTexture.IsDisposed);
        Assert.Equal(64, lighting.Stats.LightmapWidth);
        Assert.Equal(32, lighting.Stats.LightmapHeight);
    }
}

internal sealed class LightingTestLogger : ILogger
{
    public bool IsEnabled(LogLevel level) => false;

    public void Log(LogLevel level, string message, Exception? exception = null)
    {
    }
}

internal sealed class LightingTestGraphicsDevice : IGraphicsDevice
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

    public int FramebufferWidth { get; set; } = 800;

    public int FramebufferHeight { get; set; } = 600;

    public List<BlendMode> BlendModes { get; } = [];

    public List<int> DrawIndexCounts { get; } = [];

    public List<LightingTestTexture> Textures { get; } = [];

    public bool ThrowOnCreateTexture { get; set; }

    public void Initialize() => IsInitialized = true;

    public void SetBlendMode(BlendMode mode) => BlendModes.Add(mode);

    public void Clear(Color color)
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

    public void SetScissor(int x, int y, int width, int height)
    {
    }

    public void ResetScissor()
    {
    }

    public void Present()
    {
    }

    public IShader CreateShader(ShaderDescription description) => new LightingTestShader(description);

    public IBuffer CreateBuffer(BufferDescription description) => new LightingTestBuffer(description);

    public ITexture CreateTexture(TextureDescription description)
    {
        if (ThrowOnCreateTexture)
        {
            throw new InvalidOperationException("Simulated texture creation failure.");
        }

        var texture = new LightingTestTexture(description);
        Textures.Add(texture);
        return texture;
    }

    public IVertexArray CreateVertexArray(VertexArrayDescription description) => new LightingTestVertexArray();

    public void DrawIndexed(int indexCount) => DrawIndexCounts.Add(indexCount);

    public void Dispose()
    {
    }
}

internal sealed class LightingTestShader(ShaderDescription description) : IShader
{
    public ShaderDescription Description { get; } = description;

    public void Bind()
    {
    }

    public void SetUniform(string name, int value)
    {
    }

    public void SetUniform(string name, float value)
    {
    }

    public void SetUniform(string name, Vector2 value)
    {
    }

    public void SetUniform(string name, Vector3 value)
    {
    }

    public void SetUniform(string name, Matrix4x4 value)
    {
    }

    public void Dispose()
    {
    }
}

internal sealed class LightingTestBuffer(BufferDescription description) : IBuffer
{
    public BufferDescription Description { get; } = description;

    public int SizeInBytes => Description.SizeInBytes;

    public void UpdateData(ReadOnlySpan<byte> data)
    {
    }

    public void Dispose()
    {
    }
}

internal sealed class LightingTestTexture(TextureDescription description) : ITexture
{
    public TextureDescription Description { get; } = description;

    public int Width => Description.Width;

    public int Height => Description.Height;

    public List<(int X, int Y, int Width, int Height)> RegionUpdates { get; } = [];

    public bool IsDisposed { get; private set; }

    public void Bind(int slot)
    {
    }

    public void UpdateRegion(int x, int y, int width, int height, ReadOnlyMemory<byte> pixels)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        RegionUpdates.Add((x, y, width, height));
    }

    public void Dispose() => IsDisposed = true;
}

internal sealed class LightingTestVertexArray : IVertexArray
{
    public void Bind()
    {
    }

    public void Dispose()
    {
    }
}
