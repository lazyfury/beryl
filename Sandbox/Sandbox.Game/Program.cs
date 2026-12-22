using Engine.Core;
using Engine.Graphics;
using Engine.Graphics.OpenGL;
using Engine.Mathematics;
using Engine.Platform;
using Engine.Runtime;
using Sandbox.Game;

var logger = new ConsoleLogger(LogLevel.Information);
logger.LogInformation("MyGameEngine Sandbox — Phase 1 (Milestone 1)");

var exitAfterFrames = ParseExitAfterFrames(args, logger);

var windowOptions = new WindowOptions
{
    Title = "MyGameEngine Sandbox",
    Width = 1280,
    Height = 720,
    VSync = true,
};

var runtimeOptions = new RuntimeOptions
{
    ClearColor = Color.FromBytes(24, 32, 48),
};

IPlatformWindow? window = null;
IGraphicsDevice? device = null;
EngineRuntime? runtime = null;
var exitCode = 0;

try
{
    // Steps 1–3: create the application, native window, and OpenGL 3.3 Core context.
    window = new SilkPlatformWindow(windowOptions, logger);
    window.Initialize();

    var context = window.GraphicsContext
        ?? throw new InvalidOperationException("The platform window did not expose a graphics context.");

    // Step 4: initialize the graphics backend while its context is current.
    device = new OpenGLGraphicsDevice(context, logger);
    device.Initialize();

    // Steps 5–8: runtime system initialization, application start, game loop, application stop.
    var application = new SandboxApplication(logger, exitAfterFrames, () => runtime?.RequestStop());
    runtime = new EngineRuntime(window, device, application, runtimeOptions, logger);
    runtime.Run();
}
catch (Exception exception)
{
    logger.LogCritical("Sandbox terminated due to an unhandled error.", exception);
    exitCode = 1;
}
finally
{
    // Steps 8–11: strict teardown order — runtime, graphics backend (context still current), window/context.
    try
    {
        runtime?.Dispose();
    }
    catch (Exception exception)
    {
        logger.LogError("Failed to dispose the runtime.", exception);
        exitCode = 1;
    }

    try
    {
        device?.Dispose();
    }
    catch (Exception exception)
    {
        logger.LogError("Failed to dispose the graphics device.", exception);
        exitCode = 1;
    }

    try
    {
        window?.Dispose();
    }
    catch (Exception exception)
    {
        logger.LogError("Failed to dispose the platform window.", exception);
        exitCode = 1;
    }

    logger.LogInformation($"Sandbox exiting with code {exitCode}.");
}

return exitCode;

static int? ParseExitAfterFrames(string[] arguments, ILogger logger)
{
    const string prefix = "--exit-after-frames=";

    foreach (var argument in arguments)
    {
        if (!argument.StartsWith(prefix, StringComparison.Ordinal))
        {
            continue;
        }

        if (int.TryParse(argument[prefix.Length..], out var frames) && frames > 0)
        {
            logger.LogInformation($"Running in smoke-test mode: will stop after {frames} frames.");
            return frames;
        }

        logger.LogWarning($"Ignoring invalid smoke-test argument '{argument}'.");
    }

    return null;
}
