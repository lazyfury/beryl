namespace Engine.Core;

/// <summary>
/// Drives the game-loop phases with a fixed-timestep accumulator and a variable-rate update.
/// See <see cref="IGameLoopHost"/> for the phase order and stop semantics.
/// </summary>
public sealed class GameLoop
{
    private const float MaxInterpolationAlpha = 0.9999999f;

    private readonly IGameLoopHost _host;
    private readonly GameLoopOptions _options;
    private readonly ITimeSource _timeSource;

    private TimeSpan _accumulator;
    private TimeSpan _previousElapsed;
    private TimeSpan _totalTime;
    private bool _hasPreviousElapsed;
    private bool _isStopped;
    private GameTime _currentTime;

    /// <summary>Creates a game loop bound to a host, timing options, and a monotonic time source.</summary>
    /// <param name="host">Receives the phases of every frame.</param>
    /// <param name="options">Fixed timestep and catch-up configuration.</param>
    /// <param name="timeSource">Monotonic clock used to measure frame time.</param>
    /// <exception cref="ArgumentNullException">Thrown when any argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the options are invalid.</exception>
    public GameLoop(IGameLoopHost host, GameLoopOptions options, ITimeSource timeSource)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeSource);

        if (options.FixedTimestep <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                options.FixedTimestep,
                "FixedTimestep must be greater than zero.");
        }

        if (options.MaxCatchUpSteps < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                options.MaxCatchUpSteps,
                "MaxCatchUpSteps must be at least 1.");
        }

        if (options.MaxFrameDelta < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                options.MaxFrameDelta,
                "MaxFrameDelta must not be negative.");
        }

        _host = host;
        _options = options;
        _timeSource = timeSource;
    }

    /// <summary>Gets the options this loop was created with.</summary>
    public GameLoopOptions Options => _options;

    /// <summary>Gets the timing information of the most recently executed frame.</summary>
    public GameTime CurrentTime => _currentTime;

    /// <summary>Gets whether the loop has stopped.</summary>
    public bool IsStopped => _isStopped;

    /// <summary>Runs frames until the host requests a stop.</summary>
    public void Run()
    {
        while (Tick())
        {
        }
    }

    /// <summary>
    /// Executes one frame of the loop.
    /// </summary>
    /// <returns><see langword="true"/> if the loop should continue; <see langword="false"/> if it has stopped.</returns>
    public bool Tick()
    {
        if (_isStopped)
        {
            return false;
        }

        _host.ProcessEvents();
        if (_host.IsStopRequested)
        {
            _isStopped = true;
            return false;
        }

        var now = _timeSource.Elapsed;
        var elapsed = _hasPreviousElapsed ? now - _previousElapsed : TimeSpan.Zero;
        _hasPreviousElapsed = true;
        _previousElapsed = now;

        if (elapsed < TimeSpan.Zero)
        {
            elapsed = TimeSpan.Zero;
        }

        if (elapsed > _options.MaxFrameDelta)
        {
            elapsed = _options.MaxFrameDelta;
        }

        _accumulator += elapsed;

        var fixedSteps = 0;
        while (_accumulator >= _options.FixedTimestep && fixedSteps < _options.MaxCatchUpSteps)
        {
            _host.FixedUpdate(_options.FixedTimestep);
            _accumulator -= _options.FixedTimestep;
            fixedSteps++;
        }

        if (_accumulator >= _options.FixedTimestep)
        {
            // Catch-up cap reached: discard the remaining backlog to avoid a runaway spiral.
            _accumulator = TimeSpan.Zero;
        }

        _totalTime += elapsed;

        var alpha = (float)(_accumulator.Ticks / (double)_options.FixedTimestep.Ticks);
        alpha = Math.Clamp(alpha, 0f, MaxInterpolationAlpha);

        _currentTime = new GameTime(_totalTime, elapsed, _options.FixedTimestep, fixedSteps, alpha);

        _host.Update(_currentTime);
        _host.Render(_currentTime);
        _host.Present();

        if (_host.IsStopRequested)
        {
            _isStopped = true;
            return false;
        }

        return true;
    }
}
