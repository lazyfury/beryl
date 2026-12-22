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

namespace Sandbox.Game;

/// <summary>
/// Phase 7 demo application: shows a rotating textured sprite, a spritesheet-animated sprite driven
/// by <see cref="SpriteAnimationSystem"/>, an orbiting child sprite, static colored quads, a physics
/// demo (static floor + falling crate and ball) stepped by <see cref="PhysicsSystem"/> inside
/// <see cref="IApplication.OnFixedUpdate"/>, and plays a WAV tone when Space is pressed (if an audio
/// device is available); textures/spritesheet/audio clips are loaded through the shared
/// <see cref="AssetManager"/> cache. Supports WASD/arrow-key camera panning, mouse-wheel zoom, and
/// Escape to request shutdown.
/// </summary>
internal sealed class SandboxApplication : IApplication, IDisposable
{
    private const float MinOrthographicSize = 2f;
    private const float MaxOrthographicSize = 20f;
    private const float ZoomStepPerScrollUnit = 0.5f;
    private const float PanSpeedFactor = 0.75f;

    private readonly ILogger _logger;
    private readonly Scene _scene;
    private readonly IInputState _input;
    private readonly AssetManager _assets;
    private readonly IAudioDevice? _audioDevice;
    private readonly SpriteAnimationSystem _animationSystem = new();
    private readonly PhysicsSystem _physicsSystem = new();
    private readonly Renderer2D _renderer;
    private readonly Camera2D _camera = new() { Position = Vector2.Zero, OrthographicSize = 6f };
    private readonly int? _exitAfterFrames;
    private readonly Action? _requestStop;

    private AssetHandle<TextureAsset>? _spriteTextureHandle;
    private AssetHandle<TextureAsset>? _spritesheetTextureHandle;
    private AssetHandle<AudioClip>? _toneClipHandle;
    private IAudioSource? _toneSource;
    private Entity? _pivot;
    private Entity? _rotatingSprite;
    private int _updateCount;
    private int _fixedUpdateCount;
    private bool _disposed;

    /// <summary>Creates the sandbox application and its renderer.</summary>
    /// <param name="device">Initialized graphics device (context current).</param>
    /// <param name="scene">Scene owned by the composition root.</param>
    /// <param name="input">Frame input state advanced by the runtime each frame.</param>
    /// <param name="assets">Asset manager with registered texture and WAV loaders.</param>
    /// <param name="audioDevice">Initialized audio device, or <see langword="null"/> when audio is unavailable.</param>
    /// <param name="logger">Logger for lifecycle diagnostics.</param>
    /// <param name="exitAfterFrames">Optional smoke-test frame limit.</param>
    /// <param name="requestStop">Callback used to request runtime stop.</param>
    public SandboxApplication(
        IGraphicsDevice device,
        Scene scene,
        IInputState input,
        AssetManager assets,
        IAudioDevice? audioDevice,
        ILogger logger,
        int? exitAfterFrames = null,
        Action? requestStop = null)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(logger);

