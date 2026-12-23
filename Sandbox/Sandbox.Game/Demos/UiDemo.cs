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
/// Phase 10 demo: world-space text labels placed in 2D space (affected by camera/transform) plus
/// screen-relative anchored UI viewports containing panels, labels and clickable buttons.
/// </summary>
internal sealed class UiDemo : IDemo
{
    private ILogger? _logger;
    private TextRenderer? _textRenderer;
    private UISystem? _ui;
    private AssetHandle<FontFace>? _fontHandle;
    private AssetHandle<TextureAsset>? _spriteTextureHandle;
    private AssetHandle<TextureAsset>? _spritesheetHandle;
    private TextureAsset? _nineSliceTextureAsset;
    private AssetHandle<AudioClip>? _toneClipHandle;
    private IAudioSource? _toneSource;
    private UILabel? _statsLabel;
    private UILabel? _uiStatsLabel;
    private Entity? _rotatingLabelEntity;
    private Entity? _worldTitleEntity;
    private TextLabel? _worldTitleLabel;
    private UIStats _lastUiStats;
    private float _frameAccumulator;
    private int _frameSamples;
    private bool _worldTitleVisible = true;
    private int _clickCount;

    public string Name => "ui";

    public string Controls => "Click UI buttons; WASD/arrows pan, wheel zoom; UI stats logged every 30 frames; Escape quit.";

    public Scene Scene { get; } = new("UiDemo");

    public Camera2D Camera { get; } = new() { Position = Vector2.Zero, OrthographicSize = 6f };

    public bool EnableFreeCamera => true;

    public void Initialize(AssetManager assets, IAudioDevice? audioDevice, IGraphicsDevice device, ILogger logger)
    {
        _logger = logger;

        const string fontPath = "Assets/Fonts/Lato-Regular.ttf";
        _fontHandle = assets.Load<FontFace>(fontPath);
        var font = _fontHandle.Asset;
        logger.LogInformation($"Loaded font '{fontPath}'.");

        const string texturePath = "Assets/sandbox-sprite.png";
        _spriteTextureHandle = assets.Load<TextureAsset>(texturePath);
        var textureAsset = _spriteTextureHandle.Asset;

        _spritesheetHandle = assets.Load<TextureAsset>("Assets/sandbox-spritesheet.png");
        var spritesheet = _spritesheetHandle.Asset;
        _nineSliceTextureAsset = CreateNineSliceTexture(device);

        const string tonePath = "Assets/Audio/sandbox-tone.wav";
        _toneClipHandle = assets.Load<AudioClip>(tonePath);

        if (audioDevice is { IsInitialized: true })
        {
            _toneSource = audioDevice.CreateSource(_toneClipHandle.Asset);
            _toneSource.Volume = 0.5f;
        }

        _textRenderer = new TextRenderer(device, logger);
        _ui = new UISystem(device, _textRenderer, logger);

        // World-space reference content.
        var center = Scene.CreateEntity("CenterSprite");
        var centerSprite = center.AddComponent<SpriteRenderer>();
        centerSprite.Texture = textureAsset.Texture;
        centerSprite.Size = new Vector2(2.2f, 2.2f);

        AddColoredQuad("RedQuad", new Vector3(-5f, 3f, 0f), new Vector2(1.3f, 1.3f), Color.FromBytes(225, 80, 80));
        AddColoredQuad("GreenQuad", new Vector3(5f, 3f, 0f), new Vector2(1.3f, 1.3f), Color.FromBytes(90, 200, 130));
        AddColoredQuad("BlueQuad", new Vector3(-5f, -3f, 0f), new Vector2(1.3f, 1.3f), Color.FromBytes(90, 150, 235));
        AddColoredQuad("PurpleQuad", new Vector3(5f, -3f, 0f), new Vector2(1.3f, 1.3f), Color.FromBytes(170, 100, 220));

        // World-space labels placed directly in the 2D scene (Transform + Camera2D).
        _worldTitleEntity = Scene.CreateEntity("WorldTitle");
        _worldTitleEntity.Transform.LocalPosition = new Vector3(-8.8f, 0.5f, 0f);
        _worldTitleLabel = _worldTitleEntity.AddComponent<TextLabel>();
        _worldTitleLabel.Font = font;
        _worldTitleLabel.Text = "World Space Label";
        _worldTitleLabel.FontSize = 0.55f;
        _worldTitleLabel.PixelsPerUnit = 64f;
        _worldTitleLabel.Color = Color.White;

        _rotatingLabelEntity = Scene.CreateEntity("RotatingLabel");
        _rotatingLabelEntity.Transform.LocalPosition = new Vector3(4.6f, -1.0f, 0f);
        var rotatingLabel = _rotatingLabelEntity.AddComponent<TextLabel>();
        rotatingLabel.Font = font;
        rotatingLabel.Text = "Rotating Label";
        rotatingLabel.FontSize = 0.45f;
        rotatingLabel.PixelsPerUnit = 64f;
        rotatingLabel.Color = Color.FromBytes(255, 210, 90);

        var scaledEntity = Scene.CreateEntity("ScaledLabel");
        scaledEntity.Transform.LocalPosition = new Vector3(5.8f, -4.2f, 0f);
        scaledEntity.Transform.LocalScale = new Vector3(1.3f, 1.3f, 1f);
        var scaledLabel = scaledEntity.AddComponent<TextLabel>();
        scaledLabel.Font = font;
        scaledLabel.Text = "Scaled";
        scaledLabel.FontSize = 0.42f;
        scaledLabel.PixelsPerUnit = 64f;
        scaledLabel.Color = Color.FromBytes(120, 220, 240);

        BuildUi(font, spritesheet, _nineSliceTextureAsset);
        logger.LogInformation(
            $"UI demo ready: {Scene.EntityCount} world entities, {_ui.Viewports.Count} anchored UI viewports " +
            "(UIImage, textured button, 9-slice widgets, UIStats log every 30 frames).");
    }

