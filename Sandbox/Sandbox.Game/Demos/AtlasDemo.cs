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
/// Phase 14 Step 4 demo: side-by-side comparison of 4 separate procedurally generated textures
/// (left, one texture-switch flush per sprite) versus one packed sprite atlas (right, single batch),
/// plus a few offscreen sprites to demonstrate camera culling and periodic render stats logs.
/// </summary>
internal sealed class AtlasDemo : IDemo
{
    private const int ColumnsPerGroup = 12;
    private const int Rows = 10;
    private const int OffscreenSprites = 4;

    private readonly List<TextureAsset> _separateTextures = new();
    private readonly string[] _keys = ["checker", "circle", "arrow", "gradient"];
    private ILogger? _logger;
    private SpriteAtlas? _atlas;
    private AssetHandle<FontFace>? _fontHandle;
    private TextRenderer? _textRenderer;
    private UISystem? _ui;
    private Renderer2DStats _lastRenderStats;
    private float _frameAccumulator;
    private int _frameSamples;

    public string Name => "atlas";

    public string Controls => "Atlas demo: WASD/arrows pan, wheel zoom; left=4 separate textures, right=1 packed atlas; logs stats every 30 frames; Escape quit.";

    public Scene Scene { get; } = new("AtlasDemo");

    public Camera2D Camera { get; } = new() { Position = Vector2.Zero, OrthographicSize = 8f };

    public bool EnableFreeCamera => true;

    public void Initialize(AssetManager assets, IAudioDevice? audioDevice, IGraphicsDevice device, ILogger logger)
    {
        _logger = logger;

        var images = new (string Key, ImageData Image)[]
        {
            ("checker", ProceduralTextures.CreateImage(ProceduralTextureKind.Checker, new ProceduralTextureOptions
            {
                Width = 96,
                Height = 96,
                CellSize = 16,
                PrimaryColor = Color.FromBytes(235, 224, 200),
                SecondaryColor = Color.FromBytes(140, 104, 72),
                Filter = TextureFilter.Linear,
            })),
            ("circle", ProceduralTextures.CreateImage(ProceduralTextureKind.MarkerCircle, new ProceduralTextureOptions
            {
                Width = 96,
                Height = 96,
                LineWidth = 6,
                PrimaryColor = Color.FromBytes(70, 200, 140),
                AccentColor = Color.FromBytes(235, 85, 85),
            })),
            ("arrow", ProceduralTextures.CreateImage(ProceduralTextureKind.MarkerArrow, new ProceduralTextureOptions
            {
                Width = 96,
                Height = 96,
                LineWidth = 3,
                PrimaryColor = Color.FromBytes(245, 190, 70),
            })),
            ("gradient", ProceduralTextures.CreateImage(ProceduralTextureKind.Gradient, new ProceduralTextureOptions
            {
                Width = 96,
                Height = 96,
                PrimaryColor = Color.FromBytes(80, 130, 230),
                SecondaryColor = Color.FromBytes(160, 90, 220),
            })),
        };

        var builder = new SpriteAtlasBuilder(512, 512, padding: 1, TextureFilter.Linear, TextureWrap.ClampToEdge);
        foreach (var (key, image) in images)
        {
            builder.Add(key, image);
            var separateTexture = device.CreateTexture(new TextureDescription
            {
                Width = image.Width,
                Height = image.Height,
                Pixels = image.RgbaPixels,
                Filter = TextureFilter.Linear,
                Wrap = TextureWrap.ClampToEdge,
            });
            _separateTextures.Add(new TextureAsset(separateTexture));
        }

        _atlas = builder.Build(device);

        var spriteSize = new Vector2(0.86f, 0.86f);

        // Left group: each sprite points at its own texture -> consecutive texture switches flush batches.
        for (var row = 0; row < Rows; row++)
        {
            for (var column = 0; column < ColumnsPerGroup; column++)
            {
                var x = -11.5f + column;
                var y = -5.7f + row;
                var entity = Scene.CreateEntity($"Separate_{row}_{column}");
                entity.Transform.LocalPosition = new Vector3(x, y, 0f);
                var sprite = entity.AddComponent<SpriteRenderer>();
                sprite.Texture = _separateTextures[(row + column) % _separateTextures.Count].Texture;
                sprite.Size = spriteSize;
                sprite.SortingOrder = 0;
            }
        }

        // Right group: every sprite references a region of the single atlas texture -> one batch.
        for (var row = 0; row < Rows; row++)
        {
            for (var column = 0; column < ColumnsPerGroup; column++)
            {
                var x = 0.5f + column;
                var y = -5.7f + row;
                var entity = Scene.CreateEntity($"Atlas_{row}_{column}");
                entity.Transform.LocalPosition = new Vector3(x, y, 0f);
                var sprite = entity.AddComponent<SpriteRenderer>();
                sprite.Texture = _atlas.Texture;
                sprite.SourceRegion = _atlas.GetRegion(_keys[(row + column) % _keys.Length]);
                sprite.Size = spriteSize;
                sprite.SortingOrder = 1;
            }
        }

        // Offscreen sprites (SortingOrder 2) are skipped by camera culling and reported in stats.
        for (var index = 0; index < OffscreenSprites; index++)
        {
            var entity = Scene.CreateEntity($"Offscreen_{index}");
            entity.Transform.LocalPosition = new Vector3(40f + index, 0f, 0f);
            var sprite = entity.AddComponent<SpriteRenderer>();
            sprite.Texture = _atlas.Texture;
            sprite.SourceRegion = _atlas.GetRegion(_keys[index % _keys.Length]);
            sprite.Size = spriteSize;
            sprite.SortingOrder = 2;
        }

        _fontHandle = assets.Load<FontFace>("Assets/Fonts/Lato-Regular.ttf");
        _textRenderer = new TextRenderer(device, logger);
        _ui = new UISystem(device, _textRenderer, logger);
        var hud = new UIViewport
        {
            Name = "AtlasHud",
            AnchorMin = Vector2.Zero,
            AnchorMax = Vector2.Zero,
            OffsetMin = new Vector2(16f, 16f),
            OffsetMax = new Vector2(440f, 118f),
            SortOrder = 0,
        };
        _ui.Viewports.Add(hud);
        var panel = hud.Add(new UIPanel { Color = Color.FromBytes(18, 24, 38, 220) });
        panel.SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        var label = panel.AddChild(new UILabel
        {
            Font = _fontHandle.Asset,
            Text = "Atlas Demo (Phase 14 Step 4)\nLeft: 4 separate textures (texture switch per sprite)\nRight: 1 packed atlas (single batch) + culling",
            FontSize = 13f,
            Color = Color.White,
        });
        label.SetFixedRect(new Vector2(14f, 10f), new Vector2(410f, 74f));

        var visibleSprites = (ColumnsPerGroup * Rows * 2) + OffscreenSprites;
        logger.LogInformation(
            $"AtlasDemo ready: {visibleSprites} sprites ({ColumnsPerGroup * Rows * 2} visible + {OffscreenSprites} offscreen), " +
            $"atlas {_atlas.Width}x{_atlas.Height} with {_atlas.Count} entries; left uses {_separateTextures.Count} separate textures, right uses 1 atlas texture.");
    }

