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
/// Phase 16 prototype: 2D lighting look using the existing batched renderer — an ambient darkness
/// overlay followed by additive radial point-light sprites (including a cursor-following light) drawn
/// with <see cref="Renderer2D.SetBlendMode(BlendMode)"/>. Not a full lighting engine yet (no render
/// target/FBO, normal maps or shadow occlusion); intended to evaluate the visual direction.
/// </summary>
internal sealed class LightingDemo : IDemo
{
    private const int LightTextureSize = 128;

    private readonly List<TextureAsset> _textures = [];
    private readonly List<Light> _lights = [];

    private ILogger? _logger;
    private TextRenderer? _textRenderer;
    private UISystem? _ui;
    private AssetHandle<FontFace>? _fontHandle;
    private ITexture? _lightTexture;
    private Vector2 _viewportSize = new(800f, 600f);
    private Vector2 _mouseWorld = Vector2.Zero;

    public string Name => "lighting";

    public string Controls => "2D lighting demo: WASD/arrows pan, wheel zoom; the cursor casts a light; Escape quit.";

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
            PrimaryColor = Color.FromBytes(42, 50, 72),
            SecondaryColor = Color.FromBytes(54, 64, 90),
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

        _lightTexture = CreateRadialLightTexture(device);

        var floor = Scene.CreateEntity("Floor");
        var floorSprite = floor.AddComponent<SpriteRenderer>();
        floorSprite.Texture = floorTexture.Texture;
        floorSprite.Size = new Vector2(20f, 12f);
        floorSprite.SortingOrder = 0;

        var crates = new (string Name, Vector3 Position, Vector2 Size, Color Color)[]
        {
            ("CrateA", new(-6f, -2.8f, 0f), new(1.8f, 1.8f), Color.FromBytes(178, 108, 72)),
            ("CrateB", new(-4.1f, -2.8f, 0f), new(1.6f, 1.6f), Color.FromBytes(150, 92, 62)),
            ("CrateC", new(-5.1f, -1.1f, 0f), new(1.5f, 1.5f), Color.FromBytes(198, 128, 82)),
            ("CrateD", new(4.2f, -2.6f, 0f), new(1.7f, 1.7f), Color.FromBytes(92, 130, 178)),
            ("CrateE", new(5.8f, -2.0f, 0f), new(1.4f, 2.2f), Color.FromBytes(110, 152, 198)),
            ("CrateF", new(1.8f, 2.4f, 0f), new(2.2f, 1.2f), Color.FromBytes(120, 170, 140)),
            ("CrateG", new(-1.2f, -3.4f, 0f), new(1.4f, 1.0f), Color.FromBytes(190, 160, 100)),
        };

        foreach (var (name, position, size, color) in crates)
        {
            AddBox(name, position, size, color);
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
        }

        _lights.Add(new Light
        {
            BasePosition = new Vector2(-5f, -1.6f),
            BaseRadius = 4.6f,
            Radius = 4.6f,
            OrbitRadius = 0.5f,
            OrbitSpeed = 0.7f,
            Phase = 0f,
            FlickerAmplitude = 0.35f,
            FlickerSpeed = 6f,
            Color = Color.FromBytes(255, 150, 70, 235),
        });
        _lights.Add(new Light
        {
            BasePosition = new Vector2(3.2f, 1.3f),
            BaseRadius = 4.0f,
            Radius = 4.0f,
            OrbitRadius = 2.4f,
            OrbitSpeed = 0.9f,
            Phase = 1.7f,
            FlickerAmplitude = 0f,
            FlickerSpeed = 0f,
            Color = Color.FromBytes(70, 190, 255, 225),
        });
        _lights.Add(new Light
        {
            BasePosition = new Vector2(-1.5f, 2.4f),
            BaseRadius = 3.6f,
            Radius = 3.6f,
            OrbitRadius = 1.9f,
            OrbitSpeed = 1.2f,
            Phase = 3.4f,
            FlickerAmplitude = 0.15f,
            FlickerSpeed = 4.3f,
            Color = Color.FromBytes(255, 85, 180, 220),
        });

        _fontHandle = assets.Load<FontFace>("Assets/Fonts/Lato-Regular.ttf");
        _textRenderer = new TextRenderer(device, logger);
        _ui = new UISystem(device, _textRenderer, logger);
        BuildHud(_fontHandle.Asset);

