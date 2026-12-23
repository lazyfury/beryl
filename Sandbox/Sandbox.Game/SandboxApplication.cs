using System.Numerics;
using System.Runtime.ExceptionServices;
using Engine.Assets;
using Engine.Audio;
using Engine.Core;
using Engine.Graphics;
using Engine.Input;
using Engine.Mathematics;
using Engine.Rendering;
using Engine.Scene;
using Sandbox.Game.Demos;

namespace Sandbox.Game;

/// <summary>
/// Hosts the active demo scene: common free-camera controls (when the demo enables them), fixed and
/// variable update forwarding, the shared scene render pass, audio fallback logging, and the
/// smoke-test frame limit.
/// </summary>
internal sealed class SandboxApplication : IApplication, IDisposable
{
    private const float MinOrthographicSize = 2f;
    private const float MaxOrthographicSize = 20f;
    private const float ZoomStepPerScrollUnit = 0.5f;
    private const float PanSpeedFactor = 0.75f;

    private readonly IGraphicsDevice _device;
    private readonly ILogger _logger;
    private readonly IInputState _input;
    private readonly AssetManager _assets;
    private readonly IAudioDevice? _audioDevice;
    private readonly Func<Vector2> _viewportSizeProvider;
    private readonly IDemo _demo;
    private readonly Renderer2D _renderer;
    private readonly int? _exitAfterFrames;
    private readonly Action? _requestStop;

    private int _updateCount;
    private int _fixedUpdateCount;
    private bool _disposed;

    /// <summary>Creates the sandbox application hosting a demo.</summary>
    /// <param name="device">Initialized graphics device (context current).</param>
    /// <param name="demo">Active demo scene.</param>
    /// <param name="input">Frame input state advanced by the runtime each frame.</param>
    /// <param name="assets">Asset manager with registered loaders.</param>
    /// <param name="audioDevice">Initialized audio device, or <see langword="null"/> when audio is unavailable.</param>
    /// <param name="viewportSizeProvider">Provides the current logical client viewport size in pixels.</param>
    /// <param name="logger">Logger for lifecycle diagnostics.</param>
    /// <param name="exitAfterFrames">Optional smoke-test frame limit.</param>
    /// <param name="requestStop">Callback used to request runtime stop.</param>
    public SandboxApplication(
        IGraphicsDevice device,
        IDemo demo,
        IInputState input,
        AssetManager assets,
        IAudioDevice? audioDevice,
        Func<Vector2> viewportSizeProvider,
        ILogger logger,
        int? exitAfterFrames = null,
        Action? requestStop = null)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(demo);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(viewportSizeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        _device = device;
        _demo = demo;
        _input = input;
        _assets = assets;
        _audioDevice = audioDevice;
        _viewportSizeProvider = viewportSizeProvider;
        _logger = logger;
        _exitAfterFrames = exitAfterFrames;
        _requestStop = requestStop;
        _renderer = new Renderer2D(device, logger);
    }

    /// <inheritdoc />
    public void OnStart()
    {
        _logger.LogInformation("Sandbox application started.");
        _logger.LogInformation($"Demo: {_demo.Name}");
        _logger.LogInformation($"Controls: {_demo.Controls}");

        _demo.Initialize(_assets, _audioDevice, _device, _logger);

        _logger.LogInformation($"Scene '{_demo.Scene.Name}' populated with {_demo.Scene.EntityCount} entities.");
    }

    /// <inheritdoc />
    public void OnFixedUpdate(TimeSpan fixedDelta)
    {
        _fixedUpdateCount++;
        _demo.OnFixedUpdate((float)fixedDelta.TotalSeconds);
    }

    /// <inheritdoc />
    public void OnUpdate(GameTime time)
    {
        _updateCount++;

        if (_demo.EnableFreeCamera)
        {
            UpdateFreeCamera(time);
        }

        _demo.OnUpdate(
            (float)time.DeltaTime.TotalSeconds,
            (float)time.TotalTime.TotalSeconds,
            _input,
            _viewportSizeProvider());

        if (_input.WasKeyPressed(Key.Escape))
        {
            _logger.LogInformation("Escape pressed; requesting stop.");
            _requestStop?.Invoke();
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
        _demo.OnRender3D();

        _renderer.Begin(_demo.Camera);

        _renderer.DrawSprites(_demo.Scene);
        _demo.OnRenderWorld(_renderer);
        _renderer.End();

        // Capture world-pass stats before the screen/UI pass replaces Renderer2D.Stats.
        var worldStats = _renderer.Stats;

        var viewportSize = _viewportSizeProvider();
        _demo.OnRenderScreen(_renderer, viewportSize);
        _demo.OnRenderComplete(worldStats);
    }

    /// <inheritdoc />
    public void OnStop() => _logger.LogInformation("Sandbox application stopping.");

    /// <summary>
    /// Releases GPU resources owned by the application and active demo while the graphics context is
    /// still current, before the graphics device is disposed.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _logger.LogInformation("Disposing sandbox rendering resources.");

        List<Exception>? exceptions = null;

        try
        {
            _demo.Dispose();
        }
        catch (Exception exception)
        {
            exceptions ??= [];
            exceptions.Add(exception);
        }

        try
        {
            _renderer.Dispose();
        }
        catch (Exception exception)
        {
            exceptions ??= [];
            exceptions.Add(exception);
        }

        if (exceptions is { Count: 1 })
        {
            ExceptionDispatchInfo.Capture(exceptions[0]).Throw();
        }

        if (exceptions is { Count: > 1 })
        {
            throw new AggregateException("One or more sandbox resources failed to dispose.", exceptions);
        }
    }

    private void UpdateFreeCamera(GameTime time)
    {
        var camera = _demo.Camera;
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
            var panSpeed = camera.OrthographicSize * PanSpeedFactor;
            camera.Position += pan * panSpeed * (float)time.DeltaTime.TotalSeconds;
        }

        var scroll = _input.ScrollDelta.Y;
        if (scroll != 0f)
        {
            camera.OrthographicSize = Math.Clamp(
                camera.OrthographicSize - (scroll * ZoomStepPerScrollUnit),
                MinOrthographicSize,
                MaxOrthographicSize);
        }
    }
}
