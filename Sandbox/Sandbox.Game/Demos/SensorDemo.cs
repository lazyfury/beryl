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

namespace Sandbox.Game.Demos;

/// <summary>
/// Stealth vision and light-trigger demo: a moving ghost (VisibilityTarget2D) sneaks around box
/// occluders while a rotating 95-degree guard vision cone and a circular lamp trigger scan for it via
/// VisibilitySensorSystem. Walls break line of sight; entering either sensor changes the HUD/ghost
/// color and logs enter/exit events.
/// </summary>
internal sealed class SensorDemo : IDemo
{
    private const string FontPath = "Assets/Fonts/Lato-Regular.ttf";
    private const float PlayerRadius = 0.32f;
    private const float PlayerSpeed = 3.6f;
    private const float GuardSweepSpeed = 0.75f;
    private const float MinX = -8.1f;
    private const float MaxX = 8.1f;
    private const float MinY = -4.9f;
    private const float MaxY = 4.9f;

    private readonly VisibilitySensorSystem _sensorSystem = new();
    private readonly List<TextureAsset> _textures = [];
    private readonly List<WallCollider> _walls = [];
    private readonly List<Vector2> _polygonPoints = [];

    private IGraphicsDevice? _device;
    private ILogger? _logger;
    private TextRenderer? _textRenderer;
    private AssetHandle<FontFace>? _fontHandle;
    private ScreenTextCache? _screenText;
    private VisibilityQuery? _visibilityQuery;
    private Entity? _playerEntity;
    private SpriteRenderer? _playerSprite;
    private Entity? _guardEntity;
    private VisibilitySensor2D? _guardSensor;
    private VisibilitySensor2D? _lampSensor;
    private Vector2 _guardPosition;
    private Vector2 _lampPosition;
    private float _guardAngle;
    private bool _watcherDetected;
    private bool _lampDetected;
    private float _frameAccumulator;
    private int _frameSamples;

    public string Name => "sensor";

    public string Controls => "Sensor demo: WASD/arrows move the ghost; avoid the guard's 95-degree sweeping vision cone and the lamp's circular light trigger; walls block line of sight; Escape quit.";

    public Scene Scene { get; } = new("SensorDemo");

    public Camera2D Camera { get; } = new() { Position = Vector2.Zero, OrthographicSize = 5.2f };

    public bool EnableFreeCamera => false;

