using System.Numerics;
using Engine.Assets;
using Engine.Audio;
using Engine.Core;
using Engine.Graphics;
using Engine.Input;
using Engine.Mathematics;
using Engine.Procedural.Textures;
using Engine.Rendering;
using Engine.Scene;
using Engine.Text;
using Engine.UI;

namespace Sandbox.Game.Demos;

/// <summary>
/// Phase 16 2D lighting demo: CPU-baked lightmap composite with ambient darkness, colored point lights,
/// hard shadows from <see cref="BoxOccluder2D"/> boxes and camera/light/occluder culling. Orbiting
/// lights and a cursor light move over a checker floor with occluder crates/pillars.
/// </summary>
internal sealed class LightingDemo : IDemo
{
    private readonly List<TextureAsset> _textures = [];
    private readonly List<LightMotion> _lights = [];
    private readonly List<RotatingPolygon> _rotatingPolygons = [];
    private ILogger? _logger;
    private TextRenderer? _textRenderer;
    private UISystem? _ui;
    private AssetHandle<FontFace>? _fontHandle;
    private Lighting2DRenderer? _lighting;
    private Entity? _cursorLightEntity;
    private Vector2 _viewportSize = new(800f, 600f);
    private float _frameAccumulator;
    private int _frameSamples;

    public string Name => "lighting";

    public string Controls => "2D lighting demo: WASD/arrows pan, wheel zoom; cursor casts a shadow-casting light; stats logged every 30 frames; Escape quit.";

    public Scene Scene { get; } = new("LightingDemo");

    public Camera2D Camera { get; } = new() { Position = Vector2.Zero, OrthographicSize = 6f };

    public bool EnableFreeCamera => true;

