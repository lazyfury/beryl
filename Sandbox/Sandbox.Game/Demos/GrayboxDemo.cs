using System.Numerics;
using Engine.Assets;
using Engine.Audio;
using Engine.Core;
using Engine.Graphics;
using Engine.Input;
using Engine.Mathematics;
using Engine.Procedural.Meshes;
using Engine.Procedural.Prototypes;
using Engine.Procedural.Textures;
using Engine.Rendering;
using Engine.Scene;
using Engine.Text;
using Engine.UI;
using Mesh = Engine.Rendering.Mesh;

namespace Sandbox.Game.Demos;

/// <summary>
/// Phase 12 demo: procedural prototype/graybox assets — 2D prototype quads (grid/checker/solid/
/// markers) in the lower-left and a 3D graybox modular level (grid ground, ramp, stairs, pillars,
/// wall, doorway, sphere, cylinder) rendered with Renderer3D plus a UI HUD.
/// </summary>
internal sealed class GrayboxDemo : IDemo
{
    private readonly Camera3D _camera3D = new()
    {
        Position = new Vector3(7f, 5f, 9f),
        Target = new Vector3(0f, 0.6f, 0f),
        FieldOfView = 52f,
    };

    private readonly List<Mesh> _meshes = new();
    private readonly List<TextureAsset> _textures = new();
    private ILogger? _logger;
    private Renderer3D? _renderer3D;
    private AssetHandle<FontFace>? _fontHandle;
    private TextRenderer? _textRenderer;
    private UISystem? _ui;

    public string Name => "graybox";

    public string Controls => "Procedural graybox demo (2D prototype quads + 3D modular level + UI HUD); Escape quit.";

    public Scene Scene { get; } = new("GrayboxDemo");

    public Camera2D Camera { get; } = new() { Position = new Vector2(-6.4f, -3.9f), OrthographicSize = 1.8f };

    public bool EnableFreeCamera => false;

    public void Initialize(AssetManager assets, IAudioDevice? audioDevice, IGraphicsDevice device, ILogger logger)
    {
        _logger = logger;
        SetDevice(device);
        _renderer3D = new Renderer3D(device, logger);
        _renderer3D.DirectionalLightDirection = new Vector3(-0.45f, -1f, -0.35f);
        _renderer3D.AmbientColor = new Vector3(0.30f, 0.32f, 0.38f);

        Build3DLevel(device);
        Build2DPrototypeQuads(device);

        _fontHandle = assets.Load<FontFace>("Assets/Fonts/Lato-Regular.ttf");
        _textRenderer = new TextRenderer(device, logger);
        _ui = new UISystem(device, _textRenderer, logger);

        var hud = new UIViewport
        {
            Name = "GrayboxHud",
            AnchorMin = Vector2.Zero,
            AnchorMax = Vector2.Zero,
            OffsetMin = new Vector2(16f, 16f),
            OffsetMax = new Vector2(380f, 98f),
            SortOrder = 0,
        };
        _ui.Viewports.Add(hud);
        var panel = hud.Add(new UIPanel { Color = Color.FromBytes(18, 24, 38, 220) });
        panel.SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        var label = panel.AddChild(new UILabel
        {
            Font = _fontHandle.Asset,
            Text = "Procedural Graybox Demo\n2D prototype quads + 3D modular blocks",
            FontSize = 14f,
            Color = Color.White,
        });
        label.SetFixedRect(new Vector2(14f, 10f), new Vector2(336f, 62f));

        logger.LogInformation(
            $"GrayboxDemo ready: {Scene.EntityCount} entities, {_textures.Count} procedural textures, {_meshes.Count} procedural meshes.");
    }

    public void OnFixedUpdate(float fixedDeltaSeconds)
    {
    }

