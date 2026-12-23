using System.Numerics;
using Engine.Animation;
using Engine.Assets;
using Engine.Audio;
using Engine.Core;
using Engine.Graphics;
using Engine.Input;
using Engine.Mathematics;
using Engine.Physics;
using Engine.Rendering;
using Engine.Scene;

namespace Sandbox.Game.Demos;

/// <summary>
/// Full capability showcase: textured sprite, spritesheet animation, transform hierarchy orbit,
/// static colored quads, physics floor/crate/ball and a Space-triggered audio tone.
/// </summary>
internal sealed class ShowcaseDemo : IDemo
{
    private readonly SpriteAnimationSystem _animationSystem = new();
    private readonly PhysicsSystem _physicsSystem = new();

    private ILogger? _logger;
    private AssetHandle<TextureAsset>? _spriteTextureHandle;
    private AssetHandle<TextureAsset>? _spritesheetTextureHandle;
    private AssetHandle<AudioClip>? _toneClipHandle;
    private IAudioSource? _toneSource;
    private Entity? _pivot;
    private Entity? _rotatingSprite;

    public string Name => "showcase";

    public string Controls => "WASD/arrows pan, wheel zoom, Space play tone, Escape quit.";

    public Scene Scene { get; } = new("Showcase");

    public Camera2D Camera { get; } = new() { Position = Vector2.Zero, OrthographicSize = 6f };

    public bool EnableFreeCamera => true;