    public void Initialize(AssetManager assets, IAudioDevice? audioDevice, IGraphicsDevice device, ILogger logger)
    {
        _logger = logger;

        var floorTexture = ProceduralTextures.CreateTexture(device, ProceduralTextureKind.Checker, new ProceduralTextureOptions
        {
            Width = 256,
            Height = 256,
            CellSize = 32,
            PrimaryColor = Color.FromBytes(96, 110, 142),
            SecondaryColor = Color.FromBytes(116, 132, 164),
            Filter = TextureFilter.Nearest,
        });
        _textures.Add(floorTexture);

        var orbTexture = ProceduralTextures.CreateTexture(device, ProceduralTextureKind.MarkerCircle, new ProceduralTextureOptions
        {
            Width = 128,
            Height = 128,
            LineWidth = 8,
            PrimaryColor = Color.FromBytes(225, 232, 245),
            AccentColor = Color.FromBytes(255, 190, 80),
            Filter = TextureFilter.Linear,
        });
        _textures.Add(orbTexture);

        var floor = Scene.CreateEntity("Floor");
        var floorSprite = floor.AddComponent<SpriteRenderer>();
        floorSprite.Texture = floorTexture.Texture;
        floorSprite.Size = new Vector2(20f, 12f);
        floorSprite.SortingOrder = 0;

        var crates = new (string Name, Vector3 Position, Vector2 Size, Color Color)[]
        {
            ("CrateA", new(-6f, -2.8f, 0f), new(1.8f, 1.8f), Color.FromBytes(188, 126, 86)),
            ("CrateB", new(-4.1f, -2.8f, 0f), new(1.6f, 1.6f), Color.FromBytes(162, 108, 74)),
            ("CrateC", new(-5.1f, -1.1f, 0f), new(1.5f, 1.5f), Color.FromBytes(205, 142, 96)),
            ("CrateD", new(4.2f, -2.6f, 0f), new(1.7f, 1.7f), Color.FromBytes(118, 152, 198)),
            ("PillarA", new(-2.4f, 1.1f, 0f), new(0.8f, 2.6f), Color.FromBytes(150, 170, 200)),
            ("PillarB", new(1.7f, 2.4f, 0f), new(2.2f, 1.1f), Color.FromBytes(132, 182, 150)),
            ("CrateG", new(-1.2f, -3.4f, 0f), new(1.4f, 1.0f), Color.FromBytes(194, 168, 112)),
        };

        foreach (var (name, position, size, color) in crates)
        {
            AddObstacleBox(name, position, size, color);
        }

        var orbs = new (string Name, Vector3 Position)[]
        {
            ("OrbA", new(-7.2f, 2.6f, 0f)),
            ("OrbB", new(6.8f, 2.8f, 0f)),
            ("OrbC", new(0f, 0f, 0f)),
            ("OrbD", new(2.8f, -1.3f, 0f)),
        };

        foreach (var (name, position) in orbs)
        {
            var orb = Scene.CreateEntity(name);
            orb.Transform.LocalPosition = position;
            var sprite = orb.AddComponent<SpriteRenderer>();
            sprite.Texture = orbTexture.Texture;
            sprite.Size = new Vector2(1.5f, 1.5f);
            sprite.SortingOrder = 2;
            var occluder = orb.AddComponent<BoxOccluder2D>();
            occluder.Size = new Vector2(1.1f, 1.1f);
        }

        // Concave polygon occluder (arrow/chevron) and a regular pentagon occluder; both rotate
        // slowly so their polygon-shaped hard shadows sweep across the scene.
        AddPolygonObstacle(
            device,
            "ArrowRock",
            new Vector3(1.1f, -2.7f, 0f),
            [
                new Vector2(0f, 1.2f),
                new Vector2(1.05f, 0.25f),
                new Vector2(0.38f, 0.25f),
                new Vector2(0.38f, -1.15f),
                new Vector2(-0.38f, -1.15f),
                new Vector2(-0.38f, 0.25f),
                new Vector2(-1.05f, 0.25f),
            ],
            Color.FromBytes(202, 180, 142),
            rotationSpeedDegrees: -18f);
        AddPolygonObstacle(
            device,
            "PentagonRock",
            new Vector3(-7.4f, 0.6f, 0f),
            CreateRegularPolygon(5, 1.05f),
            Color.FromBytes(158, 168, 200),
            rotationSpeedDegrees: 14f);

        _lighting = new Lighting2DRenderer(device, maxLightmapDimension: 256)
        {
            AmbientColor = Color.FromBytes(92, 104, 136),
        };

        AddLight(
            "WarmLight",
            new Vector2(-5f, -1.6f),
            Color.FromBytes(255, 150, 70),
            radius: 5.2f,
            intensity: 1.25f,
            orbitRadius: 0.6f,
            orbitSpeed: 0.7f,
            phase: 0f,
            flickerAmplitude: 0.3f,
            flickerSpeed: 6f);
        AddLight(
            "CyanLight",
            new Vector2(3.2f, 1.3f),
            Color.FromBytes(70, 190, 255),
            radius: 4.8f,
            intensity: 1.1f,
            orbitRadius: 2.4f,
            orbitSpeed: 0.9f,
            phase: 1.7f,
            flickerAmplitude: 0f,
            flickerSpeed: 0f);
        AddLight(
            "MagentaLight",
            new Vector2(-1.5f, 2.4f),
            Color.FromBytes(255, 85, 180),
            radius: 4.5f,
            intensity: 1.0f,
            orbitRadius: 1.9f,
            orbitSpeed: 1.2f,
            phase: 3.4f,
            flickerAmplitude: 0.15f,
            flickerSpeed: 4.3f);

        _cursorLightEntity = Scene.CreateEntity("CursorLight");
        var cursorLight = _cursorLightEntity.AddComponent<PointLight2D>();
        cursorLight.Color = Color.FromBytes(255, 238, 205);
        cursorLight.Radius = 3.6f;
        cursorLight.Intensity = 0.8f;
        cursorLight.CastShadows = true;

        _fontHandle = assets.Load<FontFace>("Assets/Fonts/Lato-Regular.ttf");
        _textRenderer = new TextRenderer(device, logger);
        _ui = new UISystem(device, _textRenderer, logger);
        BuildHud(_fontHandle.Asset);

        logger.LogInformation(
            $"Lighting demo ready: {Scene.EntityCount} entities, {_lights.Count} moving lights + cursor light, " +
            $"{crates.Length + orbs.Length} box + 2 polygon occluders, lightmap max 256px (CPU bake + multiply composite).");
    }

    public void OnFixedUpdate(float fixedDeltaSeconds)
    {
    }

