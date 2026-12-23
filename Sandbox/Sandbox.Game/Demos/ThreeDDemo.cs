using System.Numerics;
using Engine.Assets;
using Engine.Audio;
using Engine.Core;
using Engine.Graphics;
using Engine.Input;
using Engine.Mathematics;
using Engine.Rendering;
using Engine.Scene;
using Engine.Text;
using Engine.UI;

namespace Sandbox.Game.Demos;

/// <summary>
/// Phase 11 demo: perspective 3D camera, depth-tested plane and auto-rotating cubes (one colored,
/// two textured/colored) rendered by <see cref="Renderer3D"/>, with a screen-space UI HUD overlay.
/// </summary>
internal sealed class ThreeDDemo : IDemo
{
    private readonly Camera3D _camera = new()
    {
        Position = new Vector3(4.2f, 3.0f, 6.2f),
        Target = new Vector3(0f, 0.1f, 0f),
        FieldOfView = 55f,
    };

    private IGraphicsDevice? _device;
    private ILogger? _logger;
    private Renderer3D? _renderer3D;
    private AssetHandle<TextureAsset>? _textureHandle;
    private AssetHandle<FontFace>? _fontHandle;
    private Mesh? _cubeMesh;
    private Mesh? _planeMesh;
    private TextRenderer? _textRenderer;
    private UISystem? _ui;
    private Entity? _mainCube;
    private Entity? _smallCube;
    private Entity? _sideCube;

    public string Name => "3d";

    public string Controls => "3D demo: auto-rotating cubes, depth-tested plane, UI HUD; Escape quit.";

    public Scene Scene { get; } = new("ThreeDDemo");

    public Camera2D Camera { get; } = new() { Position = Vector2.Zero, OrthographicSize = 6f };

    public bool EnableFreeCamera => false;

    public void Initialize(AssetManager assets, IAudioDevice? audioDevice, IGraphicsDevice device, ILogger logger)
    {
        _device = device;
        _logger = logger;
        _renderer3D = new Renderer3D(device, logger);
        _renderer3D.DirectionalLightDirection = new Vector3(-0.5f, -1f, -0.4f);
        _renderer3D.AmbientColor = new Vector3(0.28f, 0.30f, 0.36f);

        const string texturePath = "Assets/sandbox-sprite.png";
        _textureHandle = assets.Load<TextureAsset>(texturePath);
        var textureAsset = _textureHandle.Asset;

        _cubeMesh = Mesh.CreateCube(device, 1.6f);
        _planeMesh = Mesh.CreatePlane(device, 14f, 14f);

        var plane = Scene.CreateEntity("GroundPlane");
        plane.Transform.LocalPosition = new Vector3(0f, -1.5f, 0f);
        var planeRenderer = plane.AddComponent<MeshRenderer>();
        planeRenderer.Mesh = _planeMesh;
        planeRenderer.Color = Color.FromBytes(92, 106, 132);

        _mainCube = Scene.CreateEntity("TexturedCube");
        var mainRenderer = _mainCube.AddComponent<MeshRenderer>();
        mainRenderer.Mesh = _cubeMesh;
        mainRenderer.Texture = textureAsset.Texture;
        mainRenderer.Color = Color.White;

        _smallCube = Scene.CreateEntity("OrangeCube");
        _smallCube.Transform.LocalPosition = new Vector3(-2.2f, 0.5f, 0.6f);
        _smallCube.Transform.LocalScale = Vector3.One * 0.55f;
        var smallRenderer = _smallCube.AddComponent<MeshRenderer>();
        smallRenderer.Mesh = _cubeMesh;
        smallRenderer.Color = Color.FromBytes(245, 180, 70);

        _sideCube = Scene.CreateEntity("CyanCube");
        _sideCube.Transform.LocalPosition = new Vector3(2.3f, 0.2f, -0.8f);
        _sideCube.Transform.LocalScale = Vector3.One * 0.75f;
        var sideRenderer = _sideCube.AddComponent<MeshRenderer>();
        sideRenderer.Mesh = _cubeMesh;
        sideRenderer.Color = Color.FromBytes(110, 215, 240);

        // Shared text/UI pipeline for a small HUD overlay to prove 3D + UI coexistence.
        _fontHandle = assets.Load<FontFace>("Assets/Fonts/Lato-Regular.ttf");
        _textRenderer = new TextRenderer(device, logger);
        _ui = new UISystem(device, _textRenderer, logger);

        var hud = new UIViewport
        {
            Name = "ThreeDHud",
            AnchorMin = Vector2.Zero,
            AnchorMax = Vector2.Zero,
            OffsetMin = new Vector2(16f, 16f),
            OffsetMax = new Vector2(356f, 96f),
            SortOrder = 0,
        };
        _ui.Viewports.Add(hud);

        var panel = hud.Add(new UIPanel { Color = Color.FromBytes(18, 24, 38, 220) });
        panel.SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);

        var label = panel.AddChild(new UILabel
        {
            Font = _fontHandle.Asset,
            Text = "3D Rendering Demo\nDepth-tested plane + lit spinning cubes",
            FontSize = 14f,
            Color = Color.White,
        });
        label.SetFixedRect(new Vector2(14f, 10f), new Vector2(312f, 60f));

        logger.LogInformation(
            $"ThreeDDemo ready: {Scene.EntityCount} entities (plane + 3 cubes), camera at {_camera.Position} looking at {_camera.Target}.");
    }

    public void OnFixedUpdate(float fixedDeltaSeconds)
    {
    }

    public void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize)
    {
        if (_mainCube is not null)
        {
            _mainCube.Transform.LocalRotation =
                Quaternion.CreateFromYawPitchRoll(totalSeconds * 0.7f, totalSeconds * 0.45f, 0f);
        }

        if (_smallCube is not null)
        {
            _smallCube.Transform.LocalRotation =
                Quaternion.CreateFromYawPitchRoll(-totalSeconds * 1.1f, totalSeconds * 0.6f, totalSeconds * 0.3f);
        }

        if (_sideCube is not null)
        {
            _sideCube.Transform.LocalRotation =
                Quaternion.CreateFromYawPitchRoll(totalSeconds * 0.5f, -totalSeconds * 0.9f, 0f);
        }

        _ui?.Update(input, viewportSize, deltaSeconds);
    }

    public void OnRender3D()
    {
        _renderer3D?.DrawScene(Scene, _camera);
    }

    public void OnRenderWorld(Renderer2D renderer)
    {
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
        _renderer3D?.Dispose();
        _renderer3D = null;
        _cubeMesh?.Dispose();
        _cubeMesh = null;
        _planeMesh?.Dispose();
        _planeMesh = null;
        _fontHandle?.Dispose();
        _fontHandle = null;
        _textureHandle?.Dispose();
        _textureHandle = null;
    }
}
