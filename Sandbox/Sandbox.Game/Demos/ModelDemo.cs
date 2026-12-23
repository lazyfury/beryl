using System.Numerics;
using Engine.Assets;
using Engine.Audio;
using Engine.Core;
using Engine.Graphics;
using Engine.Input;
using Engine.Mathematics;
using Engine.Models;
using Engine.Procedural.Prototypes;
using Engine.Procedural.Textures;
using Engine.Rendering;
using Engine.Scene;
using Engine.Text;
using Engine.UI;
using Mesh = Engine.Rendering.Mesh;

namespace Sandbox.Game.Demos;

/// <summary>
/// Phase 13 demo: OBJ model imported through AssetManager/ObjMeshLoader, tiled procedural ground
/// (Repeat wrap + TextureTiling), alpha-cutout marker plane (AlphaCutoff + CullMode.None) and
/// MSAA back buffer, with a UI HUD overlay.
/// </summary>
internal sealed class ModelDemo : IDemo
{
    private readonly Camera3D _camera = new()
    {
        Position = new Vector3(5.4f, 4.0f, 7.2f),
        Target = new Vector3(0f, 1.0f, 0f),
        FieldOfView = 52f,
    };

    private readonly List<Mesh> _meshes = new();
    private readonly List<TextureAsset> _textures = new();
    private IGraphicsDevice? _device;
    private ILogger? _logger;
    private Renderer3D? _renderer3D;
    private AssetHandle<FontFace>? _fontHandle;
    private AssetHandle<MeshAsset>? _crateHandle;
    private TextRenderer? _textRenderer;
    private UISystem? _ui;
    private Entity? _crate;

    public string Name => "model";

    public string Controls => "Model demo: OBJ crate via AssetManager, tiled UV grid ground, alpha-cutout marker, MSAA; Escape quit.";

    public Scene Scene { get; } = new("ModelDemo");

    public Camera2D Camera { get; } = new() { Position = Vector2.Zero, OrthographicSize = 6f };

    public bool EnableFreeCamera => false;

    public void Initialize(AssetManager assets, IAudioDevice? audioDevice, IGraphicsDevice device, ILogger logger)
    {
        _device = device;
        _logger = logger;
        _renderer3D = new Renderer3D(device, logger);
        _renderer3D.DirectionalLightDirection = new Vector3(-0.5f, -1f, -0.35f);
        _renderer3D.AmbientColor = new Vector3(0.30f, 0.32f, 0.38f);

        var groundTexture = AddTexture(device, ProceduralTextureKind.UvGrid, new ProceduralTextureOptions
        {
            Width = 256,
            Height = 256,
            CellSize = 32,
            LineWidth = 2,
            PrimaryColor = PrototypePalette.Floor,
            SecondaryColor = PrototypePalette.DarkGray,
            AccentColor = Color.FromBytes(180, 196, 220),
            Wrap = TextureWrap.Repeat,
        });

        var crateTexture = AddTexture(device, ProceduralTextureKind.Checker, new ProceduralTextureOptions
        {
            Width = 128,
            Height = 128,
            CellSize = 16,
            PrimaryColor = Color.FromBytes(232, 224, 206),
            SecondaryColor = Color.FromBytes(150, 116, 78),
            Wrap = TextureWrap.Repeat,
        });

        var cutoutTexture = AddTexture(device, ProceduralTextureKind.MarkerCircle, new ProceduralTextureOptions
        {
            Width = 256,
            Height = 256,
            LineWidth = 10,
            PrimaryColor = PrototypePalette.Spawn,
            AccentColor = PrototypePalette.Goal,
            Wrap = TextureWrap.ClampToEdge,
        });

        var groundMesh = AddMesh(Mesh.CreatePlane(device, 14f, 14f));
        var ground = Scene.CreateEntity("TiledGround");
        var groundRenderer = ground.AddComponent<MeshRenderer>();
        groundRenderer.Mesh = groundMesh;
        groundRenderer.Texture = groundTexture.Texture;
        groundRenderer.TextureTiling = new Vector2(2f, 2f);
        groundRenderer.Color = Color.White;

        _crateHandle = assets.Load<MeshAsset>("Assets/Models/crate.obj");
        var crateAsset = _crateHandle.Asset;
        _crate = Scene.CreateEntity("Crate");
        _crate.Transform.LocalPosition = new Vector3(1.3f, 1.05f, 0.1f);
        _crate.Transform.LocalScale = Vector3.One * 1.5f;
        var crateRenderer = _crate.AddComponent<MeshRenderer>();
        crateRenderer.Mesh = crateAsset.Mesh;
        crateRenderer.Texture = crateTexture.Texture;
        crateRenderer.Color = Color.White;
        crateRenderer.CullMode = CullMode.Back;

        var cutoutMesh = AddMesh(Mesh.CreatePlane(device, 2.4f, 2.4f));
        var cutout = Scene.CreateEntity("AlphaCutoutMarker");
        cutout.Transform.LocalPosition = new Vector3(-2.5f, 2.0f, 0.9f);
        cutout.Transform.LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI * 0.5f);
        var cutoutRenderer = cutout.AddComponent<MeshRenderer>();
        cutoutRenderer.Mesh = cutoutMesh;
        cutoutRenderer.Texture = cutoutTexture.Texture;
        cutoutRenderer.AlphaCutoff = 0.5f;
        cutoutRenderer.CullMode = CullMode.None;
        cutoutRenderer.Color = Color.White;

        _fontHandle = assets.Load<FontFace>("Assets/Fonts/Lato-Regular.ttf");
        _textRenderer = new TextRenderer(device, logger);
        _ui = new UISystem(device, _textRenderer, logger);

        var hud = new UIViewport
        {
            Name = "ModelHud",
            AnchorMin = Vector2.Zero,
            AnchorMax = Vector2.Zero,
            OffsetMin = new Vector2(16f, 16f),
            OffsetMax = new Vector2(420f, 102f),
            SortOrder = 0,
        };
        _ui.Viewports.Add(hud);
        var panel = hud.Add(new UIPanel { Color = Color.FromBytes(18, 24, 38, 220) });
        panel.SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        var label = panel.AddChild(new UILabel
        {
            Font = _fontHandle.Asset,
            Text = "Model Demo (Phase 13)\nOBJ crate + tiled UV grid + alpha-cutout marker + MSAA",
            FontSize = 14f,
            Color = Color.White,
        });
        label.SetFixedRect(new Vector2(14f, 10f), new Vector2(376f, 66f));

        logger.LogInformation(
            $"ModelDemo ready: crate asset '{_crateHandle.Asset.VertexCount} verts / {_crateHandle.Asset.IndexCount} indices', " +
            $"bounds {crateAsset.BoundsMin}..{crateAsset.BoundsMax}, {_textures.Count} procedural textures.");
    }

    public void OnFixedUpdate(float fixedDeltaSeconds)
    {
    }

    public void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize)
    {
        if (_crate is not null)
        {
            _crate.Transform.LocalRotation = Quaternion.CreateFromYawPitchRoll(totalSeconds * 0.6f, 0f, 0f);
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

        _crateHandle?.Dispose();
        _crateHandle = null;
        _fontHandle?.Dispose();
        _fontHandle = null;
    }

    private TextureAsset AddTexture(IGraphicsDevice device, ProceduralTextureKind kind, ProceduralTextureOptions options)
    {
        var texture = ProceduralTextures.CreateTexture(device, kind, options);
        _textures.Add(texture);
        return texture;
    }

    private Mesh AddMesh(Mesh mesh)
    {
        _meshes.Add(mesh);
        return mesh;
    }
}
