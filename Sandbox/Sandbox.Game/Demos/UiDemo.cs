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
using Sandbox.Game.UI;

namespace Sandbox.Game.Demos;

/// <summary>
/// UI + text showcase styled with the Field Instrument theme: world-space labels in a framed
/// live scene, paper cards with ink outlines and hard shadows, images, textured button states,
/// 9-slice widgets and a live UIStats readout.
/// </summary>
internal sealed class UiDemo : IDemo
{
    private const float CameraShiftX = -4f;
    private const float CameraShiftY = -1.787f;

    private ILogger? _logger;
    private TextRenderer? _textRenderer;
    private UISystem? _ui;
    private SandboxThemeAssets? _theme;
    private AssetHandle<FontFace>? _fontHandle;
    private AssetHandle<TextureAsset>? _spriteTextureHandle;
    private AssetHandle<TextureAsset>? _spritesheetHandle;
    private AssetHandle<AudioClip>? _toneClipHandle;
    private IAudioSource? _toneSource;

    private UILabel? _statsLabel;
    private UILabel? _uiStatsLabel;
    private TextLabel? _worldTitleLabel;
    private Entity? _worldTitleEntity;
    private Entity? _rotatingLabelEntity;
    private Entity? _heroEntity;

    private UIStats _lastUiStats;
    private float _frameAccumulator;
    private int _frameSamples;
    private bool _worldTitleVisible = true;
    private int _clickCount;

    public string Name => "ui";

    public string Controls => "Click UI buttons; WASD/arrows pan, wheel zoom; UI stats logged every 30 frames; Escape quit.";

    public Scene Scene { get; } = new("UiDemo");

    public Camera2D Camera { get; } = new() { Position = new Vector2(CameraShiftX, CameraShiftY), OrthographicSize = 6f };

    public bool EnableFreeCamera => true;

    public void Initialize(AssetManager assets, IAudioDevice? audioDevice, IGraphicsDevice device, ILogger logger)
    {
        _logger = logger;
        _theme = new SandboxThemeAssets(device);

        const string fontPath = "Assets/Fonts/Lato-Regular.ttf";
        _fontHandle = assets.Load<FontFace>(fontPath);
        var font = _fontHandle.Asset;
        logger.LogInformation($"Loaded font '{fontPath}'.");

        const string texturePath = "Assets/sandbox-sprite.png";
        _spriteTextureHandle = assets.Load<TextureAsset>(texturePath);
        var textureAsset = _spriteTextureHandle.Asset;

        _spritesheetHandle = assets.Load<TextureAsset>("Assets/sandbox-spritesheet.png");
        var spritesheet = _spritesheetHandle.Asset;

        const string tonePath = "Assets/Audio/sandbox-tone.wav";
        _toneClipHandle = assets.Load<AudioClip>(tonePath);
        if (audioDevice is { IsInitialized: true })
        {
            _toneSource = audioDevice.CreateSource(_toneClipHandle.Asset);
            _toneSource.Volume = 0.5f;
        }

        _textRenderer = new TextRenderer(device, logger);
        _ui = new UISystem(device, _textRenderer, logger);

        BuildWorld(font, textureAsset, spritesheet);
        BuildUi(font, spritesheet);

        logger.LogInformation(
            $"UI demo ready: {Scene.EntityCount} world entities, {_ui.Viewports.Count} anchored UI viewports " +
            "(styled cards, images, textured button, 9-slice widgets, UIStats log every 30 frames).");
    }

    public void OnFixedUpdate(float fixedDeltaSeconds)
    {
    }

