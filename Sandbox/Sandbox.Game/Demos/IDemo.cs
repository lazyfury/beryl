using System.Numerics;
using Engine.Assets;
using Engine.Audio;
using Engine.Core;
using Engine.Input;
using Engine.Rendering;
using Engine.Scene;

namespace Sandbox.Game.Demos;

/// <summary>Contract for a self-contained Sandbox demo scene.</summary>
internal interface IDemo : IDisposable
{
    /// <summary>Gets the demo identifier used by <c>--demo=</c>.</summary>
    string Name { get; }

    /// <summary>Gets a human-readable controls description logged at startup.</summary>
    string Controls { get; }

    /// <summary>Gets the scene rendered and updated by the application.</summary>
    Scene Scene { get; }

    /// <summary>Gets the camera used to render <see cref="Scene"/>.</summary>
    Camera2D Camera { get; }

    /// <summary>Gets whether the application should apply common WASD/arrow pan + wheel zoom.</summary>
    bool EnableFreeCamera { get; }

    /// <summary>Initializes demo content (called before the first frame).</summary>
    void Initialize(AssetManager assets, IAudioDevice? audioDevice, ILogger logger);

    /// <summary>Advances demo simulation on the fixed timestep.</summary>
    void OnFixedUpdate(float fixedDeltaSeconds);

    /// <summary>Advances demo logic on the variable update.</summary>
    /// <param name="deltaSeconds">Variable frame delta in seconds.</param>
    /// <param name="totalSeconds">Total elapsed loop time in seconds.</param>
    /// <param name="input">Current frame input snapshot.</param>
    /// <param name="viewportSize">Logical client viewport size in pixels (for screen/world conversion).</param>
    void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize);

    /// <summary>Called after the scene render pass with the renderer's frame diagnostics.</summary>
    /// <param name="stats">Stats for the just-rendered frame.</param>
    void OnRenderComplete(Renderer2DStats stats);
}