    public void OnFixedUpdate(float fixedDeltaSeconds)
    {
    }

    public void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize)
    {
        _ui?.Update(input, viewportSize, deltaSeconds);

        if (_statsLabel is not null)
        {
            _statsLabel.Text = $"Clicks: {_clickCount} | Screen: {viewportSize.X:0}x{viewportSize.Y:0}";
        }

        if (_uiStatsLabel is not null)
        {
            // Keep the text stable in steady state (do not display the text build/hit counters here,
            // otherwise the label invalidates its own layout cache every frame); the periodic log
            // reports textBuilds/textHits.
            _uiStatsLabel.Text =
                $"UI: pass={_lastUiStats.DrawPassCount} drawn={_lastUiStats.DrawnElementCount} 9s={_lastUiStats.NineSliceQuadCount}\n" +
                $"layout={_lastUiStats.LayoutResolveCount} buttons={_lastUiStats.ButtonCount} text cache";
        }

        if (_rotatingLabelEntity is not null)
        {
            _rotatingLabelEntity.Transform.LocalRotation =
                Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Sin(totalSeconds * 0.8f) * 0.35f);
        }

        _frameAccumulator += deltaSeconds;
        _frameSamples++;

        if (_frameSamples >= 30)
        {
            var averageSeconds = _frameAccumulator / _frameSamples;
            var averageMs = averageSeconds * 1000f;
            var stats = _lastUiStats;
            _logger?.LogInformation(
                $"UI stats: viewports={stats.ViewportCount}, visible={stats.VisibleViewportCount}, buttons={stats.ButtonCount}, " +
                $"layoutResolves={stats.LayoutResolveCount}, drawPasses={stats.DrawPassCount}, drawnElements={stats.DrawnElementCount}, " +
                $"nineSliceQuads={stats.NineSliceQuadCount}, textBuilds={stats.TextLayoutBuildCount}, textHits={stats.TextLayoutCacheHitCount}, " +
                $"avgFrame={averageMs:0.00} ms (~{(averageSeconds > 0f ? 1f / averageSeconds : 0f):0.0} FPS).");
            _frameAccumulator = 0f;
            _frameSamples = 0;
        }
    }

    public void OnRender3D()
    {
    }

    public void OnRenderWorld(Renderer2D renderer)
    {
        _textRenderer?.DrawWorldLabels(renderer, Scene);
    }

    public void OnRenderScreen(Renderer2D renderer, Vector2 viewportSize)
    {
        if (_ui is null)
        {
            return;
        }

        _ui.Draw(renderer, viewportSize);
        _lastUiStats = _ui.Stats;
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

        _toneSource?.Dispose();
        _toneSource = null;
        _toneClipHandle?.Dispose();
        _toneClipHandle = null;
        _spriteTextureHandle?.Dispose();
        _spriteTextureHandle = null;
        _spritesheetHandle?.Dispose();
        _spritesheetHandle = null;
        _nineSliceTextureAsset?.Dispose();
        _nineSliceTextureAsset = null;
        _fontHandle?.Dispose();
        _fontHandle = null;
    }

    private void BuildUi(FontFace font, TextureAsset spritesheet, TextureAsset nineSliceTexture)
    {
        if (_ui is null)
        {
            throw new InvalidOperationException("UISystem must be created before building UI.");
        }

        // Top-left anchored HUD viewport (resizes with window, stays at 16px margins).
        var topLeft = new UIViewport
        {
            Name = "TopLeftHud",
            AnchorMin = Vector2.Zero,
            AnchorMax = Vector2.Zero,
            OffsetMin = new Vector2(16f, 16f),
            OffsetMax = new Vector2(316f, 126f),
            SortOrder = 0,
        };
        _ui.Viewports.Add(topLeft);
        var topLeftPanel = AddPanel(topLeft, Color.FromBytes(18, 24, 38, 225));
        AddLabel(topLeftPanel, font, "UI + Text Demo", new Vector2(14f, 10f), new Vector2(272f, 30f), 20f, Color.White);
        AddLabel(
            topLeftPanel,
            font,
            "Anchored viewport (top-left)",
            new Vector2(14f, 44f),
            new Vector2(272f, 24f),
            13f,
            Color.FromBytes(200, 212, 230));
        AddLabel(
            topLeftPanel,
            font,
            "WASD pan | Wheel zoom | Esc quit",
            new Vector2(14f, 74f),
            new Vector2(272f, 24f),
            12f,
            Color.FromBytes(150, 165, 190));

        // Top-right anchored, clipped panel with stats + clickable buttons.
        var topRight = new UIViewport
        {
            Name = "TopRightPanel",
            AnchorMin = new Vector2(1f, 0f),
            AnchorMax = new Vector2(1f, 0f),
            OffsetMin = new Vector2(-276f, 16f),
            OffsetMax = new Vector2(-16f, 236f),
            SortOrder = 1,
            ClipContent = true,
        };
        _ui.Viewports.Add(topRight);
        var topRightPanel = AddPanel(topRight, Color.FromBytes(18, 24, 38, 225));
        AddLabel(topRightPanel, font, "Stats", new Vector2(14f, 10f), new Vector2(232f, 26f), 18f, Color.White);
        _statsLabel = AddLabel(
            topRightPanel,
            font,
            "Clicks: 0",
            new Vector2(14f, 40f),
            new Vector2(232f, 24f),
            11f,
            Color.FromBytes(200, 212, 230));

        var incrementButton = AddButton(topRightPanel, font, "Increment Counter", new Vector2(14f, 76f), new Vector2(232f, 34f));
        incrementButton.Clicked += button =>
        {
            _clickCount++;
            _logger?.LogInformation($"UI button clicked: {button.Text} (clicks={_clickCount}).");
        };

        var toneButton = AddButton(topRightPanel, font, "Play Tone", new Vector2(14f, 118f), new Vector2(232f, 34f));
        toneButton.Clicked += button =>
        {
            PlayTone();
            _logger?.LogInformation($"UI button clicked: {button.Text}.");
        };

        var toggleButton = AddButton(topRightPanel, font, "Toggle World Label", new Vector2(14f, 160f), new Vector2(232f, 34f));
        toggleButton.Clicked += button =>
        {
            _worldTitleVisible = !_worldTitleVisible;

            if (_worldTitleLabel is not null)
            {
                _worldTitleLabel.Text = _worldTitleVisible ? "World Space Label" : string.Empty;
            }

            _logger?.LogInformation($"UI button clicked: {button.Text} (visible={_worldTitleVisible}).");
        };

        // Bottom-center anchored viewport.
        var bottomCenter = new UIViewport
        {
            Name = "BottomCenter",
            AnchorMin = new Vector2(0.5f, 1f),
            AnchorMax = new Vector2(0.5f, 1f),
            OffsetMin = new Vector2(-180f, -92f),
            OffsetMax = new Vector2(180f, -16f),
            SortOrder = 2,
        };
        _ui.Viewports.Add(bottomCenter);
        var bottomPanel = AddPanel(bottomCenter, Color.FromBytes(18, 24, 38, 210));
        var bottomLabel = AddLabel(
            bottomPanel,
            font,
            "Anchored bottom-center viewport",
            new Vector2(8f, 8f),
            new Vector2(344f, 60f),
            12f,
            Color.FromBytes(210, 220, 235));
        bottomLabel.HorizontalAlignment = TextHorizontalAlignment.Center;
        bottomLabel.VerticalAlignment = TextVerticalAlignment.Middle;

        // Bottom-left anchored viewport: Phase 15 UIImage, textured UIButton states, 9-slice widgets
        // and live UIStats readout (Step 4 performance showcase).
        var imageWidgets = new UIViewport
        {
            Name = "ImageWidgets",
            AnchorMin = new Vector2(0f, 1f),
            AnchorMax = new Vector2(0f, 1f),
            OffsetMin = new Vector2(16f, -276f),
            OffsetMax = new Vector2(184f, -16f),
            SortOrder = 2,
        };
        _ui.Viewports.Add(imageWidgets);
        var imagePanel = AddPanel(imageWidgets, Color.FromBytes(18, 24, 38, 225));
        AddLabel(
            imagePanel,
            font,
            "UIImage + textured button",
            new Vector2(10f, 8f),
            new Vector2(148f, 18f),
            11f,
            Color.FromBytes(200, 212, 230));

        var uiImage = imagePanel.AddChild(new UIImage
        {
            Name = "SheetFrame",
            Texture = spritesheet.Texture,
            Region = new TextureRegion(0, 0, 64, 64),
            Color = Color.White,
            BlocksPointer = false,
        });
        uiImage.SetFixedRect(new Vector2(10f, 32f), new Vector2(48f, 48f));

        var texturedButton = imagePanel.AddChild(new UIButton
        {
            Name = "TexturedButton",
            Text = "Click",
            Font = font,
            FontSize = 12f,
            TextColor = Color.White,
            NormalTexture = spritesheet.Texture,
            NormalRegion = new TextureRegion(64, 0, 64, 64),
            HoverTexture = spritesheet.Texture,
            HoverRegion = new TextureRegion(128, 0, 64, 64),
            PressedTexture = spritesheet.Texture,
            PressedRegion = new TextureRegion(192, 0, 64, 64),
            NormalColor = Color.White,
            HoverColor = Color.FromBytes(235, 240, 255),
            PressedColor = Color.FromBytes(190, 200, 220),
        });
        texturedButton.SetFixedRect(new Vector2(68f, 32f), new Vector2(88f, 48f));
        texturedButton.Clicked += button =>
        {
            _clickCount++;
            _logger?.LogInformation($"UI button clicked: {button.Text} (clicks={_clickCount}).");
        };

        AddLabel(
            imagePanel,
            font,
            "Region + hover/press frames",
            new Vector2(10f, 86f),
            new Vector2(148f, 16f),
            10f,
            Color.FromBytes(150, 165, 190));

        var flippedImage = imagePanel.AddChild(new UIImage
        {
            Name = "FlippedSheetFrame",
            Texture = spritesheet.Texture,
            Region = new TextureRegion(0, 0, 64, 64),
            Color = Color.White,
            FlipX = true,
            BlocksPointer = false,
        });
        flippedImage.SetFixedRect(new Vector2(10f, 108f), new Vector2(36f, 36f));
        AddLabel(
            imagePanel,
            font,
            "UIImage (FlipX)",
            new Vector2(54f, 114f),
            new Vector2(104f, 20f),
            10f,
            Color.FromBytes(200, 212, 230));

        var nineSlice = imagePanel.AddChild(new UINineSliceImage
        {
            Name = "NineSliceFrame",
            Texture = nineSliceTexture.Texture,
            BorderLeft = 8,
            BorderTop = 8,
            BorderRight = 8,
            BorderBottom = 8,
            Color = Color.White,
        });
        nineSlice.SetFixedRect(new Vector2(10f, 150f), new Vector2(148f, 38f));
        var nineSliceLabel = nineSlice.AddChild(new UILabel
        {
            Text = "UINineSliceImage",
            Font = font,
            FontSize = 11f,
            Color = Color.White,
            HorizontalAlignment = TextHorizontalAlignment.Center,
            VerticalAlignment = TextVerticalAlignment.Middle,
        });
        nineSliceLabel.SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);

        // Smaller 9-slice (60x12) whose vertical borders (8+8 > 12) scale down without overlap.
        var smallNineSlice = imagePanel.AddChild(new UINineSliceImage
        {
            Name = "SmallNineSliceFrame",
            Texture = nineSliceTexture.Texture,
            BorderLeft = 8,
            BorderTop = 8,
            BorderRight = 8,
            BorderBottom = 8,
            Color = Color.FromBytes(235, 240, 255),
            BlocksPointer = false,
        });
        smallNineSlice.SetFixedRect(new Vector2(10f, 194f), new Vector2(60f, 12f));
        AddLabel(
            imagePanel,
            font,
            "small 9-slice (scaled)",
            new Vector2(78f, 190f),
            new Vector2(86f, 18f),
            8.5f,
            Color.FromBytes(200, 212, 230));

        // Live UIStats readout (values reflect the previous frame's Draw snapshot).
        _uiStatsLabel = AddLabel(
            imagePanel,
            font,
            "UI: pass=0 drawn=0 9s=0",
            new Vector2(10f, 216f),
            new Vector2(148f, 36f),
            9.5f,
            Color.FromBytes(150, 220, 180));
    }

    private static TextureAsset CreateNineSliceTexture(IGraphicsDevice device)
    {
        const int size = 32;
        var pixels = new byte[size * size * 4];

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var edge = Math.Min(Math.Min(x, size - 1 - x), Math.Min(y, size - 1 - y));
                byte r, g, b;
                if (edge < 2)
                {
                    r = 230;
                    g = 190;
                    b = 100;
                }
                else if (edge < 5)
                {
                    r = 120;
                    g = 95;
                    b = 55;
                }
                else
                {
                    r = 38;
                    g = 52;
                    b = 78;
                }

                var index = ((y * size) + x) * 4;
                pixels[index] = r;
                pixels[index + 1] = g;
                pixels[index + 2] = b;
                pixels[index + 3] = 255;
            }
        }

        var texture = device.CreateTexture(new TextureDescription
        {
            Width = size,
            Height = size,
            Pixels = pixels,
            Filter = TextureFilter.Nearest,
            Wrap = TextureWrap.ClampToEdge,
        });
        return new TextureAsset(texture);
    }

    private static UIPanel AddPanel(UIViewport viewport, Color color)
    {
        var panel = viewport.Add(new UIPanel { Name = viewport.Name + "Panel", Color = color });
        panel.SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        return panel;
    }

    private static UILabel AddLabel(
        UIElement parent,
        FontFace font,
        string text,
        Vector2 position,
        Vector2 size,
        float fontSize,
        Color color)
    {
        var label = parent.AddChild(new UILabel
        {
            Text = text,
            Font = font,
            FontSize = fontSize,
            Color = color,
        });
        label.SetFixedRect(position, size);
        return label;
    }

    private static UIButton AddButton(
        UIElement parent,
        FontFace font,
        string text,
        Vector2 position,
        Vector2 size)
    {
        var button = parent.AddChild(new UIButton
        {
            Text = text,
            Font = font,
            FontSize = 14f,
        });
        button.SetFixedRect(position, size);
        return button;
    }

    private void PlayTone()
    {
        _toneSource?.Stop();
        _toneSource?.Play();
    }

    private void AddColoredQuad(string name, Vector3 position, Vector2 size, Color color)
    {
        var entity = Scene.CreateEntity(name);
        entity.Transform.LocalPosition = position;
        var sprite = entity.AddComponent<SpriteRenderer>();
        sprite.Size = size;
        sprite.Color = color;
    }
}
