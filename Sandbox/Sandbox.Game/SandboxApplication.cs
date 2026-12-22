using Engine.Core;

namespace Sandbox.Game;

/// <summary>
/// Minimal Milestone 1 application. Game logic is intentionally empty: the runtime clears
/// the framebuffer to the configured clear color and presents each frame.
/// </summary>
internal sealed class SandboxApplication : IApplication
{
    private readonly ILogger _logger;
    private readonly int? _exitAfterFrames;
    private readonly Action? _requestStop;
    private int _updateCount;
    private int _fixedUpdateCount;

    /// <summary>Creates the sandbox application.</summary>
    /// <param name="logger">Logger for application lifecycle messages.</param>
    /// <param name="exitAfterFrames">
    /// Optional smoke-test aid: requests a stop after this many variable updates.
    /// </param>
    /// <param name="requestStop">Callback used to request runtime stop.</param>
    public SandboxApplication(ILogger logger, int? exitAfterFrames = null, Action? requestStop = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
        _exitAfterFrames = exitAfterFrames;
        _requestStop = requestStop;
    }

    /// <inheritdoc />
    public void OnStart() => _logger.LogInformation("Sandbox application started.");

    /// <inheritdoc />
    public void OnFixedUpdate(TimeSpan fixedDelta) => _fixedUpdateCount++;

    /// <inheritdoc />
    public void OnUpdate(GameTime time)
    {
        _updateCount++;

        if (_exitAfterFrames is { } limit && _updateCount >= limit)
        {
            _logger.LogInformation(
                $"Smoke-test frame limit reached ({limit}); requesting stop. " +
                $"updates={_updateCount}, fixedUpdates={_fixedUpdateCount}, totalTime={time.TotalTime}.");
            _requestStop?.Invoke();
        }
    }

    /// <inheritdoc />
    public void OnStop() => _logger.LogInformation("Sandbox application stopping.");
}
