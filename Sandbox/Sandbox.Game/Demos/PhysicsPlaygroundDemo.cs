using System.Numerics;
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
/// Physics playground: a kinematic player box controlled with WASD/arrows pushes dynamic crates and
/// balls inside a walled arena; Space spawns alternating crates/circles (with audio tone) and old
/// spawns are despawned to exercise physics body cleanup.
/// </summary>
internal sealed class PhysicsPlaygroundDemo : IDemo
{
    private const float PlayerSpeed = 7f;
    private const float MinX = -7.4f;
    private const float MaxX = 7.4f;
    private const float MinY = -4.2f;
    private const float MaxY = 4.2f;
    private const int MaxSpawnedBodies = 60;

    private readonly PhysicsSystem _physicsSystem = new();
    private readonly Queue<Entity> _spawned = new();

    private ILogger? _logger;
    private IAudioSource? _toneSource;
    private AssetHandle<AudioClip>? _toneClipHandle;
    private Entity? _player;
    private Rigidbody2D? _playerBody;
    private int _spawnCount;
    private int _collisionCooldown;
    private bool _firstContactLogged;

    public string Name => "physics";

    public string Controls => "WASD/arrows move kinematic player, Left click spawn at cursor, Space spawn at top, Escape quit.";

    public Scene Scene { get; } = new("PhysicsPlayground");

    public Camera2D Camera { get; } = new() { Position = Vector2.Zero, OrthographicSize = 6.2f };

    public bool EnableFreeCamera => false;

    public void Initialize(AssetManager assets, IAudioDevice? audioDevice, IGraphicsDevice device, ILogger logger)
    {
        _logger = logger;

        // Arena: floor and side walls (static bodies with visible sprites).
        AddStaticBox("Floor", new Vector3(0f, -5.5f, 0f), new Vector2(18f, 0.5f), Color.FromBytes(70, 82, 104));
        AddStaticBox("LeftWall", new Vector3(-8.75f, 0f, 0f), new Vector2(0.5f, 12f), Color.FromBytes(60, 70, 90));
        AddStaticBox("RightWall", new Vector3(8.75f, 0f, 0f), new Vector2(0.5f, 12f), Color.FromBytes(60, 70, 90));

        // Kinematic player box controlled by input.
        _player = Scene.CreateEntity("Player");
        _player.Transform.LocalPosition = new Vector3(-5.5f, 0f, 0f);
        var playerSprite = _player.AddComponent<SpriteRenderer>();
        playerSprite.Size = new Vector2(1.2f, 1.2f);
        playerSprite.Color = Color.FromBytes(110, 220, 240);
        _playerBody = _player.AddComponent<Rigidbody2D>();
        _playerBody.Type = BodyType.Kinematic;
        _player.AddComponent<BoxCollider2D>().Size = new Vector2(1.2f, 1.2f);

        // Initial crate stack.
        for (var index = 0; index < 6; index++)
        {
            var x = 2.2f + (index % 2 == 0 ? -0.04f : 0.04f) * index;
            AddDynamicBox("StackCrate" + index, new Vector3(x, -4.7f + (index * 1.04f), 0f), new Vector2(1f, 1f), CrateColor(index));
        }

        // Initial bouncing balls.
        AddDynamicCircle("BallA", new Vector3(-2.2f, 3.4f, 0f), 0.5f, Color.FromBytes(120, 180, 255), 0.55f);
        AddDynamicCircle("BallB", new Vector3(-1.0f, 4.2f, 0f), 0.55f, Color.FromBytes(255, 120, 150), 0.6f);
        AddDynamicCircle("BallC", new Vector3(0.4f, 3.0f, 0f), 0.45f, Color.FromBytes(150, 230, 130), 0.5f);
        AddDynamicCircle("BallD", new Vector3(1.7f, 4.0f, 0f), 0.5f, Color.FromBytes(210, 160, 255), 0.65f);

        const string tonePath = "Assets/Audio/sandbox-tone.wav";
        _toneClipHandle = assets.Load<AudioClip>(tonePath);

        if (audioDevice is { IsInitialized: true })
        {
            _toneSource = audioDevice.CreateSource(_toneClipHandle.Asset);
            _toneSource.Volume = 0.5f;
        }

        _physicsSystem.ContactBegun += OnContactBegun;

        logger.LogInformation(
            $"PhysicsPlayground ready: {Scene.EntityCount} entities (kinematic player, stack, balls); tone loaded; contact events subscribed.");
    }

    public void OnFixedUpdate(float fixedDeltaSeconds)
    {
        if (_collisionCooldown > 0)
        {
            _collisionCooldown--;
        }

        _physicsSystem.Step(Scene, fixedDeltaSeconds);
    }