    public void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize)
    {
        _ui?.Update(input, viewportSize, deltaSeconds);
    }

    public void OnRender3D()
    {
        _renderer3D?.DrawScene(Scene, _camera3D);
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

        foreach (var mesh in _meshes)
        {
            mesh.Dispose();
        }

        _meshes.Clear();

        foreach (var texture in _textures)
        {
            texture.Dispose();
        }

        _textures.Clear();

        _fontHandle?.Dispose();
        _fontHandle = null;
    }

    private void Build3DLevel(IGraphicsDevice device)
    {
        var groundTexture = AddTexture(device, ProceduralTextureKind.UvGrid, new ProceduralTextureOptions
        {
            Width = 256,
            Height = 256,
            CellSize = 32,
            LineWidth = 2,
            PrimaryColor = PrototypePalette.Floor,
            SecondaryColor = PrototypePalette.DarkGray,
            AccentColor = Color.FromBytes(180, 196, 220),
            Filter = TextureFilter.Linear,
        });

        var ground = AddMesh3D(
            "Ground",
            PrototypeMeshKind.Plane,
            new PrototypeMeshOptions { Width = 14f, Depth = 14f },
            position: Vector3.Zero,
            color: Color.White,
            texture: groundTexture);

        var ramp = AddMesh3D(
            "Ramp",
            PrototypeMeshKind.Ramp,
            new PrototypeMeshOptions { Width = 2.2f, Height = 1.4f, Depth = 3.2f, Color = PrototypePalette.Ramp },
            position: new Vector3(-3.6f, 0f, 1.2f));

        var stairs = AddMesh3D(
            "Stairs",
            PrototypeMeshKind.Stairs,
            new PrototypeMeshOptions { Width = 2.4f, Height = 1.6f, Depth = 3.2f, Steps = 4, Color = PrototypePalette.Ramp },
            position: new Vector3(-0.4f, 0f, 1.2f));

        var pillarA = AddMesh3D(
            "PillarA",
            PrototypeMeshKind.Pillar,
            new PrototypeMeshOptions { Width = 0.7f, Height = 2.6f, Depth = 0.7f, Color = PrototypePalette.MidGray },
            position: new Vector3(3.8f, 0f, 3.2f));

        var pillarB = AddMesh3D(
            "PillarB",
            PrototypeMeshKind.Pillar,
            new PrototypeMeshOptions { Width = 0.7f, Height = 2.6f, Depth = 0.7f, Color = PrototypePalette.MidGray },
            position: new Vector3(3.8f, 0f, -1.8f));

        var wall = AddMesh3D(
            "Wall",
            PrototypeMeshKind.Wall,
            new PrototypeMeshOptions { Width = 3.2f, Height = 2.2f, Depth = 0.35f, Color = PrototypePalette.Wall },
            position: new Vector3(-4.2f, 0f, -3.6f));

        var doorway = AddMesh3D(
            "Doorway",
            PrototypeMeshKind.Doorway,
            new PrototypeMeshOptions
            {
                Width = 2.6f,
                Height = 2.5f,
                Depth = 0.5f,
                WallThickness = 0.32f,
                Color = PrototypePalette.Wall,
            },
            position: new Vector3(0.2f, 0f, -3.6f));

        var sphereTexture = AddTexture(device, ProceduralTextureKind.Checker, new ProceduralTextureOptions
        {
            Width = 128,
            Height = 128,
            CellSize = 16,
            PrimaryColor = Color.FromBytes(235, 236, 240),
            SecondaryColor = Color.FromBytes(150, 160, 176),
        });

        var sphere = AddMesh3D(
            "Sphere",
            PrototypeMeshKind.Sphere,
            new PrototypeMeshOptions { Radius = 0.75f, Segments = 16, Rings = 10 },
            position: new Vector3(3.2f, 0.75f, 0.5f),
            color: Color.White,
            texture: sphereTexture);

        var cylinder = AddMesh3D(
            "Cylinder",
            PrototypeMeshKind.Cylinder,
            new PrototypeMeshOptions { Radius = 0.6f, Height = 1.8f, Segments = 16, Color = PrototypePalette.Spawn },
            position: new Vector3(-4.4f, 0f, 3.4f));

        _ = (ground, ramp, stairs, pillarA, pillarB, wall, doorway, sphere, cylinder);
    }

    private void Build2DPrototypeQuads(IGraphicsDevice device)
    {
        var grid = AddTexture(device, ProceduralTextureKind.Grid, new ProceduralTextureOptions
        {
            Width = 128,
            Height = 128,
            CellSize = 16,
            PrimaryColor = PrototypePalette.Placeholder,
            SecondaryColor = PrototypePalette.DarkGray,
        });
        var checker = AddTexture(device, ProceduralTextureKind.Checker, new ProceduralTextureOptions
        {
            Width = 64,
            Height = 64,
            CellSize = 16,
            PrimaryColor = PrototypePalette.LightGray,
            SecondaryColor = PrototypePalette.MidGray,
        });
        var solid = AddTexture(device, ProceduralTextureKind.SolidColor, new ProceduralTextureOptions
        {
            Width = 32,
            Height = 32,
            PrimaryColor = Color.FromBytes(210, 160, 110),
        });
        var markerCircle = AddTexture(device, ProceduralTextureKind.MarkerCircle, new ProceduralTextureOptions
        {
            Width = 256,
            Height = 256,
            LineWidth = 10,
            PrimaryColor = PrototypePalette.Spawn,
            AccentColor = PrototypePalette.Goal,
        });
        var markerArrow = AddTexture(device, ProceduralTextureKind.MarkerArrow, new ProceduralTextureOptions
        {
            Width = 256,
            Height = 256,
            LineWidth = 6,
            PrimaryColor = Color.FromBytes(240, 200, 90),
        });

        var y = -4.5f;
        Prototype2D.CreateQuad(Scene, "PrototypeGrid", new Vector3(-8.6f, y, 0f), new Vector2(0.95f, 0.95f), grid);
        Prototype2D.CreateQuad(Scene, "PrototypeChecker", new Vector3(-7.45f, y, 0f), new Vector2(0.95f, 0.95f), checker);
        Prototype2D.CreateQuad(Scene, "PrototypeSolid", new Vector3(-6.3f, y, 0f), new Vector2(0.95f, 0.95f), solid);
        Prototype2D.CreateQuad(Scene, "PrototypeMarkerCircle", new Vector3(-5.15f, y, 0f), new Vector2(0.95f, 0.95f), markerCircle);
        Prototype2D.CreateQuad(Scene, "PrototypeMarkerArrow", new Vector3(-4.0f, y, 0f), new Vector2(0.95f, 0.95f), markerArrow);
    }

    private TextureAsset AddTexture(IGraphicsDevice device, ProceduralTextureKind kind, ProceduralTextureOptions options)
    {
        var texture = ProceduralTextures.CreateTexture(device, kind, options);
        _textures.Add(texture);
        return texture;
    }

    private Entity AddMesh3D(
        string name,
        PrototypeMeshKind kind,
        PrototypeMeshOptions options,
        Vector3 position,
        Color? color = null,
        TextureAsset? texture = null)
    {
        var mesh = PrototypeMeshes.Create(_device!, kind, options);
        _meshes.Add(mesh);

        var entity = Scene.CreateEntity(name);
        entity.Transform.LocalPosition = position;
        var renderer = entity.AddComponent<MeshRenderer>();
        renderer.Mesh = mesh;
        renderer.Color = color ?? Color.White;
        renderer.Texture = texture?.Texture;
        return entity;
    }

    private IGraphicsDevice? _device;

    // Set in Initialize via the explicit device parameter before AddMesh3D is called.
    private void SetDevice(IGraphicsDevice device) => _device = device;
}
