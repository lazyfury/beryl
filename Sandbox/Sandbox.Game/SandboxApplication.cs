using System.Numerics;
using Engine.Assets;
using Engine.Core;
using Engine.Graphics;
using Engine.Input;
using Engine.Mathematics;
using Engine.Rendering;
using Engine.Scene;

namespace Sandbox.Game;

/// <summary>
/// Phase 3 demo application: shows the Phase 2B scene (rotating textured sprite, orbiting child
/// sprite, static colored quads) rendered through <see cref="Renderer2D"/>, with WASD/arrow-key
/// camera panning, mouse-wheel zoom, and Escape to request shutdown.
/// </summary>
internal sealed class SandboxApplication : IApplication, IDisposable
{
    private const float MinOrthographicSize = 2f;
    private const float MaxOrthographicSize = 20f;
    private const float ZoomStepPerScrollUnit = 0.5f;
    private const float PanSpeedFactor = 0.75f;

    private readonly IGraphicsDevice _device;
    private readonly ILogger _logger;
    private readonly Scene _scene;
    private readonly IInputState _input;
    private readonly Renderer2D _renderer;
    private readonly Camera2D _camera = new() { Position = Vector2.Zero, OrthographicSize = 6f };
    private readonly int? _exitAfterFrames;
    private readonly Action? _requestStop;

    private ITexture? _spriteTexture;
    private Entity? _pivot;
    private Entity? _rotatingSprite;
    private int _updateCount;
    private int _fixedUpdateCount;
    private bool _disposed;

    /// <summary>Creates the sandbox application and its renderer.</summary>
    /// <param name="device">Initialized graphics device (context current).</param>
    /// <param name="scene">Scene owned by the composition root.</param>
    /// <param name="input">Frame input state advanced by the runtime each frame.</param>
    /// <param name="logger">Logger for lifecycle diagnostics.</param>
    /// <param name="exitAfterFrames">Optional smoke-test frame limit.</param>
    /// <param name="requestStop">Callback used to request runtime stop.</param>
    public SandboxApplication(
        IGraphicsDevice device,
        Scene scene,
        IInputState input,
        ILogger logger,
        int? exitAfterFrames = null,
        Action? requestStop = null)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(logger);

        _device = device;
        _scene = scene;
        _input = input;
        _logger = logger;
        _exitAfterFrames = exitAfterFrames;
        _requestStop = requestStop;
        _renderer = new Renderer2D(device, logger);
    }

    /// <inheritdoc />
    public void OnStart()
    {
        _logger.LogInformation("Sandbox application started.");
        _logger.LogInformation("Controls: WASD/arrows pan, mouse wheel zoom, Escape quit.");

        var texturePath = Path.Combine(AppContext.BaseDirectory, "Assets", "sandbox-sprite.png");
        var image = ImageLoader.Load(texturePath);

        _spriteTexture = _device.CreateTexture(new TextureDescription
        {
            Width = image.Width,
            Height = image.Height,
            Pixels = image.RgbaPixels,
            Filter = TextureFilter.Linear,
        });

        _logger.LogInformation($"Loaded sprite texture '{texturePath}' ({image.Width}x{image.Height}).");

        // Center textured sprite, slowly rotating.
        _rotatingSprite = _scene.CreateEntity("TexturedSprite");
        _rotatingSprite.Transform.LocalScale = Vector3.One * 1.5f;
        var sprite = _rotatingSprite.AddComponent<SpriteRenderer>();
        sprite.Texture = _spriteTexture;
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

        _logger.LogInformation($"Scene '{_scene.Name}' populated with {_scene.EntityCount} entities.");
    }

    /// <inheritdoc />
    public void OnFixedUpdate(TimeSpan fixedDelta) => _fixedUpdateCount++;

    /// <inheritdoc />
    public void OnUpdate(GameTime time)
    {
        _updateCount++;
        UpdateCamera(time);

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
                _renderer.DrawSprite(entity.Transform.WorldMatrix, sprite.Size, sprite.Texture, sprite.Color);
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

        _spriteTexture?.Dispose();
        _spriteTexture = null;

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