    public void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize)
    {
        _viewportSize = viewportSize;

        for (var index = 0; index < _lights.Count; index++)
        {
            var light = _lights[index];
            var angle = (totalSeconds * light.OrbitSpeed) + light.Phase;
            var position = light.BasePosition + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * light.OrbitRadius);
            light.Entity.Transform.LocalPosition = new Vector3(position.X, position.Y, 0f);

            if (light.FlickerAmplitude > 0f)
            {
                light.Light.Radius =
                    light.BaseRadius + (MathF.Sin((totalSeconds * light.FlickerSpeed) + light.Phase) * light.FlickerAmplitude);
            }
        }

        if (_cursorLightEntity is not null)
        {
            var mouseWorld = Camera.ScreenToWorld(input.MousePosition, viewportSize);
            _cursorLightEntity.Transform.LocalPosition = new Vector3(mouseWorld.X, mouseWorld.Y, 0f);
        }

        for (var index = 0; index < _rotatingPolygons.Count; index++)
        {
            var rotating = _rotatingPolygons[index];
            var angle = totalSeconds * rotating.SpeedRadians;
            rotating.Entity.Transform.LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle);
        }

        _frameAccumulator += deltaSeconds;
        _frameSamples++;

        if (_frameSamples >= 30)
        {
            var averageSeconds = _frameAccumulator / _frameSamples;
            var stats = _lighting?.Stats ?? default;
            _logger?.LogInformation(
                $"Lighting stats: lights={stats.VisibleLightCount} (culled={stats.CulledLightCount}), " +
                $"occluders={stats.VisibleOccluderCount} (culled={stats.CulledOccluderCount}), " +
                $"shadowRayTests={stats.ShadowRayTests}, lightmap={stats.LightmapWidth}x{stats.LightmapHeight}, " +
                $"avgFrame={averageSeconds * 1000f:0.00} ms.");
            _frameAccumulator = 0f;
            _frameSamples = 0;
        }
    }

    public void OnRender3D()
    {
    }

    public void OnRenderWorld(Renderer2D renderer)
    {
        if (_lighting is not null && _viewportSize.X > 0f && _viewportSize.Y > 0f)
        {
            _lighting.Render(renderer, Scene, Camera, _viewportSize.X / _viewportSize.Y);
        }
    }

    public void OnRenderScreen(Renderer2D renderer, Vector2 viewportSize)
    {
        _ui?.Draw(renderer, viewportSize);
    }

    public void OnRenderComplete(Renderer2DStats stats)
    {
    }

    public void Dispose()
    {
        _ui?.Dispose();
        _ui = null;
        _textRenderer?.Dispose();
        _textRenderer = null;
        _lighting?.Dispose();
        _lighting = null;
        _fontHandle?.Dispose();
        _fontHandle = null;

        for (var index = 0; index < _textures.Count; index++)
        {
            _textures[index].Dispose();
        }

        _textures.Clear();
    }

    private void AddLight(
        string name,
        Vector2 basePosition,
        Color color,
        float radius,
        float intensity,
        float orbitRadius,
        float orbitSpeed,
        float phase,
        float flickerAmplitude,
        float flickerSpeed)
    {
        var entity = Scene.CreateEntity(name);
        entity.Transform.LocalPosition = new Vector3(basePosition.X, basePosition.Y, 0f);
        var light = entity.AddComponent<PointLight2D>();
        light.Color = color;
        light.Radius = radius;
        light.Intensity = intensity;
        light.CastShadows = true;

        _lights.Add(new LightMotion
        {
            Entity = entity,
            Light = light,
            BasePosition = basePosition,
            BaseRadius = radius,
            OrbitRadius = orbitRadius,
            OrbitSpeed = orbitSpeed,
            Phase = phase,
            FlickerAmplitude = flickerAmplitude,
            FlickerSpeed = flickerSpeed,
        });
    }

    private void AddObstacleBox(string name, Vector3 position, Vector2 size, Color color)
    {
        var entity = Scene.CreateEntity(name);
        entity.Transform.LocalPosition = position;
        var sprite = entity.AddComponent<SpriteRenderer>();
        sprite.Size = size;
        sprite.Color = color;
        sprite.SortingOrder = 1;
        var occluder = entity.AddComponent<BoxOccluder2D>();
        occluder.Size = size;
    }

    private void AddPolygonObstacle(
        IGraphicsDevice device,
        string name,
        Vector3 position,
        Vector2[] sourcePoints,
        Color color,
        float rotationSpeedDegrees)
    {
        var minX = float.PositiveInfinity;
        var minY = float.PositiveInfinity;
        var maxX = float.NegativeInfinity;
        var maxY = float.NegativeInfinity;

        for (var index = 0; index < sourcePoints.Length; index++)
        {
            minX = MathF.Min(minX, sourcePoints[index].X);
            minY = MathF.Min(minY, sourcePoints[index].Y);
            maxX = MathF.Max(maxX, sourcePoints[index].X);
            maxY = MathF.Max(maxY, sourcePoints[index].Y);
        }

        var center = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
        var size = new Vector2(maxX - minX, maxY - minY);
        var points = new Vector2[sourcePoints.Length];

        for (var index = 0; index < points.Length; index++)
        {
            points[index] = sourcePoints[index] - center;
        }

        var textureAsset = CreatePolygonTexture(device, points, size);
        _textures.Add(textureAsset);

        var entity = Scene.CreateEntity(name);
        entity.Transform.LocalPosition = position;
        var sprite = entity.AddComponent<SpriteRenderer>();
        sprite.Texture = textureAsset.Texture;
        sprite.Size = size;
        sprite.Color = color;
        sprite.SortingOrder = 1;

        var occluder = entity.AddComponent<PolygonOccluder2D>();
        occluder.SetPoints(points);

        if (rotationSpeedDegrees != 0f)
        {
            _rotatingPolygons.Add(new RotatingPolygon
            {
                Entity = entity,
                SpeedRadians = rotationSpeedDegrees * (MathF.PI / 180f),
            });
        }
    }

    private static Vector2[] CreateRegularPolygon(int sides, float radius)
    {
        var points = new Vector2[sides];

        for (var index = 0; index < sides; index++)
        {
            var angle = (MathF.PI * 2f * index / sides) - (MathF.PI * 0.5f);
            points[index] = new Vector2(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius);
        }

        return points;
    }

    private static TextureAsset CreatePolygonTexture(IGraphicsDevice device, Vector2[] points, Vector2 size)
    {
        const int resolution = 128;
        const int samplesPerAxis = 4;
        const float sampleCount = samplesPerAxis * samplesPerAxis;
        var pixels = new byte[resolution * resolution * 4];
        var min = new Vector2(-size.X * 0.5f, -size.Y * 0.5f);

        for (var y = 0; y < resolution; y++)
        {
            for (var x = 0; x < resolution; x++)
            {
                var hits = 0;

                for (var sy = 0; sy < samplesPerAxis; sy++)
                {
                    for (var sx = 0; sx < samplesPerAxis; sx++)
                    {
                        var u = (x + ((sx + 0.5f) / samplesPerAxis)) / resolution;
                        var v = (y + ((sy + 0.5f) / samplesPerAxis)) / resolution;
                        var sample = new Vector2(min.X + (u * size.X), min.Y + ((1f - v) * size.Y));

                        if (PointInPolygon(sample, points))
                        {
                            hits++;
                        }
                    }
                }

                var alpha = (byte)MathF.Round((hits / sampleCount) * 255f);
                var index = ((y * resolution) + x) * 4;
                pixels[index] = 255;
                pixels[index + 1] = 255;
                pixels[index + 2] = 255;
                pixels[index + 3] = alpha;
            }
        }

        var texture = device.CreateTexture(new TextureDescription
        {
            Width = resolution,
            Height = resolution,
            Pixels = pixels,
            Filter = TextureFilter.Linear,
            Wrap = TextureWrap.ClampToEdge,
        });
        return new TextureAsset(texture);
    }

    private static bool PointInPolygon(Vector2 point, Vector2[] polygon)
    {
        var inside = false;

        for (int index = 0, previous = polygon.Length - 1; index < polygon.Length; previous = index++)
        {
            var a = polygon[index];
            var b = polygon[previous];

            if ((a.Y > point.Y) != (b.Y > point.Y) &&
                point.X < ((b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y)) + a.X)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private void BuildHud(FontFace font)
    {
        if (_ui is null)
        {
            throw new InvalidOperationException("UISystem must be created before building the HUD.");
        }

        var hud = new UIViewport
        {
            Name = "LightingHud",
            AnchorMin = Vector2.Zero,
            AnchorMax = Vector2.Zero,
            OffsetMin = new Vector2(16f, 16f),
            OffsetMax = new Vector2(430f, 112f),
            SortOrder = 0,
        };
        _ui.Viewports.Add(hud);
        var panel = hud.Add(new UIPanel { Color = Color.FromBytes(12, 16, 30, 225) });
        panel.SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        var label = panel.AddChild(new UILabel
        {
            Font = font,
            Text = "2D Lighting (Phase 16 prototype)\nCPU lightmap composite + hard shadows + camera/AABB culling\nWASD/arrows pan | Wheel zoom | Cursor casts light\nSee log for light/occluder culling + shadow-ray stats every 30 frames",
            FontSize = 11f,
            Color = Color.FromBytes(230, 236, 248),
        });
        label.SetFixedRect(new Vector2(12f, 8f), new Vector2(404f, 88f));
    }

    private sealed class RotatingPolygon
    {
        public Entity Entity { get; init; } = null!;

        public float SpeedRadians { get; init; }
    }

    private sealed class LightMotion
    {
        public Entity Entity { get; init; } = null!;

        public PointLight2D Light { get; init; } = null!;

        public Vector2 BasePosition { get; init; }

        public float BaseRadius { get; init; }

        public float OrbitRadius { get; init; }

        public float OrbitSpeed { get; init; }

        public float Phase { get; init; }

        public float FlickerAmplitude { get; init; }

        public float FlickerSpeed { get; init; }
    }
}
