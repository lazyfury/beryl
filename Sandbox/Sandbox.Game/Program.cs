using System.Numerics;
using Engine.Assets;
using Engine.Audio;
using Engine.Audio.OpenAL;
using Engine.Core;
using Engine.Graphics;
using Engine.Graphics.OpenGL;
using Engine.Input;
using Engine.Mathematics;
using Engine.Models;
using Engine.Platform;
using Engine.Runtime;
using Engine.Text;
using Sandbox.Game;
using Sandbox.Game.Demos;

var logger = new ConsoleLogger(LogLevel.Information);
var exitAfterFrames = ParseExitAfterFrames(args, logger);
var demoName = ParseDemoName(args, logger);
logger.LogInformation($"MyGameEngine Sandbox — Demo '{demoName}' (engine capability demo)");
logger.LogInformation($"Available demos: {string.Join(", ", DemoFactory.AvailableNames)} (use --demo=<name>).");

var windowOptions = new WindowOptions
{
    Title = $"MyGameEngine Sandbox — {demoName} demo",
    Width = 750,
    Height = 450,
    VSync = true,
};

var runtimeOptions = new RuntimeOptions
{
    ClearColor = Color.FromBytes(24, 32, 48),
};

IPlatformWindow? window = null;
IInputSource? inputSource = null;
InputSystem? inputSystem = null;
IGraphicsDevice? device = null;
AssetManager? assetManager = null;
IAudioDevice? audioDevice = null;
EngineRuntime? runtime = null;
SandboxApplication? application = null;
var exitCode = 0;

try
{
    // Steps 1–3: create the native window and OpenGL 3.3 Core context.
    window = new SilkPlatformWindow(windowOptions, logger);
    window.Initialize();

    // Platform input source and engine input system: owned here, advanced by the runtime.
    inputSource = window.CreateInputSource();
    inputSystem = new InputSystem(inputSource);

    var context = window.GraphicsContext
        ?? throw new InvalidOperationException("The platform window did not expose a graphics context.");

    // Step 4: initialize the graphics backend while its context is current.
    device = new OpenGLGraphicsDevice(context, logger);
    device.Initialize();

    // Asset cache and loaders: owned here, disposed before the device/context.
    assetManager = new AssetManager(AppContext.BaseDirectory);
    assetManager.RegisterLoader(new TextureLoader(device));
    assetManager.RegisterLoader(new ObjMeshLoader(device));
    assetManager.RegisterLoader(new WavLoader());
    assetManager.RegisterLoader(new TrueTypeFontLoader());

    // Audio device is optional: without a native OpenAL runtime/device the sandbox logs a warning
    // and continues silently so rendering/smoke tests still work.
    var openAlDevice = new OpenALAudioDevice();
    try
    {
        openAlDevice.Initialize();
        var audioInfo = openAlDevice.Info;
        logger.LogInformation(
            $"Audio backend initialized: {audioInfo.Backend} {audioInfo.Version} | " +
            $"vendor: {audioInfo.Vendor} | renderer: {audioInfo.Renderer}");
        audioDevice = openAlDevice;
    }
    catch (Exception exception) when (exception is AudioException or InvalidOperationException)
    {
        logger.LogWarning($"Audio unavailable; continuing without sound: {exception.Message}");
        openAlDevice.Dispose();
    }

    // Steps 5–8: runtime system initialization, application start, game loop, application stop.
    var demo = DemoFactory.Create(demoName);
    Func<Vector2> viewportSizeProvider = () =>
    {
        var size = window!.Size;
        return new Vector2(size.Width, size.Height);
    };
    application = new SandboxApplication(device, demo, inputSystem, assetManager, audioDevice, viewportSizeProvider, logger, exitAfterFrames, () => runtime?.RequestStop());
    runtime = new EngineRuntime(window, device, application, runtimeOptions, logger, inputSystem);
    runtime.Run();
}
catch (Exception exception)
{
    logger.LogCritical("Sandbox terminated due to an unhandled error.", exception);
    exitCode = 1;
}
finally
{
    // Steps 8–11: strict teardown order — runtime, GPU resources/backend (context still current), window/context.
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
        application?.Dispose();
    }
    catch (Exception exception)
    {
        logger.LogError("Failed to dispose the sandbox application resources.", exception);
        exitCode = 1;
    }

    try
    {
        audioDevice?.Dispose();
    }
    catch (Exception exception)
    {
        logger.LogError("Failed to dispose the audio device.", exception);
        exitCode = 1;
    }

    try
    {
        assetManager?.Dispose();
    }
    catch (Exception exception)
    {
        logger.LogError("Failed to dispose the asset manager.", exception);
        exitCode = 1;
    }

    try
    {
        inputSource?.Dispose();
    }
    catch (Exception exception)
    {
        logger.LogError("Failed to dispose the platform input source.", exception);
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

static string ParseDemoName(string[] arguments, ILogger logger)
{
    const string prefix = "--demo=";

    foreach (var argument in arguments)
    {
        if (!argument.StartsWith(prefix, StringComparison.Ordinal))
        {
            continue;
        }

        var name = argument[prefix.Length..].Trim().ToLowerInvariant();
        if (name.Length > 0)
        {
            return name;
        }

        logger.LogWarning($"Ignoring invalid demo argument '{argument}'.");
    }

    return DemoFactory.DefaultName;
}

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