    public void Initialize(AssetManager assets, IAudioDevice? audioDevice, IGraphicsDevice device, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(logger);

        _device = device;
        _logger = logger;
        _sensorSystem.TargetEntered += OnTargetEntered;
        _sensorSystem.TargetExited += OnTargetExited;

        var floorTexture = ProceduralTextures.CreateTexture(device, ProceduralTextureKind.Checker, new ProceduralTextureOptions
        {
            Width = 256,
            Height = 256,
            CellSize = 32,
            PrimaryColor = Color.FromBytes(26, 36, 56),
            SecondaryColor = Color.FromBytes(32, 45, 69),
            Filter = TextureFilter.Nearest,
            Wrap = TextureWrap.Repeat,
        });
        _textures.Add(floorTexture);

        var floor = Scene.CreateEntity("Floor");
        var floorSprite = floor.AddComponent<SpriteRenderer>();
        floorSprite.Texture = floorTexture.Texture;
        floorSprite.Size = new Vector2(22f, 13f);
        floorSprite.SortingOrder = -10;

        AddWall("WallA", new Vector2(-3.4f, 1.4f), new Vector2(0.5f, 3.6f), Color.FromBytes(74, 92, 126));
        AddWall("WallB", new Vector2(0.8f, 2.8f), new Vector2(3.2f, 0.5f), Color.FromBytes(74, 92, 126));
        AddWall("CrateA", new Vector2(-0.8f, -1.6f), new Vector2(1.2f, 0.9f), Color.FromBytes(146, 112, 82));
        AddWall("CrateB", new Vector2(4.6f, 1.2f), new Vector2(0.8f, 2.4f), Color.FromBytes(128, 100, 78));
        AddWall("WallC", new Vector2(2.6f, -2.4f), new Vector2(2.6f, 0.5f), Color.FromBytes(74, 92, 126));
        AddWall("CrateC", new Vector2(-5.8f, -2.4f), new Vector2(1.0f, 1.0f), Color.FromBytes(146, 112, 82));
        AddWall("CrateLamp", new Vector2(4.5f, -3.4f), new Vector2(0.8f, 1.0f), Color.FromBytes(128, 100, 78));

        _guardPosition = new Vector2(0.5f, 0.2f);
        _guardEntity = Scene.CreateEntity("Guard");
        _guardEntity.Transform.LocalPosition = new Vector3(_guardPosition.X, _guardPosition.Y, 0f);
        var guardSprite = _guardEntity.AddComponent<SpriteRenderer>();
        guardSprite.Size = new Vector2(0.72f, 0.72f);
        guardSprite.Color = Color.FromBytes(96, 206, 244);
        guardSprite.SortingOrder = 2;
        _guardSensor = _guardEntity.AddComponent<VisibilitySensor2D>();
        _guardSensor.Radius = 6.2f;
        _guardSensor.FieldOfViewDegrees = 95f;
        _guardSensor.Direction = Vector2.UnitX;
        _guardSensor.RequireLineOfSight = true;

        _lampPosition = new Vector2(6.2f, -3.1f);
        var lampEntity = Scene.CreateEntity("Lamp");
        lampEntity.Transform.LocalPosition = new Vector3(_lampPosition.X, _lampPosition.Y, 0f);
        var lampSprite = lampEntity.AddComponent<SpriteRenderer>();
        lampSprite.Size = new Vector2(0.45f, 0.45f);
        lampSprite.Color = Color.FromBytes(255, 196, 96);
        lampSprite.SortingOrder = 1;
        _lampSensor = lampEntity.AddComponent<VisibilitySensor2D>();
        _lampSensor.Radius = 2.8f;
        _lampSensor.FieldOfViewDegrees = 360f;
        _lampSensor.RequireLineOfSight = true;

        _playerEntity = Scene.CreateEntity("Ghost");
        _playerEntity.Transform.LocalPosition = new Vector3(-6.6f, -3.6f, 0f);
        _playerSprite = _playerEntity.AddComponent<SpriteRenderer>();
        _playerSprite.Size = new Vector2(0.64f, 0.64f);
        _playerSprite.Color = Color.FromBytes(110, 235, 190);
        _playerSprite.SortingOrder = 3;
        var target = _playerEntity.AddComponent<VisibilityTarget2D>();
        target.Shape = VisibilityShapeKind.Box;
        target.BoxSize = new Vector2(0.64f, 0.64f);

        _fontHandle = assets.Load<FontFace>(FontPath);
        _textRenderer = new TextRenderer(device, logger);
        _screenText = new ScreenTextCache(_fontHandle.Asset);
        _visibilityQuery = new VisibilityQuery();
        _visibilityQuery.Rebuild(Scene);

        _sensorSystem.Step(Scene);
        logger.LogInformation(
            $"Sensor demo ready: {Scene.EntityCount} entities, {_walls.Count} occluders, guard cone {_guardSensor.FieldOfViewDegrees:0}°/{_guardSensor.Radius:0.0}u, lamp trigger {_lampSensor.Radius:0.0}u.");
    }

    public void OnFixedUpdate(float fixedDeltaSeconds)
    {
    }