        _scene = scene;
        _input = input;
        _assets = assets;
        _audioDevice = audioDevice;
        _logger = logger;
        _exitAfterFrames = exitAfterFrames;
        _requestStop = requestStop;
        _renderer = new Renderer2D(device, logger);
    }

    /// <inheritdoc />
    public void OnStart()
    {
        _logger.LogInformation("Sandbox application started.");
        _logger.LogInformation("Controls: WASD/arrows pan, mouse wheel zoom, Space play tone, Escape quit.");

        const string texturePath = "Assets/sandbox-sprite.png";
        _spriteTextureHandle = _assets.Load<TextureAsset>(texturePath);
        var textureAsset = _spriteTextureHandle.Asset;

        _logger.LogInformation($"Loaded sprite texture '{texturePath}' ({textureAsset.Width}x{textureAsset.Height}).");

        const string spritesheetPath = "Assets/sandbox-spritesheet.png";
        _spritesheetTextureHandle = _assets.Load<TextureAsset>(spritesheetPath);
        var spritesheetAsset = _spritesheetTextureHandle.Asset;
        _logger.LogInformation($"Loaded spritesheet '{spritesheetPath}' ({spritesheetAsset.Width}x{spritesheetAsset.Height}).");

        const string tonePath = "Assets/Audio/sandbox-tone.wav";
        _toneClipHandle = _assets.Load<AudioClip>(tonePath);
        var toneClip = _toneClipHandle.Asset;
        _logger.LogInformation(
            $"Loaded audio clip '{tonePath}' ({toneClip.SampleRate} Hz, {toneClip.ChannelCount} ch, {toneClip.Duration.TotalSeconds:0.00} s).");

        if (_audioDevice is { IsInitialized: true })
        {
            _toneSource = _audioDevice.CreateSource(toneClip);
            _toneSource.Volume = 0.6f;
        }

        // Spritesheet-animated sprite (4 horizontal 64x64 frames, ~0.15 s each, looping).
        var animated = _scene.CreateEntity("AnimatedSprite");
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
        _rotatingSprite = _scene.CreateEntity("TexturedSprite");
        _rotatingSprite.Transform.LocalScale = Vector3.One * 1.5f;
        var sprite = _rotatingSprite.AddComponent<SpriteRenderer>();
        sprite.Texture = textureAsset.Texture;
        sprite.Size = new Vector2(2.4f, 2.4f);
        sprite.Color = Color.White;

        // Orbiting colored quad using the transform hierarchy: Pivot -> OrbitingQuad.
        _pivot = _scene.CreateEntity("Pivot");
        var orbiting = _scene.CreateEntity("OrbitingQuad");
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
        var floor = _scene.CreateEntity("PhysicsFloor");
        floor.Transform.LocalPosition = new Vector3(0f, -5.5f, 0f);
        var floorSprite = floor.AddComponent<SpriteRenderer>();
        floorSprite.Size = new Vector2(16f, 0.5f);
        floorSprite.Color = Color.FromBytes(70, 82, 104);
        floor.AddComponent<Rigidbody2D>().Type = BodyType.Static;
        floor.AddComponent<BoxCollider2D>().Size = new Vector2(16f, 0.5f);

        var crate = _scene.CreateEntity("PhysicsCrate");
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

        var ball = _scene.CreateEntity("PhysicsBall");
        ball.Transform.LocalPosition = new Vector3(-5.5f, 3.5f, 0f);
        var ballSprite = ball.AddComponent<SpriteRenderer>();
        ballSprite.Size = new Vector2(1f, 1f);
        ballSprite.Color = Color.FromBytes(110, 220, 240);
        ball.AddComponent<Rigidbody2D>();
        var ballCollider = ball.AddComponent<CircleCollider2D>();
        ballCollider.Radius = 0.5f;
        ballCollider.Restitution = 0.6f;
        ballCollider.Friction = 0.4f;

        _logger.LogInformation($"Scene '{_scene.Name}' populated with {_scene.EntityCount} entities.");
    }

    /// <inheritdoc />
    public void OnFixedUpdate(TimeSpan fixedDelta)
    {
        _fixedUpdateCount++;
        _physicsSystem.Step(_scene, (float)fixedDelta.TotalSeconds);
    }

    /// <inheritdoc />
    public void OnUpdate(GameTime time)
    {
        _updateCount++;
        UpdateCamera(time);
        _animationSystem.Update(_scene, (float)time.DeltaTime.TotalSeconds);

        if (_input.WasKeyPressed(Key.Space) && _toneSource is not null)
        {
            _toneSource.Stop();
            _toneSource.Play();
            _logger.LogInformation("Space pressed; playing audio tone.");
        }

        if (_input.WasKeyPressed(Key.Escape))
        {
            _logger.LogInformation("Escape pressed; requesting stop.");
            _requestStop?.Invoke();
        }

        var seconds = (float)time.TotalTime.TotalSeconds;

        if (_pivot is not null)
        {
            _pivot.Transform.LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, seconds * 0.7f);
        }

        if (_rotatingSprite is not null)
        {
            _rotatingSprite.Transform.LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -seconds * 0.4f);
        }

        if (_exitAfterFrames is { } limit && _updateCount >= limit)
        {
            _logger.LogInformation(
                $"Smoke-test frame limit reached ({limit}); requesting stop. " +
                $"updates={_updateCount}, fixedUpdates={_fixedUpdateCount}, totalTime={time.TotalTime}.");
            _requestStop?.Invoke();
        }
    }

    /// <inheritdoc />
    public void OnRender(GameTime time)
    {
        _renderer.Begin(_camera);

        foreach (var entity in _scene.Entities)
        {
            if (entity.TryGetComponent<SpriteRenderer>(out var sprite) && sprite is not null)
            {
                _renderer.DrawSprite(entity.Transform.WorldMatrix, sprite.Size, sprite.Texture, sprite.Color, sprite.SourceRegion);
            }
        }

        _renderer.End();
    }

    /// <inheritdoc />
    public void OnStop() => _logger.LogInformation("Sandbox application stopping.");

    /// <summary>
    /// Releases GPU resources owned by the application (texture, renderer) while the graphics
    /// context is still current, before the graphics device is disposed.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _logger.LogInformation("Disposing sandbox rendering resources.");

        _spriteTextureHandle?.Dispose();
        _spriteTextureHandle = null;
        _spritesheetTextureHandle?.Dispose();
        _spritesheetTextureHandle = null;

        _toneSource?.Dispose();
        _toneSource = null;
        _toneClipHandle?.Dispose();
        _toneClipHandle = null;

        _physicsSystem.Dispose();
        _renderer.Dispose();
    }

    private void UpdateCamera(GameTime time)
    {
        var pan = Vector2.Zero;

        if (_input.IsKeyDown(Key.A) || _input.IsKeyDown(Key.Left))
        {
            pan.X -= 1f;
        }

        if (_input.IsKeyDown(Key.D) || _input.IsKeyDown(Key.Right))
        {
            pan.X += 1f;
        }

        if (_input.IsKeyDown(Key.W) || _input.IsKeyDown(Key.Up))
        {
            pan.Y += 1f;
        }

        if (_input.IsKeyDown(Key.S) || _input.IsKeyDown(Key.Down))
        {
            pan.Y -= 1f;
        }

        if (pan != Vector2.Zero)
        {
            pan = Vector2.Normalize(pan);
            var panSpeed = _camera.OrthographicSize * PanSpeedFactor;
            _camera.Position += pan * panSpeed * (float)time.DeltaTime.TotalSeconds;
        }

        var scroll = _input.ScrollDelta.Y;
        if (scroll != 0f)
        {
            _camera.OrthographicSize = Math.Clamp(
                _camera.OrthographicSize - (scroll * ZoomStepPerScrollUnit),
                MinOrthographicSize,
                MaxOrthographicSize);
        }
    }

    private void AddColoredQuad(string name, Vector3 position, Vector2 size, Color color)
    {
        var entity = _scene.CreateEntity(name);
        entity.Transform.LocalPosition = position;
        var sprite = entity.AddComponent<SpriteRenderer>();
        sprite.Size = size;
        sprite.Color = color;
    }
}
