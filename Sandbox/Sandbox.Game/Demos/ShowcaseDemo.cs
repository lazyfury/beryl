using System.Numerics;
using Engine.Animation;
using Engine.Assets;
using Engine.Audio;
using Engine.Core;
using Engine.Graphics;
using Engine.Input;
using Engine.Mathematics;
using Engine.Physics;
using Engine.Procedural.Textures;
using Engine.Rendering;
using Engine.Scene;
using Engine.Text;
using Engine.UI;
using Sandbox.Game.UI;

namespace Sandbox.Game.Demos;

/// <summary>
/// Full capability showcase styled with the Field Instrument theme: machined-grey canvas,
/// rotating textured sprite, animated spritesheet, orbiting orb, physics floor/crate/ball,
/// Space-triggered audio tone and paper HUD cards with ink outlines and hard shadows.
/// </summary>
internal sealed class ShowcaseDemo : IDemo
{
    private readonly SpriteAnimationSystem _animationSystem = new();
    private readonly PhysicsSystem _physicsSystem = new();
    private readonly SceneSystemScheduler _scheduler = new();

    private ILogger? _logger;
    private AssetHandle<TextureAsset>? _spriteTextureHandle;
    private AssetHandle<TextureAsset>? _spritesheetTextureHandle;
    private AssetHandle<AudioClip>? _toneClipHandle;
    private AssetHandle<FontFace>? _fontHandle;
    private IAudioSource? _toneSource;
    private TextRenderer? _textRenderer;
    private UISystem? _ui;
    private SandboxThemeAssets? _theme;
    private TextureAsset? _orbTexture;
    private TextureAsset? _ballTexture;
    private Entity? _pivot;
    private Entity? _rotatingSprite;

    public string Name => "showcase";

    public string Controls => "WASD/arrows pan, wheel zoom, Space play tone, Escape quit.";

    public Scene Scene { get; } = new("Showcase");

    public Camera2D Camera { get; } = new() { Position = Vector2.Zero, OrthographicSize = 6f };

    public bool EnableFreeCamera => true;

    public ShowcaseDemo()
    {
        _scheduler.Add(
            SceneSystemPhase.FixedUpdate, 0, "Physics",
            context => _physicsSystem.Step(Scene, context.DeltaSeconds));
        _scheduler.Add(
            SceneSystemPhase.VariableUpdate, 10, "SpriteAnimation",
            context => _animationSystem.Update(Scene, context.DeltaSeconds));
    }

    public void Initialize(AssetManager assets, IAudioDevice? audioDevice, IGraphicsDevice device, ILogger logger)
    {
        _logger = logger;
        _theme = new SandboxThemeAssets(device);

        const string texturePath = "Assets/sandbox-sprite.png";
        _spriteTextureHandle = assets.Load<TextureAsset>(texturePath);
        var textureAsset = _spriteTextureHandle.Asset;
        logger.LogInformation($"Loaded sprite texture '{texturePath}' ({textureAsset.Width}x{textureAsset.Height}).");

        const string spritesheetPath = "Assets/sandbox-spritesheet.png";
        _spritesheetTextureHandle = assets.Load<TextureAsset>(spritesheetPath);
        var spritesheetAsset = _spritesheetTextureHandle.Asset;
        logger.LogInformation($"Loaded spritesheet '{spritesheetPath}' ({spritesheetAsset.Width}x{spritesheetAsset.Height}).");

        const string tonePath = "Assets/Audio/sandbox-tone.wav";
        _toneClipHandle = assets.Load<AudioClip>(tonePath);
        var toneClip = _toneClipHandle.Asset;
        logger.LogInformation(
            $"Loaded audio clip '{tonePath}' ({toneClip.SampleRate} Hz, {toneClip.ChannelCount} ch, {toneClip.Duration.TotalSeconds:0.00} s).");

        if (audioDevice is { IsInitialized: true })
        {
            _toneSource = audioDevice.CreateSource(toneClip);
            _toneSource.Volume = 0.6f;
        }

        _fontHandle = assets.Load<FontFace>("Assets/Fonts/Lato-Regular.ttf");
        _textRenderer = new TextRenderer(device, logger);
        _ui = new UISystem(device, _textRenderer, logger);

        // Themed orb/ball markers (procedural circle markers, 4x supersampled by the generator).
        _orbTexture = ProceduralTextures.CreateTexture(device, ProceduralTextureKind.MarkerCircle, new ProceduralTextureOptions
        {
            Width = 64,
            Height = 64,
            PrimaryColor = SandboxTheme.Primary,
            AccentColor = SandboxTheme.PrimaryPressed,
            LineWidth = 3,
            Filter = TextureFilter.Linear,
        });
        _ballTexture = ProceduralTextures.CreateTexture(device, ProceduralTextureKind.MarkerCircle, new ProceduralTextureOptions
        {
            Width = 64,
            Height = 64,
            PrimaryColor = SandboxTheme.Info,
            AccentColor = SandboxTheme.InfoText,
            LineWidth = 3,
            Filter = TextureFilter.Linear,
        });

        BuildScene(textureAsset, spritesheetAsset);
        BuildHud(_fontHandle.Asset);

        logger.LogInformation(
            $"Showcase ready: {Scene.EntityCount} entities, themed HUD with {_ui.Viewports.Count} viewports.");
    }

