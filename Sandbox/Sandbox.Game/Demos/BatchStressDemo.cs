using System.Numerics;
using Engine.Animation;
using Engine.Assets;
using Engine.Audio;
using Engine.Core;
using Engine.Graphics;
using Engine.Input;
using Engine.Mathematics;
using Engine.Rendering;
using Engine.Scene;

namespace Sandbox.Game.Demos;

/// <summary>
/// Rendering/animation throughput stress demo: 2500 animated colored quads (single batch under the
/// 4096-quad limit) plus 300 spritesheet sprites driven by <see cref="SpriteAnimationSystem"/>, with
/// periodic average frame-time logs. Free camera controls allow inspecting the field.
/// </summary>
internal sealed class BatchStressDemo : IDemo
{
    private const int ColoredColumns = 50;
    private const int ColoredRows = 50;
    private const int AnimatedColumns = 20;
    private const int AnimatedRows = 15;

    private readonly SpriteAnimationSystem _animationSystem = new();
    private readonly List<(Entity Entity, Vector3 BasePosition, float Phase)> _coloredEntities = new();

    private ILogger? _logger;
    private AssetHandle<TextureAsset>? _spritesheetTextureHandle;
    private SpriteAnimationClip? _clip;
    private Renderer2DStats _lastRenderStats;
    private float _frameAccumulator;
    private int _frameSamples;

    public string Name => "stress";

    public string Controls => "WASD/arrows pan, wheel zoom, Escape quit. Logs average frame time every 30 frames.";

    public Scene Scene { get; } = new("BatchStress");

    public Camera2D Camera { get; } = new() { Position = Vector2.Zero, OrthographicSize = 8f };

    public bool EnableFreeCamera => true;

    public void Initialize(AssetManager assets, IAudioDevice? audioDevice, IGraphicsDevice device, ILogger logger)
    {
        _logger = logger;

        const string spritesheetPath = "Assets/sandbox-spritesheet.png";
        _spritesheetTextureHandle = assets.Load<TextureAsset>(spritesheetPath);
        var spritesheet = _spritesheetTextureHandle.Asset;

        _clip = new SpriteAnimationClip(
        [
            new SpriteAnimationFrame(new TextureRegion(0, 0, 64, 64), 0.15f),
            new SpriteAnimationFrame(new TextureRegion(64, 0, 64, 64), 0.15f),
            new SpriteAnimationFrame(new TextureRegion(128, 0, 64, 64), 0.15f),
            new SpriteAnimationFrame(new TextureRegion(192, 0, 64, 64), 0.15f),
        ], loop: true);

        // 2500 colored quads in one texture-less batch (below the 4096 capacity limit).
        var width = 20f;
        var height = 15.5f;
        var colorSize = new Vector2(0.24f, 0.24f);

        for (var row = 0; row < ColoredRows; row++)
        {
            for (var column = 0; column < ColoredColumns; column++)
            {
                var x = -width * 0.5f + (column / (float)(ColoredColumns - 1)) * width;
                var y = -height * 0.5f + (row / (float)(ColoredRows - 1)) * height;
                var basePosition = new Vector3(x, y, 0f);

                var entity = Scene.CreateEntity($"Quad{row}_{column}");
                entity.Transform.LocalPosition = basePosition;
                var sprite = entity.AddComponent<SpriteRenderer>();
                sprite.Size = colorSize;
                sprite.Color = Palette((row + column) % 4);

                _coloredEntities.Add((entity, basePosition, (x * 0.6f) + (y * 0.4f)));
            }
        }

        // 300 animated sprites sharing the spritesheet texture and clip (second batch).
        var spriteSize = new Vector2(0.75f, 0.75f);
        var spriteIndex = 0;

        for (var row = 0; row < AnimatedRows; row++)
        {
            for (var column = 0; column < AnimatedColumns; column++)
            {
                var x = -9.5f + (column / (float)(AnimatedColumns - 1)) * 19f;
                var y = -6f + (row / (float)(AnimatedRows - 1)) * 12f;
                var entity = Scene.CreateEntity($"Animated{spriteIndex++}");
                entity.Transform.LocalPosition = new Vector3(x, y, 0f);

                var sprite = entity.AddComponent<SpriteRenderer>();
                sprite.Texture = spritesheet.Texture;
                sprite.Size = spriteSize;
                sprite.Color = Color.White;

                var animator = entity.AddComponent<SpriteAnimator>();
                animator.Play(_clip);
                animator.Advance((spriteIndex % 4) * 0.15f);
            }
        }

        logger.LogInformation(
            $"BatchStress ready: {_coloredEntities.Count} colored quads + {AnimatedColumns * AnimatedRows} animated sprites " +
            $"(entities={Scene.EntityCount}, max batch quads={Renderer2D.MaxQuadsPerBatch}).");
    }

    public void OnFixedUpdate(float fixedDeltaSeconds)
    {
    }

    public void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize)
    {
        // Wave motion for colored quads (transform updates each frame).
        var redrawAmplitude = 0.16f;

        for (var index = 0; index < _coloredEntities.Count; index++)
        {
            var (entity, basePosition, phase) = _coloredEntities[index];
            var offset = MathF.Sin((totalSeconds * 1.5f) + phase) * redrawAmplitude;
            entity.Transform.LocalPosition = new Vector3(basePosition.X, basePosition.Y + offset, 0f);
        }

        if (_clip is not null)
        {
            _animationSystem.Update(Scene, deltaSeconds);
        }

        _frameAccumulator += deltaSeconds;
        _frameSamples++;

        if (_frameSamples >= 30)
        {
            var averageSeconds = _frameAccumulator / _frameSamples;
            var averageMs = averageSeconds * 1000f;
            _logger?.LogInformation(
                $"Stress stats: entities={Scene.EntityCount}, avgFrame={averageMs:0.00} ms (~{(averageSeconds > 0f ? 1f / averageSeconds : 0f):0.0} FPS), " +
                $"render: quads={_lastRenderStats.QuadCount}, culled={_lastRenderStats.CulledQuadCount}, drawCalls={_lastRenderStats.DrawCallCount}, textureSwitches={_lastRenderStats.TextureSwitchCount}, largestBatch={_lastRenderStats.MaxQuadsInBatch}.");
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
    }

    public void OnRenderComplete(Renderer2DStats stats) => _lastRenderStats = stats;

    public void Dispose()
    {
        _spritesheetTextureHandle?.Dispose();
        _spritesheetTextureHandle = null;
    }

    private static Color Palette(int index) => index switch
    {
        0 => Color.FromBytes(225, 80, 80),
        1 => Color.FromBytes(90, 200, 130),
        2 => Color.FromBytes(90, 150, 235),
        _ => Color.FromBytes(240, 170, 60),
    };
}