    public void OnFixedUpdate(float fixedDeltaSeconds)
    {
    }

    public void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize)
    {
        _ui?.Update(input, viewportSize, deltaSeconds);

        _frameAccumulator += deltaSeconds;
        _frameSamples++;

        if (_frameSamples >= 30)
        {
            var averageSeconds = _frameAccumulator / _frameSamples;
            var averageMs = averageSeconds * 1000f;
            _logger?.LogInformation(
                $"Atlas stats: sprites={Scene.EntityCount}, avgFrame={averageMs:0.00} ms (~{(averageSeconds > 0f ? 1f / averageSeconds : 0f):0.0} FPS), " +
                $"render: quads={_lastRenderStats.QuadCount}, culled={_lastRenderStats.CulledQuadCount}, " +
                $"drawCalls={_lastRenderStats.DrawCallCount}, textureSwitches={_lastRenderStats.TextureSwitchCount}, " +
                $"largestBatch={_lastRenderStats.MaxQuadsInBatch}.");
            _frameAccumulator = 0f;
            _frameSamples = 0;
        }
    }

    public void OnRender3D()
    {
    }

    public void OnRenderWorld(Renderer2D renderer)
    {
    }

    public void OnRenderScreen(Renderer2D renderer, Vector2 viewportSize)
    {
        _ui?.Draw(renderer, viewportSize);
    }

    public void OnRenderComplete(Renderer2DStats stats) => _lastRenderStats = stats;

    public void Dispose()
    {
        _ui?.Dispose();
        _ui = null;
        _textRenderer?.Dispose();
        _textRenderer = null;
        _atlas?.Dispose();
        _atlas = null;

        foreach (var texture in _separateTextures)
        {
            texture.Dispose();
        }

        _separateTextures.Clear();
        _fontHandle?.Dispose();
        _fontHandle = null;
    }
}