    public void OnFixedUpdate(float fixedDeltaSeconds)
    {
        _scheduler.Run(Scene, SceneSystemPhase.FixedUpdate, fixedDeltaSeconds);
    }

    public void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize)
    {
        if (input.WasKeyPressed(Key.Space) && _toneSource is not null)
        {
            _toneSource.Stop();
            _toneSource.Play();
            _logger?.LogInformation("Space pressed; playing audio tone.");
        }

        _pivot?.Transform.LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, totalSeconds * 0.7f);
        _rotatingSprite?.Transform.LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -totalSeconds * 0.4f);

        _scheduler.Run(Scene, SceneSystemPhase.VariableUpdate, deltaSeconds, totalSeconds);
        _ui?.Update(input, viewportSize, deltaSeconds);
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
        _orbTexture?.Dispose();
        _orbTexture = null;
        _ballTexture?.Dispose();
        _ballTexture = null;

        _toneSource?.Dispose();
        _toneSource = null;
        _toneClipHandle?.Dispose();
        _toneClipHandle = null;
        _spritesheetTextureHandle?.Dispose();
        _spritesheetTextureHandle = null;
        _spriteTextureHandle?.Dispose();
        _spriteTextureHandle = null;
        _fontHandle?.Dispose();
        _fontHandle = null;
        _physicsSystem.Dispose();
    }

    private void BuildScene(TextureAsset spriteTexture, TextureAsset spritesheetAsset)
    {
        if (_theme is null || _orbTexture is null || _ballTexture is null)
        {
            throw new InvalidOperationException("Showcase theme/textures must be initialized before building the scene.");
        }

        // Flat light canvas backdrop (world pass, behind everything; no gradients).
        var backdrop = Scene.CreateEntity("Backdrop");
        var backdropSprite = backdrop.AddComponent<SpriteRenderer>();
        backdropSprite.Color = SandboxTheme.Canvas;
        backdropSprite.Size = new Vector2(400f, 400f);
        backdropSprite.SortingOrder = -100;

        // Spritesheet-animated sprite (4 horizontal 64x64 frames, ~0.15 s each, looping).
        var animated = Scene.CreateEntity("AnimatedSprite");
        animated.Transform.LocalPosition = new Vector3(-4.6f, -1.9f, 0f);
        var animatedSprite = animated.AddComponent<SpriteRenderer>();
        animatedSprite.Texture = spritesheetAsset.Texture;
        animatedSprite.Size = new Vector2(2.1f, 2.1f);
        animatedSprite.Color = Color.White;
        var animator = animated.AddComponent<SpriteAnimator>();
        animator.Play(new SpriteAnimationClip(
        [
            new SpriteAnimationFrame(new TextureRegion(0, 0, 64, 64), 0.15f),
            new SpriteAnimationFrame(new TextureRegion(64, 0, 64, 64), 0.15f),
            new SpriteAnimationFrame(new TextureRegion(128, 0, 64, 64), 0.15f),
            new SpriteAnimationFrame(new TextureRegion(192, 0, 64, 64), 0.15f),
        ], loop: true));

        // Center textured sprite, slowly counter-rotating.
        _rotatingSprite = Scene.CreateEntity("TexturedSprite");
        _rotatingSprite.Transform.LocalPosition = new Vector3(0f, 0.5f, 0f);
        _rotatingSprite.Transform.LocalScale = Vector3.One * 1.1f;
        var sprite = _rotatingSprite.AddComponent<SpriteRenderer>();
        sprite.Texture = spriteTexture.Texture;
        sprite.Size = new Vector2(2.3f, 2.3f);
        sprite.Color = Color.White;

        // Orbiting orb using the transform hierarchy: Pivot -> OrbitingOrb.
        _pivot = Scene.CreateEntity("Pivot");
        _pivot.Transform.LocalPosition = new Vector3(0f, 0.5f, 0f);
        var orbiting = Scene.CreateEntity("OrbitingOrb");
        orbiting.Transform.SetParent(_pivot.Transform);
        orbiting.Transform.LocalPosition = new Vector3(3.5f, 0f, 0f);
        var orbitingSprite = orbiting.AddComponent<SpriteRenderer>();
        orbitingSprite.Texture = _orbTexture.Texture;
        orbitingSprite.Size = new Vector2(1.15f, 1.15f);

        // Physics floor with a subtle accent top edge.
        var floor = Scene.CreateEntity("PhysicsFloor");
        floor.Transform.LocalPosition = new Vector3(0f, -5.2f, 0f);
        var floorSprite = floor.AddComponent<SpriteRenderer>();
        floorSprite.Size = new Vector2(16f, 0.4f);
        floorSprite.Color = SandboxTheme.Border;
        floor.AddComponent<Rigidbody2D>().Type = BodyType.Static;
        floor.AddComponent<BoxCollider2D>().Size = new Vector2(16f, 0.4f);

        var floorEdge = Scene.CreateEntity("PhysicsFloorEdge");
        floorEdge.Transform.LocalPosition = new Vector3(0f, -4.97f, 0f);
        var floorEdgeSprite = floorEdge.AddComponent<SpriteRenderer>();
        floorEdgeSprite.Size = new Vector2(16f, 0.05f);
        floorEdgeSprite.Color = SandboxTheme.Primary;
        floorEdgeSprite.SortingOrder = 1;

        // Dynamic crate (physics box).
        var crate = Scene.CreateEntity("PhysicsCrate");
        crate.Transform.LocalPosition = new Vector3(5.4f, 4.2f, 0f);
        var crateSprite = crate.AddComponent<SpriteRenderer>();
        crateSprite.Size = new Vector2(1.1f, 1.1f);
        crateSprite.Color = SandboxTheme.Warning;
        var crateBody = crate.AddComponent<Rigidbody2D>();
        crateBody.AngularVelocity = 0.8f;
        crateBody.LinearDamping = 0.05f;
        var crateCollider = crate.AddComponent<BoxCollider2D>();
        crateCollider.Size = new Vector2(1.1f, 1.1f);
        crateCollider.Restitution = 0.3f;
        crateCollider.Friction = 0.6f;

        // Dynamic ball (physics circle with procedurally shaped orb texture).
        var ball = Scene.CreateEntity("PhysicsBall");
        ball.Transform.LocalPosition = new Vector3(-5.4f, 3.8f, 0f);
        var ballSprite = ball.AddComponent<SpriteRenderer>();
        ballSprite.Texture = _ballTexture.Texture;
        ballSprite.Size = new Vector2(1.05f, 1.05f);
        ball.AddComponent<Rigidbody2D>();
        var ballCollider = ball.AddComponent<CircleCollider2D>();
        ballCollider.Radius = 0.5f;
        ballCollider.Restitution = 0.6f;
        ballCollider.Friction = 0.4f;
    }

    private void BuildHud(FontFace font)
    {
        if (_ui is null || _theme is null)
        {
            throw new InvalidOperationException("UI system and theme must be initialized before building the HUD.");
        }

        var theme = _theme;

        // Top-left title card.
        var titleViewport = SandboxUi.AddViewport(
            _ui, "ShowcaseTitle", Vector2.Zero, Vector2.Zero, new Vector2(16f, 16f), new Vector2(316f, 112f), 0);
        var titleCard = SandboxUi.AddPanel(titleViewport, theme);
        SandboxUi.AddOverline(titleCard, font, "01 / BERYL SANDBOX", new Vector2(16f, 12f), new Vector2(200f, 12f));
        SandboxUi.AddTag(titleCard, font, theme, "DEMO", new Vector2(222f, 8f), new Vector2(62f, 20f), SandboxTagTone.Info);
        SandboxUi.AddLabel(
            titleCard, font, "2D Capability Showcase", new Vector2(16f, 27f), new Vector2(268f, 28f), SandboxTheme.FontDisplay, SandboxTheme.TextPrimary);
        SandboxUi.AddLabel(
            titleCard, font, "SPRITES / ANIMATION / PHYSICS / AUDIO", new Vector2(16f, 58f), new Vector2(268f, 16f), SandboxTheme.FontCaption, SandboxTheme.TextSecondary);
        SandboxUi.AddLabel(
            titleCard, font, "TRANSFORM HIERARCHY / CONTACT EVENTS / LOOPING AUDIO", new Vector2(16f, 78f), new Vector2(268f, 14f), SandboxTheme.FontMicro, SandboxTheme.TextSecondary);

        // Top-right controls card.
        var controlsViewport = SandboxUi.AddViewport(
            _ui, "ShowcaseControls", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-362f, 16f), new Vector2(-16f, 62f), 1);
        var controlsCard = SandboxUi.AddPanel(controlsViewport, theme);
        SandboxUi.AddLabel(
            controlsCard,
            font,
            "SPACE PLAY TONE / WASD PAN / WHEEL ZOOM / ESC QUIT",
            new Vector2(16f, 0f),
            new Vector2(314f, 46f),
            9.5f,
            SandboxTheme.TextSecondary,
            TextHorizontalAlignment.Center,
            TextVerticalAlignment.Middle);
    }
}