    public void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize)
    {
        _ui?.Update(input, viewportSize, deltaSeconds);

        _statsLabel?.Text = $"Clicks {_clickCount}  ·  Viewport {viewportSize.X:0} × {viewportSize.Y:0}";

        // Keep the text stable in steady state (exclude text build/hit counters here, otherwise the
        // label invalidates its own layout cache every frame); the periodic log reports both.
        _uiStatsLabel?.Text =
            $"pass {_lastUiStats.DrawPassCount}  ·  drawn {_lastUiStats.DrawnElementCount}  ·  9-slice {_lastUiStats.NineSliceQuadCount}\n" +
            $"layout {_lastUiStats.LayoutResolveCount}  ·  buttons {_lastUiStats.ButtonCount}  ·  text cache";

        _rotatingLabelEntity?.Transform.LocalRotation =
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Sin(totalSeconds * 0.8f) * 0.26f);
        _heroEntity?.Transform.LocalRotation =
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Sin(totalSeconds * 0.35f) * 0.18f);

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
        _theme?.Dispose();
        _theme = null;

        _toneSource?.Dispose();
        _toneSource = null;
        _toneClipHandle?.Dispose();
        _toneClipHandle = null;
        _spritesheetHandle?.Dispose();
        _spritesheetHandle = null;
        _spriteTextureHandle?.Dispose();
        _spriteTextureHandle = null;
        _fontHandle?.Dispose();
        _fontHandle = null;
    }

    private void BuildWorld(FontFace font, TextureAsset spriteTexture, TextureAsset spritesheet)
    {
        if (_theme is null)
        {
            throw new InvalidOperationException("Theme assets must be created before building the scene.");
        }

        // Flat light canvas backdrop (world pass, behind everything; no gradients).
        var backdrop = Scene.CreateEntity("Backdrop");
        backdrop.Transform.LocalPosition = new Vector3(CameraShiftX, CameraShiftY, 0f);
        var backdropSprite = backdrop.AddComponent<SpriteRenderer>();
        backdropSprite.Color = SandboxTheme.Canvas;
        backdropSprite.Size = new Vector2(400f, 400f);
        backdropSprite.SortingOrder = -100;

        // Hero sprite (the shared color-wheel texture) with a subtle idle sway.
        _heroEntity = Scene.CreateEntity("HeroSprite");
        _heroEntity.Transform.LocalPosition = new Vector3(0f, -0.5f, 0f);
        var heroSprite = _heroEntity.AddComponent<SpriteRenderer>();
        heroSprite.Texture = spriteTexture.Texture;
        heroSprite.Size = new Vector2(2.1f, 2.1f);

        // Two small spritesheet ornaments in the world pass.
        var ornamentLeft = Scene.CreateEntity("OrnamentLeft");
        ornamentLeft.Transform.LocalPosition = new Vector3(-3.8f, -2.1f, 0f);
        var leftSprite = ornamentLeft.AddComponent<SpriteRenderer>();
        leftSprite.Texture = spritesheet.Texture;
        leftSprite.SourceRegion = new TextureRegion(0, 0, 64, 64);
        leftSprite.Size = new Vector2(0.9f, 0.9f);
        leftSprite.Color = Color.White;

        var ornamentRight = Scene.CreateEntity("OrnamentRight");
        ornamentRight.Transform.LocalPosition = new Vector3(4.3f, 1.8f, 0f);
        var rightSprite = ornamentRight.AddComponent<SpriteRenderer>();
        rightSprite.Texture = spritesheet.Texture;
        rightSprite.SourceRegion = new TextureRegion(128, 0, 64, 64);
        rightSprite.Size = new Vector2(0.85f, 0.85f);
        rightSprite.Color = Color.White;

        // World-space labels placed directly in the 2D scene (Transform + Camera2D).
        _worldTitleEntity = Scene.CreateEntity("WorldTitle");
        _worldTitleEntity.Transform.LocalPosition = new Vector3(-4.8f, 2.35f, 0f);
        _worldTitleLabel = _worldTitleEntity.AddComponent<TextLabel>();
        _worldTitleLabel.Font = font;
        _worldTitleLabel.Text = "World Space Label";
        _worldTitleLabel.FontSize = 0.32f;
        _worldTitleLabel.PixelsPerUnit = 64f;
        _worldTitleLabel.Color = SandboxTheme.TextPrimary;

        _rotatingLabelEntity = Scene.CreateEntity("RotatingLabel");
        _rotatingLabelEntity.Transform.LocalPosition = new Vector3(1.25f, 1.45f, 0f);
        var rotatingLabel = _rotatingLabelEntity.AddComponent<TextLabel>();
        rotatingLabel.Font = font;
        rotatingLabel.Text = "Rotating Label";
        rotatingLabel.FontSize = 0.27f;
        rotatingLabel.PixelsPerUnit = 64f;
        rotatingLabel.Color = SandboxTheme.PrimaryText;

        var scaledEntity = Scene.CreateEntity("ScaledLabel");
        scaledEntity.Transform.LocalPosition = new Vector3(3.55f, -1.85f, 0f);
        scaledEntity.Transform.LocalScale = new Vector3(1.25f, 1.25f, 1f);
        var scaledLabel = scaledEntity.AddComponent<TextLabel>();
        scaledLabel.Font = font;
        scaledLabel.Text = "Scaled";
        scaledLabel.FontSize = 0.24f;
        scaledLabel.PixelsPerUnit = 64f;
        scaledLabel.Color = SandboxTheme.InfoText;
    }

    private void BuildUi(FontFace font, TextureAsset spritesheet)
    {
        if (_ui is null || _theme is null)
        {
            throw new InvalidOperationException("UI system and theme assets must be created before building UI.");
        }

        var theme = _theme;

        // Top-left brand card.
        var brandViewport = SandboxUi.AddViewport(
            _ui, "BrandCard", Vector2.Zero, Vector2.Zero, new Vector2(16f, 16f), new Vector2(300f, 120f), 0);
        var brand = SandboxUi.AddPanel(brandViewport, theme);
        SandboxUi.AddOverline(brand, font, "01 / BERYL ENGINE — UI SYSTEM", new Vector2(16f, 12f), new Vector2(220f, 12f));
        var channels = new[] { SandboxTheme.Primary, SandboxTheme.Info, SandboxTheme.Success, SandboxTheme.Warning };
        for (var i = 0; i < channels.Length; i++)
        {
            var chip = brand.AddChild(new UIPanel
            {
                Name = $"ChannelChip{i}",
                Color = channels[i],
                BlocksPointer = false,
            });
            chip.SetFixedRect(new Vector2(248f + (i * 10f), 13f), new Vector2(6f, 6f));
        }
        SandboxUi.AddLabel(
            brand, font, "UI & Text Showcase", new Vector2(16f, 27f), new Vector2(252f, 28f), SandboxTheme.FontDisplay, SandboxTheme.TextPrimary);
        SandboxUi.AddLabel(
            brand, font, "LATO / ANCHORED VIEWPORTS / 9-SLICE", new Vector2(16f, 58f), new Vector2(252f, 16f), SandboxTheme.FontCaption, SandboxTheme.TextSecondary);
        SandboxUi.AddLabel(
            brand, font, "WASD PAN / WHEEL ZOOM / ESC QUIT", new Vector2(16f, 78f), new Vector2(252f, 14f), SandboxTheme.FontMicro, SandboxTheme.TextSecondary);

        // Bottom-left widget gallery card.
        var galleryViewport = SandboxUi.AddViewport(
            _ui, "WidgetGallery", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -314f), new Vector2(300f, -16f), 1);
        var gallery = SandboxUi.AddPanel(galleryViewport, theme);
        SandboxUi.AddOverline(gallery, font, "02 / WIDGET GALLERY", new Vector2(16f, 12f), new Vector2(252f, 12f));

        var sheetImage = gallery.AddChild(new UIImage
        {
            Name = "SheetFrame",
            Texture = spritesheet.Texture,
            Region = new TextureRegion(0, 0, 64, 64),
            Color = Color.White,
            BlocksPointer = false,
        });
        sheetImage.SetFixedRect(new Vector2(16f, 34f), new Vector2(58f, 58f));

        var texturedButton = gallery.AddChild(new UIButton
        {
            Name = "TexturedButton",
            Text = "Click",
            Font = font,
            FontSize = 11f,
            TextColor = SandboxTheme.TextPrimary,
            NormalTexture = spritesheet.Texture,
            NormalRegion = new TextureRegion(64, 0, 64, 64),
            HoverTexture = spritesheet.Texture,
            HoverRegion = new TextureRegion(128, 0, 64, 64),
            PressedTexture = spritesheet.Texture,
            PressedRegion = new TextureRegion(192, 0, 64, 64),
            NormalColor = Color.White,
            HoverColor = Color.FromBytes(255, 241, 204),
            PressedColor = Color.FromBytes(239, 238, 233),
        });
        texturedButton.SetFixedRect(new Vector2(88f, 40f), new Vector2(96f, 46f));
        texturedButton.Clicked += button =>
        {
            _clickCount++;
            _logger?.LogInformation($"UI button clicked: {button.Text} (clicks={_clickCount}).");
        };

        var flippedImage = gallery.AddChild(new UIImage
        {
            Name = "FlippedSheetFrame",
            Texture = spritesheet.Texture,
            Region = new TextureRegion(0, 0, 64, 64),
            Color = Color.White,
            FlipX = true,
            BlocksPointer = false,
        });
        flippedImage.SetFixedRect(new Vector2(198f, 36f), new Vector2(44f, 44f));

        SandboxUi.AddLabel(
            gallery, font, "SHEET REGION / TEXTURED BUTTON / FLIPX", new Vector2(16f, 96f), new Vector2(252f, 12f), SandboxTheme.FontMicro, SandboxTheme.TextSecondary);

        var accentFrame = SandboxUi.AddAccentFrame(gallery, theme, new Vector2(16f, 116f), new Vector2(252f, 40f));
        SandboxUi.AddLabel(
            accentFrame, font, "UINineSliceImage / 9-SLICE FRAME", new Vector2(12f, 0f), new Vector2(228f, 40f),
            SandboxTheme.FontCaption, SandboxTheme.TextPrimary, TextHorizontalAlignment.Center, TextVerticalAlignment.Middle);

        var smallNineSlice = gallery.AddChild(new UINineSliceImage
        {
            Name = "SmallNineSliceFrame",
            Texture = theme.AccentFrameTexture.Texture,
            BorderLeft = SandboxThemeAssets.AccentInset,
            BorderTop = SandboxThemeAssets.AccentInset,
            BorderRight = SandboxThemeAssets.AccentInset,
            BorderBottom = SandboxThemeAssets.AccentInset,
            Color = Color.White,
            BlocksPointer = false,
        });
        smallNineSlice.SetFixedRect(new Vector2(16f, 170f), new Vector2(96f, 14f));
        SandboxUi.AddLabel(
            gallery, font, "SCALED-BORDER 9-SLICE", new Vector2(122f, 166f), new Vector2(146f, 16f), SandboxTheme.FontMicro, SandboxTheme.TextSecondary);

        SandboxUi.AddOverline(gallery, font, "LIVE UI STATS", new Vector2(16f, 198f), new Vector2(252f, 12f), SandboxTheme.SuccessText);
        _uiStatsLabel = SandboxUi.AddLabel(
            gallery, font, "pass 0  ·  drawn 0  ·  9-slice 0\nlayout 0  ·  buttons 0  ·  text cache",
            new Vector2(16f, 214f), new Vector2(252f, 40f), 9.5f, SandboxTheme.TextSecondary);

        // Right-side live world stage frame (world labels/sprite render underneath; frame is overlay only).
        var stageViewport = SandboxUi.AddViewport(
            _ui, "WorldStage", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-434f, 16f), new Vector2(-16f, 300f), 2);
        SandboxUi.AddStageFrame(stageViewport, theme);
        var stageLabel = stageViewport.Add(new UILabel
        {
            Name = "StageCaption",
            Font = font,
            Text = "WORLD SPACE / LIVE SCENE",
            FontSize = SandboxTheme.FontMicro,
            Color = SandboxTheme.InfoText,
        });
        stageLabel.SetFixedRect(new Vector2(18f, 14f), new Vector2(260f, 12f));

        // Bottom-right session/action card.
        var actionViewport = SandboxUi.AddViewport(
            _ui, "SessionCard", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-434f, -134f), new Vector2(-16f, -16f), 3);
        var actions = SandboxUi.AddPanel(actionViewport, theme);
        SandboxUi.AddOverline(actions, font, "03 / SESSION", new Vector2(16f, 12f), new Vector2(200f, 12f));
        SandboxUi.AddTag(actions, font, theme, "SIMULATED DEMO", new Vector2(258f, 9f), new Vector2(144f, 22f), SandboxTagTone.Info);
        _statsLabel = SandboxUi.AddLabel(
            actions, font, "Clicks 0  ·  Viewport 750 × 450", new Vector2(16f, 28f), new Vector2(386f, 20f), SandboxTheme.FontBody + 0.5f, SandboxTheme.TextPrimary);

        SandboxUi.AddButton(actions, font, theme, "Increment Counter", new Vector2(16f, 62f), new Vector2(136f, 38f), primary: true, () =>
        {
            _clickCount++;
            _logger?.LogInformation($"UI button clicked: Increment Counter (clicks={_clickCount}).");
        });
        SandboxUi.AddButton(actions, font, theme, "Play Tone", new Vector2(160f, 62f), new Vector2(100f, 38f), primary: false, () =>
        {
            PlayTone();
            _logger?.LogInformation("UI button clicked: Play Tone.");
        });
        SandboxUi.AddButton(actions, font, theme, "Toggle Label", new Vector2(268f, 62f), new Vector2(134f, 38f), primary: false, () =>
        {
            _worldTitleVisible = !_worldTitleVisible;
            _worldTitleLabel?.Text = _worldTitleVisible ? "World Space Label" : string.Empty;
            _logger?.LogInformation($"UI button clicked: Toggle Label (visible={_worldTitleVisible}).");
        });
    }

    private void PlayTone()
    {
        _toneSource?.Stop();
        _toneSource?.Play();
    }
}
