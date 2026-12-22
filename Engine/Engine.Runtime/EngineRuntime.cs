using Engine.Core;
using Engine.Graphics;
using Engine.Input;
using Engine.Platform;

namespace Engine.Runtime;

/// <summary>
/// Coordinates the engine systems, the application lifecycle hooks, and the game loop.
/// The runtime depends only on engine abstractions and does not own, initialize, or dispose
/// the platform window or graphics device; the composition root does that (ADR-004).
/// </summary>
public sealed class EngineRuntime : IGameLoopHost, IDisposable
{
    private readonly IPlatformWindow _window;
    private readonly IGraphicsDevice _graphicsDevice;
    private readonly IApplication _application;
    private readonly RuntimeOptions _options;
    private readonly ILogger _logger;
    private readonly IInputSystem? _inputSystem;

    private GameLoop? _gameLoop;
    private bool _isRunning;
    private bool _stopRequested;
    private bool _hasRun;
    private bool _applicationStarted;
    private bool _applicationStopped;
    private bool _disposed;

    /// <summary>Creates a runtime bound to already-created engine services.</summary>
    /// <param name="window">The platform window owned by the composition root.</param>
    /// <param name="graphicsDevice">The graphics device owned by the composition root.</param>
    /// <param name="application">Game-specific lifecycle implementation.</param>
    /// <param name="options">Runtime configuration.</param>
    /// <param name="logger">Logger for lifecycle diagnostics.</param>
    /// <param name="inputSystem">
    /// Optional input system advanced once per frame after window event processing and before
    /// fixed update; owned by the composition root, not by the runtime.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when any required argument is <see langword="null"/>.</exception>
    public EngineRuntime(
        IPlatformWindow window,
        IGraphicsDevice graphicsDevice,
        IApplication application,
        RuntimeOptions options,
        ILogger logger,
        IInputSystem? inputSystem = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _window = window;
        _graphicsDevice = graphicsDevice;
        _application = application;
        _options = options;
        _logger = logger;
        _inputSystem = inputSystem;
    }

    /// <summary>Gets the timing information of the most recently executed frame.</summary>
    public GameTime CurrentTime => _gameLoop?.CurrentTime ?? default;

    /// <summary>Gets whether the game loop is currently running.</summary>
    public bool IsRunning => _isRunning;

    /// <summary>
    /// Runs the application lifecycle (start, game loop, stop) until the window requests a close
    /// or <see cref="RequestStop"/> is called. Can only be called once.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the window or graphics device is not initialized, or when the runtime was already run.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the runtime has been disposed.</exception>
    public void Run()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_hasRun)
        {
            throw new InvalidOperationException("The runtime can only be run once.");
        }

        if (!_window.IsInitialized)
        {
            throw new InvalidOperationException("The platform window must be initialized before running the runtime.");
        }

        if (!_graphicsDevice.IsInitialized)
        {
            throw new InvalidOperationException("The graphics device must be initialized before running the runtime.");
        }

        _hasRun = true;
        _isRunning = true;

        try
        {
            _logger.LogInformation("Starting application.");
            _application.OnStart();
            _applicationStarted = true;

            _gameLoop = new GameLoop(this, _options.LoopOptions, new StopwatchTimeSource());
            _gameLoop.Run();
        }
        finally
        {
            _isRunning = false;

            if (_applicationStarted && !_applicationStopped)
            {
                _applicationStopped = true;

                try
                {
                    _application.OnStop();
                    _logger.LogInformation("Application stopped.");
                }
                catch (Exception exception)
                {
                    _logger.LogError("An error occurred while stopping the application.", exception);
                }
            }

            _logger.LogInformation("Game loop exited.");
        }
    }

    /// <summary>Requests that the game loop stop after the current frame completes.</summary>
    public void RequestStop() => _stopRequested = true;

    /// <inheritdoc />
    public bool IsStopRequested => _stopRequested || _window.IsCloseRequested;

    /// <inheritdoc />
    public void ProcessEvents()
    {
        _window.DoEvents();

        // Sample input once per frame after platform events are dispatched, before any fixed or
        // variable update in this frame observes it (ADR-007).
        _inputSystem?.Update();

        if (_window.IsCloseRequested)
        {
            _logger.LogInformation("Window close requested; stopping the game loop.");
        }
    }

    /// <inheritdoc />
    public void FixedUpdate(TimeSpan fixedDelta) => _application.OnFixedUpdate(fixedDelta);

    /// <inheritdoc />
    public void Update(GameTime time) => _application.OnUpdate(time);

    /// <inheritdoc />
    public void Render(GameTime time)
    {
        _graphicsDevice.Clear(_options.ClearColor);
        _application.OnRender(time);
    }

    /// <inheritdoc />
    public void Present() => _graphicsDevice.Present();

    /// <summary>
    /// Releases resources owned by the runtime. The window and graphics device are owned and
    /// disposed by the composition root before/after this call; the runtime does not dispose them.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _gameLoop = null;
    }
}