    public void Initialize(AssetManager assets, IAudioDevice? audioDevice, IGraphicsDevice device, ILogger logger)
    {
        _logger = logger;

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

        // Spritesheet-animated sprite (4 horizontal 64x64 frames, ~0.15 s each, looping).
        var animated = Scene.CreateEntity("AnimatedSprite");
        animated.Transform.LocalPosition = new Vector3(0f, -4f, 0f);
        var animatedSprite = animated.AddComponent<SpriteRenderer>();
        animatedSprite.Texture = spritesheetAsset.Texture;
        animatedSprite.Size = new Vector2(2f, 2f);
        animatedSprite.Color = Color.White;
        var animator = animated.AddComponent<SpriteAnimator>();
        animator.Play(new SpriteAnimationClip(
        [
            new SpriteAnimationFrame(new TextureRegion(0, 0, 64, 64), 0.15f),
            new SpriteAnimationFrame(new TextureRegion(64, 0, 64, 64), 0.15f),
            new SpriteAnimationFrame(new TextureRegion(128, 0, 64, 64), 0.15f),
            new SpriteAnimationFrame(new TextureRegion(192, 0, 64, 64), 0.15f),
        ], loop: true));

        // Center textured sprite, slowly rotating.
        _rotatingSprite = Scene.CreateEntity("TexturedSprite");
        _rotatingSprite.Transform.LocalScale = Vector3.One * 1.5f;
        var sprite = _rotatingSprite.AddComponent<SpriteRenderer>();
        sprite.Texture = textureAsset.Texture;
        sprite.Size = new Vector2(2.4f, 2.4f);
        sprite.Color = Color.White;

        // Orbiting colored quad using the transform hierarchy: Pivot -> OrbitingQuad.
        _pivot = Scene.CreateEntity("Pivot");
        var orbiting = Scene.CreateEntity("OrbitingQuad");
        orbiting.Transform.SetParent(_pivot.Transform);
        orbiting.Transform.LocalPosition = new Vector3(4f, 0f, 0f);
        var orbitingSprite = orbiting.AddComponent<SpriteRenderer>();
        orbitingSprite.Size = new Vector2(1.2f, 1.2f);
        orbitingSprite.Color = Color.FromBytes(240, 170, 60);

        // Static colored quads for reference.
        AddColoredQuad("RedQuad", new Vector3(-4f, 2.6f, 0f), new Vector2(1.4f, 1.4f), Color.FromBytes(225, 80, 80));
        AddColoredQuad("GreenQuad", new Vector3(4f, 2.6f, 0f), new Vector2(1.4f, 1.4f), Color.FromBytes(90, 200, 130));
        AddColoredQuad("BlueQuad", new Vector3(-4f, -2.6f, 0f), new Vector2(1.4f, 1.4f), Color.FromBytes(90, 150, 235));
        AddColoredQuad("PurpleQuad", new Vector3(4f, -2.6f, 0f), new Vector2(1.4f, 1.4f), Color.FromBytes(170, 100, 220));

        // Physics demo: static floor plus a dynamic crate and ball (stepped in OnFixedUpdate).
        var floor = Scene.CreateEntity("PhysicsFloor");
        floor.Transform.LocalPosition = new Vector3(0f, -5.5f, 0f);
        var floorSprite = floor.AddComponent<SpriteRenderer>();
        floorSprite.Size = new Vector2(16f, 0.5f);
        floorSprite.Color = Color.FromBytes(70, 82, 104);
        floor.AddComponent<Rigidbody2D>().Type = BodyType.Static;
        floor.AddComponent<BoxCollider2D>().Size = new Vector2(16f, 0.5f);

        var crate = Scene.CreateEntity("PhysicsCrate");
        crate.Transform.LocalPosition = new Vector3(5.5f, 4.5f, 0f);
        var crateSprite = crate.AddComponent<SpriteRenderer>();
        crateSprite.Size = new Vector2(1.2f, 1.2f);
        crateSprite.Color = Color.FromBytes(230, 190, 120);
        var crateBody = crate.AddComponent<Rigidbody2D>();
        crateBody.AngularVelocity = 0.8f;
        crateBody.LinearDamping = 0.05f;
        var crateCollider = crate.AddComponent<BoxCollider2D>();
        crateCollider.Size = new Vector2(1.2f, 1.2f);
        crateCollider.Restitution = 0.3f;
        crateCollider.Friction = 0.6f;

        var ball = Scene.CreateEntity("PhysicsBall");
        ball.Transform.LocalPosition = new Vector3(-5.5f, 3.5f, 0f);
        var ballSprite = ball.AddComponent<SpriteRenderer>();
        ballSprite.Size = new Vector2(1f, 1f);
        ballSprite.Color = Color.FromBytes(110, 220, 240);
        ball.AddComponent<Rigidbody2D>();
        var ballCollider = ball.AddComponent<CircleCollider2D>();
        ballCollider.Radius = 0.5f;
        ballCollider.Restitution = 0.6f;
        ballCollider.Friction = 0.4f;
    }

    public void OnFixedUpdate(float fixedDeltaSeconds)
    {
        _physicsSystem.Step(Scene, fixedDeltaSeconds);
    }

    public void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize)
    {
        if (input.WasKeyPressed(Key.Space) && _toneSource is not null)
        {
            _toneSource.Stop();
            _toneSource.Play();
            _logger?.LogInformation("Space pressed; playing audio tone.");
        }

        if (_pivot is not null)
        {
            _pivot.Transform.LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, totalSeconds * 0.7f);
        }

        if (_rotatingSprite is not null)
        {
            _rotatingSprite.Transform.LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -totalSeconds * 0.4f);
        }

        _animationSystem.Update(Scene, deltaSeconds);
    }

    public void OnRender3D()
    {
    }

    public void OnRenderWorld(Renderer2D renderer)
    {
    }

    public void OnRenderScreen(Renderer2D renderer, Vector2 viewportSize)
    {
    }

    public void OnRenderComplete(Renderer2DStats stats)
    {
    }

    public void Dispose()
    {
        _toneSource?.Dispose();
        _toneSource = null;
        _toneClipHandle?.Dispose();
        _toneClipHandle = null;
        _spritesheetTextureHandle?.Dispose();
        _spritesheetTextureHandle = null;
        _spriteTextureHandle?.Dispose();
        _spriteTextureHandle = null;
        _physicsSystem.Dispose();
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