    public void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize)
    {
        if (_player is not null && _playerBody is not null)
        {
            var direction = Vector2.Zero;

            if (input.IsKeyDown(Key.A) || input.IsKeyDown(Key.Left))
            {
                direction.X -= 1f;
            }

            if (input.IsKeyDown(Key.D) || input.IsKeyDown(Key.Right))
            {
                direction.X += 1f;
            }

            if (input.IsKeyDown(Key.W) || input.IsKeyDown(Key.Up))
            {
                direction.Y += 1f;
            }

            if (input.IsKeyDown(Key.S) || input.IsKeyDown(Key.Down))
            {
                direction.Y -= 1f;
            }

            if (direction != Vector2.Zero)
            {
                direction = Vector2.Normalize(direction);
            }

            _playerBody.LinearVelocity = direction * PlayerSpeed;

            // Keep the kinematic player inside the arena bounds (clamp after physics sync).
            var position = _player.Transform.LocalPosition;
            var clampedX = Math.Clamp(position.X, MinX, MaxX);
            var clampedY = Math.Clamp(position.Y, MinY, MaxY);

            if (clampedX != position.X || clampedY != position.Y)
            {
                _player.Transform.LocalPosition = new Vector3(clampedX, clampedY, position.Z);
            }
        }

        if (input.WasKeyPressed(Key.Space))
        {
            SpawnBody();
            PlayTone();
        }

        if (input.WasMouseButtonPressed(MouseButton.Left))
        {
            var world = Camera.ScreenToWorld(input.MousePosition, viewportSize);
            var position = new Vector3(Math.Clamp(world.X, -8f, 8f), Math.Clamp(world.Y, -4f, 4.8f), 0f);
            SpawnBody(position);
            PlayTone();
        }

        DespawnFallenBodies();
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
        _physicsSystem.ContactBegun -= OnContactBegun;
        _toneSource?.Dispose();
        _toneSource = null;
        _toneClipHandle?.Dispose();
        _toneClipHandle = null;
        _physicsSystem.Dispose();
    }

    private void SpawnBody()
    {
        var x = -1.5f + ((((_spawnCount + 1) * 37) % 100) / 100f * 3f);
        SpawnBody(new Vector3(x, 5f, 0f));
    }

    private void SpawnBody(Vector3 position)
    {
        _spawnCount++;
        Entity entity;

        if (_spawnCount % 2 == 0)
        {
            entity = AddDynamicBox($"SpawnBox{_spawnCount}", position, new Vector2(1f, 1f), CrateColor(_spawnCount));
        }
        else
        {
            entity = AddDynamicCircle($"SpawnBall{_spawnCount}", position, 0.5f, Color.FromBytes(255, 200, 120), 0.5f);
        }

        _spawned.Enqueue(entity);

        while (_spawned.Count > MaxSpawnedBodies)
        {
            var oldest = _spawned.Dequeue();

            if (!oldest.IsDestroyed)
            {
                Scene.DestroyEntity(oldest);
            }
        }

        _logger?.LogInformation($"Spawned {entity.Name}; live entities={Scene.EntityCount}, queued spawns={_spawned.Count}.");
    }

    private void OnContactBegun(PhysicsContact contact)
    {
        if (!_firstContactLogged)
        {
            _firstContactLogged = true;
            _logger?.LogInformation(
                $"First physics contact: {contact.EntityA.Name} <-> {contact.EntityB.Name} " +
                $"(trigger={contact.IsTrigger}).");
        }

        if (_collisionCooldown <= 0)
        {
            PlayTone();
            _collisionCooldown = 8;
        }
    }

    private void PlayTone()
    {
        _toneSource?.Stop();
        _toneSource?.Play();
    }

    private void DespawnFallenBodies()
    {
        List<Entity>? fallen = null;
        var entities = Scene.Entities;

        for (var entityIndex = 0; entityIndex < entities.Count; entityIndex++)
        {
            var entity = entities[entityIndex];

            if (entity.TryGetComponent<Rigidbody2D>(out var body) &&
                body is not null &&
                body.Type == BodyType.Dynamic &&
                entity.Transform.LocalPosition.Y < -8f)
            {
                fallen ??= [];
                fallen.Add(entity);
            }
        }

        if (fallen is null)
        {
            return;
        }

        foreach (var entity in fallen)
        {
            Scene.DestroyEntity(entity);
        }
    }

    private Entity AddStaticBox(string name, Vector3 position, Vector2 size, Color color)
    {
        var entity = Scene.CreateEntity(name);
        entity.Transform.LocalPosition = position;
        var sprite = entity.AddComponent<SpriteRenderer>();
        sprite.Size = size;
        sprite.Color = color;
        entity.AddComponent<Rigidbody2D>().Type = BodyType.Static;
        var collider = entity.AddComponent<BoxCollider2D>();
        collider.Size = size;
        collider.Friction = 0.7f;
        return entity;
    }

    private Entity AddDynamicBox(string name, Vector3 position, Vector2 size, Color color)
    {
        var entity = Scene.CreateEntity(name);
        entity.Transform.LocalPosition = position;
        var sprite = entity.AddComponent<SpriteRenderer>();
        sprite.Size = size;
        sprite.Color = color;
        var body = entity.AddComponent<Rigidbody2D>();
        body.LinearDamping = 0.05f;
        var collider = entity.AddComponent<BoxCollider2D>();
        collider.Size = size;
        collider.Restitution = 0.15f;
        collider.Friction = 0.6f;
        return entity;
    }

    private Entity AddDynamicCircle(string name, Vector3 position, float radius, Color color, float restitution)
    {
        var entity = Scene.CreateEntity(name);
        entity.Transform.LocalPosition = position;
        var sprite = entity.AddComponent<SpriteRenderer>();
        sprite.Size = new Vector2(radius * 2f, radius * 2f);
        sprite.Color = color;
        entity.AddComponent<Rigidbody2D>();
        var collider = entity.AddComponent<CircleCollider2D>();
        collider.Radius = radius;
        collider.Restitution = restitution;
        collider.Friction = 0.35f;
        return entity;
    }

    private static Color CrateColor(int index) => (index % 4) switch
    {
        0 => Color.FromBytes(230, 190, 120),
        1 => Color.FromBytes(210, 150, 100),
        2 => Color.FromBytes(190, 205, 130),
        _ => Color.FromBytes(200, 170, 210),
    };
}