        logger.LogInformation(
            $"Lighting demo ready: {Scene.EntityCount} entities, {_lights.Count} orbiting lights + cursor light, ambient overlay + additive light sprites.");
    }

    public void OnFixedUpdate(float fixedDeltaSeconds)
    {
    }

    public void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize)
    {
        _viewportSize = viewportSize;
        _mouseWorld = Camera.ScreenToWorld(input.MousePosition, viewportSize);

        for (var index = 0; index < _lights.Count; index++)
        {
            var light = _lights[index];
            var angle = (totalSeconds * light.OrbitSpeed) + light.Phase;
            light.Position = light.BasePosition + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * light.OrbitRadius);
            var flicker = light.FlickerAmplitude > 0f
                ? MathF.Sin(totalSeconds * light.FlickerSpeed + light.Phase) * light.FlickerAmplitude
                : 0f;
            light.Radius = light.BaseRadius + flicker;
        }
    }

    public void OnRender3D()
    {
    }

    public void OnRenderWorld(Renderer2D renderer)
    {
        if (_lightTexture is null)
        {
            return;
        }

        var aspect = _viewportSize.Y > 0f ? _viewportSize.X / _viewportSize.Y : 4f / 3f;
        var bounds = Camera.GetVisibleWorldBounds(aspect);
        var center = bounds.Min + (bounds.Size * 0.5f);

        // Dim the rendered scene toward a night-time ambient color, then add radial lights on top.
        renderer.DrawSprite(
            Matrix4x4.CreateTranslation(center.X, center.Y, 0f),
            bounds.Size * 1.05f,
            null,
            Color.FromBytes(5, 9, 24, 200));

        renderer.SetBlendMode(BlendMode.Additive);

        for (var index = 0; index < _lights.Count; index++)
        {
            var light = _lights[index];
            renderer.DrawSprite(
                Matrix4x4.CreateTranslation(light.Position.X, light.Position.Y, 0f),
                new Vector2(light.Radius * 2f, light.Radius * 2f),
                _lightTexture,
                light.Color);
        }

        renderer.DrawSprite(
            Matrix4x4.CreateTranslation(_mouseWorld.X, _mouseWorld.Y, 0f),
            new Vector2(6.4f, 6.4f),
            _lightTexture,
            Color.FromBytes(255, 236, 200, 190));

        renderer.SetBlendMode(BlendMode.Alpha);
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
        _fontHandle?.Dispose();
        _fontHandle = null;
        _lightTexture?.Dispose();
        _lightTexture = null;

        for (var index = 0; index < _textures.Count; index++)
        {
            _textures[index].Dispose();
        }

        _textures.Clear();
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
            OffsetMax = new Vector2(430f, 96f),
            SortOrder = 0,
        };
        _ui.Viewports.Add(hud);
        var panel = hud.Add(new UIPanel { Color = Color.FromBytes(12, 16, 30, 220) });
        panel.SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        var label = panel.AddChild(new UILabel
        {
            Font = font,
            Text = "2D Lighting Demo (prototype)\nAmbient darkness + additive radial point lights\nWASD/arrows pan | Wheel zoom | Cursor light",
            FontSize = 12f,
            Color = Color.FromBytes(230, 236, 248),
        });
        label.SetFixedRect(new Vector2(12f, 8f), new Vector2(404f, 72f));
    }

    private static ITexture CreateRadialLightTexture(IGraphicsDevice device)
    {
        var pixels = new byte[LightTextureSize * LightTextureSize * 4];

        for (var y = 0; y < LightTextureSize; y++)
        {
            for (var x = 0; x < LightTextureSize; x++)
            {
                var nx = (((x + 0.5f) / LightTextureSize) * 2f) - 1f;
                var ny = (((y + 0.5f) / LightTextureSize) * 2f) - 1f;
                var distance = MathF.Sqrt((nx * nx) + (ny * ny));
                var falloff = Math.Clamp(1f - distance, 0f, 1f);
                var alpha = falloff * falloff * (3f - (2f * falloff));
                var index = ((y * LightTextureSize) + x) * 4;
                pixels[index] = 255;
                pixels[index + 1] = 255;
                pixels[index + 2] = 255;
                pixels[index + 3] = (byte)MathF.Round(alpha * 255f);
            }
        }

        return device.CreateTexture(new TextureDescription
        {
            Width = LightTextureSize,
            Height = LightTextureSize,
            Pixels = pixels,
            Filter = TextureFilter.Linear,
            Wrap = TextureWrap.ClampToEdge,
        });
    }

    private void AddBox(string name, Vector3 position, Vector2 size, Color color)
    {
        var entity = Scene.CreateEntity(name);
        entity.Transform.LocalPosition = position;
        var sprite = entity.AddComponent<SpriteRenderer>();
        sprite.Size = size;
        sprite.Color = color;
        sprite.SortingOrder = 1;
    }

    private sealed class Light
    {
        public Vector2 BasePosition { get; init; }

        public float BaseRadius { get; init; }

        public float OrbitRadius { get; init; }

        public float OrbitSpeed { get; init; }

        public float Phase { get; init; }

        public float FlickerAmplitude { get; init; }

        public float FlickerSpeed { get; init; }

        public Color Color { get; init; }

        public Vector2 Position { get; set; }

        public float Radius { get; set; }
    }
}