    public void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize)
    {
        if (_playerEntity is null || _playerSprite is null || _guardEntity is null || _guardSensor is null)
        {
            return;
        }

        var clampedDelta = Math.Clamp(deltaSeconds, 0f, 0.1f);
        MovePlayer(clampedDelta, input);

        _guardAngle = totalSeconds * GuardSweepSpeed;
        _guardSensor.Direction = new Vector2(MathF.Cos(_guardAngle), MathF.Sin(_guardAngle));
        _guardEntity.Transform.LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, _guardAngle);

        _sensorSystem.Step(Scene);
        _visibilityQuery?.Rebuild(Scene);

        _watcherDetected = _guardSensor.VisibleTargets.Count > 0;
        _lampDetected = _lampSensor is not null && _lampSensor.VisibleTargets.Count > 0;
        var detected = _watcherDetected || _lampDetected;
        _playerSprite.Color = detected ? Color.FromBytes(255, 108, 122) : Color.FromBytes(110, 235, 190);

        TrackFrame(deltaSeconds, detected);
    }

    public void OnRender3D()
    {
    }

    public void OnRenderWorld(Renderer2D renderer)
    {
        if (_visibilityQuery is { HasSnapshot: true })
        {
            if (_guardSensor is not null && _guardSensor.Entity is { } guardSensorEntity)
            {
                DrawSensorVisibility(
                    renderer,
                    _guardPosition,
                    _guardAngle,
                    _guardSensor.Radius,
                    _guardSensor.FieldOfViewDegrees,
                    guardSensorEntity,
                    _watcherDetected,
                    Color.FromBytes(64, 198, 244, 74),
                    Color.FromBytes(255, 105, 120, 78),
                    Color.FromBytes(116, 224, 252, 205),
                    Color.FromBytes(255, 128, 140, 225));
            }

            if (_lampSensor is not null && _lampSensor.Entity is { } lampSensorEntity)
            {
                DrawSensorVisibility(
                    renderer,
                    _lampPosition,
                    0f,
                    _lampSensor.Radius,
                    360f,
                    lampSensorEntity,
                    _lampDetected,
                    Color.FromBytes(255, 194, 96, 68),
                    Color.FromBytes(255, 100, 120, 80),
                    Color.FromBytes(255, 208, 120, 210),
                    Color.FromBytes(255, 128, 140, 225));
            }
        }

        if (_guardSensor is not null)
        {
            DrawConeSensor(renderer, _guardPosition, _guardAngle, _guardSensor.Radius, _guardSensor.FieldOfViewDegrees, _watcherDetected);
        }

        if (_lampSensor is not null)
        {
            DrawCircleSensor(renderer, _lampPosition, _lampSensor.Radius, _lampDetected);
        }
    }

    public void OnRenderScreen(Renderer2D renderer, Vector2 viewportSize)
    {
        if (_device is null || _textRenderer is null || _screenText is null ||
            viewportSize.X <= 0f || viewportSize.Y <= 0f)
        {
            return;
        }

        var rasterScale = MathF.Max(0.5f, _device.FramebufferHeight / viewportSize.Y);
        var detected = _watcherDetected || _lampDetected;

        renderer.BeginScreen(viewportSize.X, viewportSize.Y);

        try
        {
            var panelWidth = MathF.Min(viewportSize.X - 24f, 470f);
            ArcadeScreen.FillRect(renderer, viewportSize.Y, 12f, 12f, panelWidth, 112f, Color.FromBytes(10, 15, 27, 235));
            ArcadeScreen.StrokeRect(renderer, viewportSize.Y, 12f, 12f, panelWidth, 112f, 1.5f, Color.FromBytes(58, 86, 120));

            _screenText.DrawLeft(
                _textRenderer,
                renderer,
                "SENSOR DEMO · STEALTH VISION + LIGHT TRIGGER",
                22f,
                20f,
                12.5f,
                rasterScale,
                viewportSize.Y,
                Color.FromBytes(124, 226, 250));

            var status = detected
                ? _watcherDetected && _lampDetected
                    ? "DETECTED by Guard + Lamp"
                    : _watcherDetected
                        ? "DETECTED by Guard vision cone"
                        : "DETECTED by Lamp light trigger"
                : "HIDDEN";
            _screenText.DrawLeft(
                _textRenderer,
                renderer,
                status,
                22f,
                42f,
                17f,
                rasterScale,
                viewportSize.Y,
                detected ? Color.FromBytes(255, 118, 130) : Color.FromBytes(128, 244, 194));

            _screenText.DrawLeft(
                _textRenderer,
                renderer,
                "WASD / arrows move the ghost · walls and crates block line of sight\n" +
                "Guard: 95° rotating vision cone (6.2u) · Lamp: 360° light trigger (2.8u)\n" +
                "Map: bright polygon = visible · dark area = wall shadows (no line of sight)",
                22f,
                70f,
                10f,
                rasterScale,
                viewportSize.Y,
                Color.FromBytes(168, 188, 214));
        }
        finally
        {
            renderer.End();
        }
    }

    public void OnRenderComplete(Renderer2DStats stats)
    {
    }

    public void Dispose()
    {
        _sensorSystem.TargetEntered -= OnTargetEntered;
        _sensorSystem.TargetExited -= OnTargetExited;

        _screenText = null;
        _textRenderer?.Dispose();
        _textRenderer = null;
        _fontHandle?.Dispose();
        _fontHandle = null;

        for (var index = 0; index < _textures.Count; index++)
        {
            _textures[index].Dispose();
        }

        _textures.Clear();
        _walls.Clear();
        _device = null;
        _logger = null;
    }

    private void AddWall(string name, Vector2 center, Vector2 size, Color color)
    {
        var entity = Scene.CreateEntity(name);
        entity.Transform.LocalPosition = new Vector3(center.X, center.Y, 0f);
        var sprite = entity.AddComponent<SpriteRenderer>();
        sprite.Size = size;
        sprite.Color = color;
        sprite.SortingOrder = 0;
        var occluder = entity.AddComponent<BoxOccluder2D>();
        occluder.Size = size;
        _walls.Add(new WallCollider(center, size));
    }

    private void MovePlayer(float deltaSeconds, IInputState input)
    {
        if (_playerEntity is null)
        {
            return;
        }

        var move = Vector2.Zero;

        if (input.IsKeyDown(Key.A) || input.IsKeyDown(Key.Left))
        {
            move.X -= 1f;
        }

        if (input.IsKeyDown(Key.D) || input.IsKeyDown(Key.Right))
        {
            move.X += 1f;
        }

        if (input.IsKeyDown(Key.W) || input.IsKeyDown(Key.Up))
        {
            move.Y += 1f;
        }

        if (input.IsKeyDown(Key.S) || input.IsKeyDown(Key.Down))
        {
            move.Y -= 1f;
        }

        if (move == Vector2.Zero)
        {
            return;
        }

        move = Vector2.Normalize(move);
        var step = move * PlayerSpeed * deltaSeconds;
        var position = _playerEntity.Transform.LocalPosition;
        var current = new Vector2(position.X, position.Y);
        var next = new Vector2(
            IsBlocked(new Vector2(current.X + step.X, current.Y)) ? current.X : current.X + step.X,
            current.Y);
        var final = new Vector2(
            next.X,
            IsBlocked(new Vector2(next.X, next.Y + step.Y)) ? next.Y : next.Y + step.Y);

        _playerEntity.Transform.LocalPosition = new Vector3(final.X, final.Y, position.Z);
    }

    private bool IsBlocked(Vector2 point)
    {
        if (point.X < MinX + PlayerRadius || point.X > MaxX - PlayerRadius ||
            point.Y < MinY + PlayerRadius || point.Y > MaxY - PlayerRadius)
        {
            return true;
        }

        for (var index = 0; index < _walls.Count; index++)
        {
            var wall = _walls[index];

            if (MathF.Abs(point.X - wall.Center.X) < (wall.Size.X * 0.5f) + PlayerRadius &&
                MathF.Abs(point.Y - wall.Center.Y) < (wall.Size.Y * 0.5f) + PlayerRadius)
            {
                return true;
            }
        }

        return false;
    }

    private void OnTargetEntered(VisibilitySensor2D sensor, VisibilityDetection detection)
    {
        var sensorName = sensor.Entity?.Name ?? "Sensor";
        _logger?.LogInformation(
            $"Sensor '{sensorName}' detected '{detection.Entity.Name}' " +
            $"(distance={detection.Distance:0.00}, visible={detection.VisibleFraction * 100f:0}%).");
    }

    private void OnTargetExited(VisibilitySensor2D sensor, VisibilityDetection detection)
    {
        var sensorName = sensor.Entity?.Name ?? "Sensor";
        _logger?.LogInformation($"Sensor '{sensorName}' lost '{detection.Entity.Name}'.");
    }

    private void TrackFrame(float deltaSeconds, bool detected)
    {
        _frameAccumulator += deltaSeconds;
        _frameSamples++;

        if (_frameSamples < 30)
        {
            return;
        }

        var averageMilliseconds = _frameAccumulator / _frameSamples * 1000f;
        _logger?.LogInformation(
            $"Sensor stats: detected={detected}, guard={_watcherDetected}, lamp={_lampDetected}, " +
            $"guardTargets={_guardSensor?.VisibleTargets.Count ?? 0}, lampTargets={_lampSensor?.VisibleTargets.Count ?? 0}, " +
            $"avgFrame={averageMilliseconds:0.00} ms.");
        _frameAccumulator = 0f;
        _frameSamples = 0;
    }

    private void DrawSensorVisibility(
        Renderer2D renderer,
        Vector2 origin,
        float angle,
        float radius,
        float fieldOfViewDegrees,
        Entity sensorEntity,
        bool triggered,
        Color visibleColor,
        Color triggeredColor,
        Color outlineColor,
        Color triggeredOutlineColor)
    {
        if (_visibilityQuery is null)
        {
            return;
        }

        var fullCircle = fieldOfViewDegrees >= 359.999f;
        var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        _visibilityQuery.ComputeVisibilityPolygon(
            origin,
            direction,
            radius,
            fieldOfViewDegrees,
            _polygonPoints,
            sensorEntity);

        if (_polygonPoints.Count < 2)
        {
            return;
        }

        // Darken the full theoretical range first; visible polygons drawn on top leave occluded
        // regions as darker shadow wedges.
        var shadowColor = Color.FromBytes(3, 7, 16, 118);
        DrawRangeBase(renderer, origin, angle, radius, fieldOfViewDegrees, shadowColor);

        var fillColor = triggered ? triggeredColor : visibleColor;
        var lineColor = triggered ? triggeredOutlineColor : outlineColor;
        const float outlineThickness = 0.045f;

        if (fullCircle)
        {
            for (var index = 0; index < _polygonPoints.Count; index++)
            {
                var next = (index + 1) % _polygonPoints.Count;
                renderer.DrawTriangle(origin, _polygonPoints[index], _polygonPoints[next], fillColor);
                DrawWorldLine(renderer, _polygonPoints[index], _polygonPoints[next], outlineThickness, lineColor);
            }
        }
        else
        {
            for (var index = 0; index < _polygonPoints.Count - 1; index++)
            {
                renderer.DrawTriangle(origin, _polygonPoints[index], _polygonPoints[index + 1], fillColor);
                DrawWorldLine(renderer, _polygonPoints[index], _polygonPoints[index + 1], outlineThickness, lineColor);
            }

            DrawWorldLine(renderer, origin, _polygonPoints[0], outlineThickness, lineColor);
            DrawWorldLine(renderer, _polygonPoints[^1], origin, outlineThickness, lineColor);
        }
    }

    private static void DrawRangeBase(
        Renderer2D renderer,
        Vector2 origin,
        float angle,
        float radius,
        float fieldOfViewDegrees,
        Color color)
    {
        var fullCircle = fieldOfViewDegrees >= 359.999f;
        var segments = Math.Max(8, (int)MathF.Ceiling(fieldOfViewDegrees / 3.5f));
        var halfAngle = fieldOfViewDegrees * 0.5f * (MathF.PI / 180f);
        var startAngle = fullCircle ? angle : angle - halfAngle;
        var span = fullCircle ? MathF.PI * 2f : halfAngle * 2f;
        var previous = origin + (new Vector2(MathF.Cos(startAngle), MathF.Sin(startAngle)) * radius);

        for (var index = 1; index <= segments; index++)
        {
            var sampleAngle = startAngle + (span * index / segments);
            var point = origin + (new Vector2(MathF.Cos(sampleAngle), MathF.Sin(sampleAngle)) * radius);
            renderer.DrawTriangle(origin, previous, point, color);
            previous = point;
        }
    }

    private static void DrawConeSensor(
        Renderer2D renderer,
        Vector2 origin,
        float angle,
        float radius,
        float fieldOfViewDegrees,
        bool triggered)
    {
        var color = triggered
            ? Color.FromBytes(255, 105, 120, 130)
            : Color.FromBytes(110, 214, 248, 95);
        var lineColor = triggered
            ? Color.FromBytes(255, 130, 140, 185)
            : Color.FromBytes(140, 230, 255, 150);
        var halfAngle = fieldOfViewDegrees * 0.5f * (MathF.PI / 180f);
        const int segments = 28;

        DrawWorldLine(
            renderer,
            origin,
            origin + (new Vector2(MathF.Cos(angle - halfAngle), MathF.Sin(angle - halfAngle)) * radius),
            0.035f,
            lineColor);
        DrawWorldLine(
            renderer,
            origin,
            origin + (new Vector2(MathF.Cos(angle + halfAngle), MathF.Sin(angle + halfAngle)) * radius),
            0.035f,
            lineColor);

        var previous = origin + (new Vector2(MathF.Cos(angle - halfAngle), MathF.Sin(angle - halfAngle)) * radius);

        for (var index = 1; index <= segments; index++)
        {
            var sampleAngle = angle - halfAngle + (index / (float)segments * halfAngle * 2f);
            var point = origin + (new Vector2(MathF.Cos(sampleAngle), MathF.Sin(sampleAngle)) * radius);
            DrawWorldLine(renderer, previous, point, 0.04f, color);
            previous = point;
        }
    }

    private static void DrawCircleSensor(Renderer2D renderer, Vector2 origin, float radius, bool triggered)
    {
        var color = triggered
            ? Color.FromBytes(255, 130, 140, 150)
            : Color.FromBytes(255, 205, 110, 115);
        const int segments = 36;
        var previous = origin + new Vector2(radius, 0f);

        for (var index = 1; index <= segments; index++)
        {
            var angle = index / (float)segments * MathF.PI * 2f;
            var point = origin + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius);
            DrawWorldLine(renderer, previous, point, 0.04f, color);
            previous = point;
        }
    }

    private static void DrawWorldRect(Renderer2D renderer, Vector2 center, Vector2 size, Color color)
    {
        renderer.DrawSprite(
            Matrix4x4.CreateTranslation(center.X, center.Y, 0f),
            size,
            null,
            color);
    }

    private static void DrawWorldLine(Renderer2D renderer, Vector2 start, Vector2 end, float thickness, Color color)
    {
        var delta = end - start;
        var length = delta.Length();

        if (length <= 0f)
        {
            return;
        }

        var angle = MathF.Atan2(delta.Y, delta.X);
        var mid = (start + end) * 0.5f;
        var transform = Matrix4x4.CreateRotationZ(angle) * Matrix4x4.CreateTranslation(mid.X, mid.Y, 0f);
        renderer.DrawSprite(transform, new Vector2(length, thickness), null, color);
    }

    private readonly record struct WallCollider(Vector2 Center, Vector2 Size);
}
