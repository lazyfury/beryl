using System.Numerics;
using Engine.Assets;
using Engine.Audio;
using Engine.Core;
using Engine.Graphics;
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
    void Initialize(AssetManager assets, IAudioDevice? audioDevice, IGraphicsDevice device, ILogger logger);

    /// <summary>Advances demo simulation on the fixed timestep.</summary>
    void OnFixedUpdate(float fixedDeltaSeconds);

    /// <summary>Advances demo logic on the variable update.</summary>
    /// <param name="deltaSeconds">Variable frame delta in seconds.</param>
    /// <param name="totalSeconds">Total elapsed loop time in seconds.</param>
    /// <param name="input">Current frame input snapshot.</param>
    /// <param name="viewportSize">Logical client viewport size in pixels (for screen/world conversion).</param>
    void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize);

    /// <summary>Called before the 2D world pass for 3D rendering (Renderer3D.Begin/End/DrawScene).</summary>
    void OnRender3D();

    /// <summary>Called inside the world render pass after sprites (for world-space text/labels).</summary>
    /// <param name="renderer">Renderer inside a world <see cref="Renderer2D.Begin(Camera2D)"/> pass.</param>
    void OnRenderWorld(Renderer2D renderer);

    /// <summary>Called after the world pass for screen-space UI rendering.</summary>
    /// <param name="renderer">Renderer outside any pass; UI draws with BeginScreen/End.</param>
    /// <param name="viewportSize">Logical client viewport size in pixels.</param>
    void OnRenderScreen(Renderer2D renderer, Vector2 viewportSize);

    /// <summary>Called after the render passes with the world-pass renderer diagnostics.</summary>
    /// <param name="stats">Stats captured after the world pass <see cref="Renderer2D.End"/> (before UI).</param>
    void OnRenderComplete(Renderer2DStats stats);
}
