# Phase 1 Plan — Engine Core and OpenGL Window (Milestone 1)

This document is the execution plan for Phase 1. It records the Wave 1 contract baseline and the
work packages for the remaining waves. [`AGENTS.md`](../AGENTS.md) rules and
[`docs/architecture/`](architecture/overview.md) constraints apply unchanged.

## 1. Goal and Acceptance Criteria

Goal: a runnable .NET 10 Sandbox that opens a desktop window with an OpenGL 3.3 Core Profile
context, runs a controlled fixed/variable game loop, clears the framebuffer to a configurable
color, presents frames, and shuts down deterministically.

| # | Acceptance criterion | Verified by |
| --- | --- | --- |
| 1 | Solution builds under .NET 10 | `dotnet build` (0 warnings) |
| 2 | Sandbox application starts | Manual run |
| 3 | Desktop window is created | Manual run / QA log |
| 4 | OpenGL 3.3 Core Profile is initialized | Backend validation + logged `GL_VERSION` / profile |
| 5 | Controlled game loop runs | Unit tests + runtime log |
| 6 | Window events are processed | Close request ends loop cleanly |
| 7 | Framebuffer clears to configurable color | Manual run / QA check |
| 8 | Frames are presented correctly | Manual run / QA check |
| 9 | Window closing triggers orderly shutdown | Exit code 0 + lifecycle log |
| 10 | Resources released before context destruction | Lifecycle log order + manual QA |

Out of scope (unchanged): SpriteBatch, shaders/buffers/textures, Scene/ECS, editor, physics, audio,
Vulkan, async uploads, multiple render threads, full input system.

## 2. Wave 1 Contract Baseline (Done)

Public contracts live in code with XML documentation. Interfaces and data contracts are **frozen**
for Phase 1; changes require Architecture Agent coordination and owner approval.

### 2.1 Engine.Mathematics

| File | Type | Purpose |
| --- | --- | --- |
| `Color.cs` | `readonly record struct Color(float R, float G, float B, float A = 1f)` | RGBA color used by graphics/rendering contracts |

`Color` lives in Mathematics so Scene/Rendering/Graphics can use it without depending on
`Engine.Graphics`. Built-in constants: `Black`, `White`, `Transparent`; helpers: `FromBytes`,
`ToVector4`, `FromVector4`.

### 2.2 Engine.Core (namespace `Engine.Core`)

| File | Type | Purpose |
| --- | --- | --- |
| `LogLevel.cs` | `enum LogLevel` | Trace, Debug, Information, Warning, Error, Critical |
| `ILogger.cs` | `interface ILogger` | `bool IsEnabled(LogLevel)`, `void Log(LogLevel, string, Exception?)` |
| `ITimeSource.cs` | `interface ITimeSource` | `TimeSpan Elapsed { get; }` monotonic clock abstraction |
| `GameTime.cs` | `readonly record struct GameTime` | `TotalTime`, `DeltaTime`, `FixedDeltaTime`, `FixedUpdateCount`, `InterpolationAlpha` |
| `GameLoopOptions.cs` | `sealed class GameLoopOptions` | `FixedTimestep` (1/60 s), `MaxCatchUpSteps` (5), `MaxFrameDelta` (250 ms) |
| `IGameLoopHost.cs` | `interface IGameLoopHost` | Loop phase callbacks: `ProcessEvents`, `FixedUpdate`, `Update`, `Render`, `Present`, `IsStopRequested` |
| `IApplication.cs` | `interface IApplication` | Game lifecycle hooks: `OnStart`, `OnFixedUpdate`, `OnUpdate`, `OnStop` |

To be implemented in Wave 2 (same namespace):

| Type | Public API | Notes |
| --- | --- | --- |
| `StopwatchTimeSource` | `sealed class : ITimeSource` | Wraps `System.Diagnostics.Stopwatch` |
| `ConsoleLogger` | `sealed class : ILogger` | Console sink with minimum level |
| `LoggerExtensions` | static extensions | `LogTrace/LogDebug/LogInformation/LogWarning/LogError/LogCritical` convenience helpers (optional if kept trivial) |
| `GameLoop` | `sealed class` — `GameLoop(IGameLoopHost host, GameLoopOptions options, ITimeSource timeSource)`, `GameLoopOptions Options`, `GameTime CurrentTime`, `bool IsStopped`, `void Run()`, `bool Tick()` | `Tick()` runs one frame and returns `false` when the loop should stop |

**GameLoop invariants**

1. On the first tick, elapsed time is measured from the first `ITimeSource.Elapsed` reading; the
   first frame delta is `0` (no huge initial delta).
2. Frame elapsed is clamped to `MaxFrameDelta`; negative elapsed is treated as zero.
3. `accumulator += clampedElapsed`; while `accumulator >= FixedTimestep` and steps < `MaxCatchUpSteps`:
   invoke `host.FixedUpdate(FixedTimestep)`, subtract `FixedTimestep`, increment step count.
4. If the catch-up cap is reached, remaining accumulator time beyond what was consumed is discarded
   (do not carry an unbounded backlog). Document the exact policy in the implementation.
5. `GameTime.InterpolationAlpha = accumulator / FixedTimestep` in `[0, 1)`.
6. Order per tick: `host.ProcessEvents()`; if `host.IsStopRequested` stop without rendering;
   fixed updates; `host.Update(gameTime)`; `host.Render(gameTime)`; `host.Present()`;
   return `!host.IsStopRequested`.
7. Constructor validates: `FixedTimestep > 0`, `MaxCatchUpSteps >= 1`, `MaxFrameDelta >= 0`.

### 2.3 Engine.Platform (namespace `Engine.Platform`)

| File | Type | Purpose |
| --- | --- | --- |
| `WindowSize.cs` | `readonly record struct WindowSize(int Width, int Height)` | Logical/framebuffer sizes in pixels |
| `WindowOptions.cs` | `sealed class WindowOptions` | `Title` ("MyGameEngine"), `Width` (1280), `Height` (720), `VSync` (true) |
| `IGraphicsContext.cs` | `interface IGraphicsContext` | `IsCurrent`, `FramebufferWidth/Height`, `MakeCurrent()`, `SwapBuffers()`, `SetSwapInterval(int)`, `nint GetProcAddress(string)` |
| `IPlatformWindow.cs` | `interface IPlatformWindow : IDisposable` | `IsInitialized`, `IsCloseRequested`, `Size`, `FramebufferSize`, `GraphicsContext?`, `Initialize()`, `DoEvents()`, `RequestClose()`, `Dispose()` |

Rules:

- `IPlatformWindow.Initialize()` creates the native window and an **OpenGL 3.3 Core Profile**
  context (forward-compatible flags are permitted/required on macOS) and makes it current on the
  calling thread. After `Initialize()`, `GraphicsContext` is non-null.
- `IGraphicsContext` is owned by the window; it is **not** `IDisposable` publicly. Destroying the
  context is part of `IPlatformWindow.Dispose()`.
- `IPlatformWindow.DoEvents()` only pumps/dispatches events; it must not render or swap buffers.
- The concrete Silk.NET implementation is added in Wave 2 (for example `SilkPlatformWindow`),
  constructor `(WindowOptions options, ILogger logger)`. It maps to
  `Window.Create` with `WindowOptions.API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(3, 3))`,
  `VSync` from options, and `ShouldSwapAutomatically = false` (presentation is explicit).
- Silk.NET types must not appear in any public signature of `Engine.Platform`.

### 2.4 Engine.Graphics (namespace `Engine.Graphics`)

| File | Type | Purpose |
| --- | --- | --- |
| `GraphicsDeviceInfo.cs` | `sealed record GraphicsDeviceInfo` | Backend, ApiVersion, VersionString, Vendor, Renderer, ShadingLanguageVersion |
| `GraphicsException.cs` | `class GraphicsException : Exception` | Diagnostics for initialization/operation failures |
| `IGraphicsDevice.cs` | `interface IGraphicsDevice : IDisposable` | `IsInitialized`, `Info`, `Initialize()`, `Clear(Color)`, `Present()` |

Rules:

- `Initialize()` binds to the current context, loads functions, and validates **OpenGL ≥ 3.3 with a
  Core profile**; failure throws `GraphicsException` with the reported version/profile.
- `Clear(Color)` sets the clear color and clears the color attachment, keeping the viewport matched
  to the current framebuffer size (`IGraphicsContext.FramebufferWidth/Height`).
- `Present()` swaps buffers. No other module swaps buffers.
- `Dispose()` releases the loader/binding object. Must be called while the context is still current.
- No resource contracts (shaders, buffers, textures, framebuffers) in Milestone 1.

### 2.5 Engine.Runtime (namespace `Engine.Runtime`)

| File | Type | Purpose |
| --- | --- | --- |
| `RuntimeOptions.cs` | `sealed class RuntimeOptions` | `LoopOptions` (GameLoopOptions), `ClearColor` (default dark blue-grey) |

To be implemented in Wave 4:

```text
sealed class EngineRuntime : IDisposable
    ctor(IPlatformWindow window, IGraphicsDevice graphicsDevice,
         IApplication application, RuntimeOptions options, ILogger logger)
    GameTime CurrentTime { get; }
    bool IsRunning { get; }
    void Run();           // app.OnStart -> loop -> app.OnStop (also on failure path)
    void RequestStop();
    void Dispose();       // idempotent; releases runtime-owned systems only
```

`EngineRuntime` implements `IGameLoopHost`:

- `IsStopRequested` = internal stop flag OR `window.IsCloseRequested`.
- `ProcessEvents` -> `window.DoEvents()`.
- `FixedUpdate` -> `application.OnFixedUpdate(dt)`.
- `Update` -> `application.OnUpdate(gameTime)`.
- `Render` -> `graphicsDevice.Clear(options.ClearColor)` (Milestone 1; no Engine.Rendering code yet).
- `Present` -> `graphicsDevice.Present()`.

`EngineRuntime` does **not** own, initialize, or dispose the window or graphics device; the
composition root does (see ADR-004).

### 2.6 Engine.Rendering, Engine.Graphics.OpenGL, Sandbox

- `Engine.Rendering`: empty in Phase 1; Renderer2D/SpriteBatch arrive in Phase 2.
- `Engine.Graphics.OpenGL`: Wave 3 implements `OpenGLGraphicsDevice : IGraphicsDevice`
  (constructor `(IGraphicsContext context, ILogger logger)`).
- `Sandbox.Game`: Wave 4 implements `SandboxApplication : IApplication` and the composition root in
  `Program.cs`.

## 3. Composition and Lifecycle (Target Flow)

1. Sandbox creates `ConsoleLogger`, `WindowOptions`, `IApplication` (`SandboxApplication`).
2. Sandbox creates concrete `SilkPlatformWindow` and calls `Initialize()` (steps 2–3: window + context).
3. Sandbox reads `window.GraphicsContext`; creates `OpenGLGraphicsDevice(context, logger)` and calls
   `Initialize()` (step 4: backend binds and validates GL 3.3 Core).
4. Sandbox creates `EngineRuntime(window, device, app, options, logger)`.
5. `EngineRuntime.Run()` runs `app.OnStart()` (steps 5–6), the game loop (step 7), and `app.OnStop()`
   on normal exit and on failure (step 8).
6. Sandbox teardown in strict order: `runtime.Dispose()` -> `device.Dispose()` (step 9–10, context
   still alive and current) -> `window.Dispose()` (step 11, destroys context then window).
7. Program returns 0 on orderly close, non-zero on failure after logging the error.

## 4. Wave Plan and Work Packages

| Wave | Owner | Status |
| --- | --- | --- |
| 1 | Architecture | Done |
| 2 | Core + Platform | Done (`GameLoop`/clock/logger + unit tests; `SilkPlatformWindow`) |
| 3 | Graphics.OpenGL | Done (`OpenGLGraphicsDevice`) |
| 4 | Runtime + Sandbox | Done (`EngineRuntime` + sandbox composition; smoke run passed on macOS) |
| 5 | QA | Automated checks done; visual/manual acceptance and Windows/Linux runtime checks pending |

### Wave 1 — Architecture Agent (done)

- Landed contracts listed in section 2 and ADR-004.
- Updated `lifecycle.md`, `rendering.md`, `overview.md`, `module-dependencies.md`, README/AGENTS status.
- Builds with 0 warnings.

### Wave 2 — Core Agent (parallel with Platform Agent)

Deliverables:

- `StopwatchTimeSource`, `ConsoleLogger`, `GameLoop` and (if useful) `LoggerExtensions` in `Engine.Core`.
- Unit tests in `Tests/Engine.Core.Tests`:
  - `Color`: byte/vector conversions and equality (`Tests/Engine.Mathematics.Tests` — may be done by QA or Core).
  - `GameLoop`: first tick delta 0; fixed updates per elapsed time; accumulator remainder and
    `InterpolationAlpha`; `MaxFrameDelta` clamping; negative delta treated as zero; `MaxCatchUpSteps`
    cap discards excess backlog; stop flag checked after event processing (no Render/Present) and
    after a completed tick; validation of invalid options.
  - Test with a fake `ITimeSource` and fake `IGameLoopHost`; no real clock/window.
- Public API XML docs, 0 warnings, only `Engine.Core` modified.

### Wave 2 — Platform Agent (parallel with Core Agent)

Deliverables:

- `SilkPlatformWindow : IPlatformWindow` (+ internal `IGraphicsContext` adapter) in `Engine.Platform`.
- Explicit `GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(3, 3))`.
- `ShouldSwapAutomatically = false`, `VSync` from options, `Window.Create`, `Initialize`, event hookup
  for close/resize, `DoEvents`, `RequestClose`, deterministic `Dispose` (context then window).
- Never expose Silk.NET types in public signatures. Alias Silk `WindowOptions` inside the file.
- Input: no public input abstraction in Phase 1; Silk.NET.Input stays a package dependency for later.
- Report native/runtime behavior (GLFW/SDL backend chosen, any macOS/DPI caveats).

### Wave 3 — Graphics.OpenGL Agent (after Platform contract is implemented; may start once Wave 2 interfaces compile)

Deliverables:

- `OpenGLGraphicsDevice : IGraphicsDevice` in `Engine.Graphics.OpenGL`.
- Load GL via `GL.GetApi(context.GetProcAddress)` (or a small `INativeContext` adapter delegating to
  `IGraphicsContext.GetProcAddress` if needed); dispose the GL binding in `Dispose()`.
- `Initialize()`: verify context current, query `GL_VERSION`/`GL_RENDERER`/`GL_VENDOR`/shading language
  version, parse version, confirm ≥ 3.3 and Core profile; throw `GraphicsException` with diagnostics if not.
- `Clear(Color)`: keep `glViewport` in sync with `IGraphicsContext.FramebufferWidth/Height`, set clear
  color, clear color buffer.
- `Present()`: `context.SwapBuffers()`.
- Only `Engine.Graphics.OpenGL` may call OpenGL. No new project references.
- Validation: a small runtime check through Sandbox integration in Wave 4/5.

### Wave 4 — Runtime & Sandbox Integration (after Wave 2 + Wave 3 build)

Deliverables:

- `EngineRuntime : IGameLoopHost, IDisposable` in `Engine.Runtime` per section 2.5.
- `SandboxApplication : IApplication` and `Program.cs` composition root per section 3.
- Configurable clear color (via `RuntimeOptions.ClearColor`), lifecycle logs (window size, requested and
  actual GL version/renderer, teardown order), exit codes.
- Exception-safe teardown: runtime/device/window disposal still runs; failures logged.

### Wave 5 — QA Agent

Deliverables:

- Run full build + tests (0 warnings), report exact commands/results.
- Audit project references against `docs/architecture/module-dependencies.md` (no forbidden edges;
  no Silk.NET/OpenGL types in public engine APIs; only `Engine.Graphics.OpenGL` calls GL).
- Manual/integration verification on a real desktop (macOS on the current dev machine; Windows/Linux
  if available): window appears, clear color visible, close button exits with code 0, logs show
  GPU/backend disposed before context/window destroyed.
- Clearly report any test not executed or blocked by environment constraints (headed GL window).

## 5. Interface Change Control

- Contracts in section 2 are the baseline for parallel work. Do not change public signatures without
  coordinating with the Architecture Agent and recording the change in `docs/architecture/` plus the
  task report.
- Do not add new project references. Current graph is unchanged.
- Do not add third-party packages. Tests use the existing xUnit tooling.

## 6. Wave 5 QA Status (current)

Executed on the macOS dev machine (Apple M4, .NET SDK 10.0.405):

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 15 passed, 0 failed (`Engine.Core.Tests` 11, `Engine.Mathematics.Tests` 4).
- Dependency audit: project references unchanged; no Silk.NET/OpenGL types in `Engine.Core`,
  `Engine.Graphics`, `Engine.Rendering` or `Engine.Runtime`; only `Engine.Graphics.OpenGL` calls OpenGL.
- Sandbox smoke run: `dotnet run --project Sandbox/Sandbox.Game -- --exit-after-frames=30`
  - exit code 0, orderly `OnStart` → loop → `OnStop` → teardown log order;
  - window 1280×720 logical, framebuffer 2560×1440 (Retina HiDPI);
  - requested OpenGL 3.3 Core; driver reported `4.1 Metal - 90.5`, `Apple M4`, `GLSL 4.10`
    (macOS returns the highest Core version for a forward-compatible request; validation accepts ≥ 3.3 Core);
  - first run used `new Silk.NET.Windowing.WindowOptions()` (struct) → `IsVisible=false`, so the window was
    hidden (dock icon only, no error, unthrottled frames). Fixed by starting from `WindowOptions.Default`
    and setting `IsVisible = true`; re-run: 30 frames in ~0.27 s game time, 16 fixed updates, exit code 0.

Not yet verified:

- Visual confirmation that the clear color is rendered correctly (requires looking at the window).
- Real window-manager close (close button) — the smoke mode uses `RequestStop`; the close path
  uses the same loop stop check, but a manual close check is still recommended.
- VSync frame pacing: after making the window visible the smoke run paced at ~9–17 ms per frame; exact
  refresh-rate behavior on macOS was not measured. Verify manually if pacing matters.
- Windows and Linux runtime execution (build-level checks only on those platforms when available).

## 7. Known Risks and Notes

- `Silk.NET.Windowing 2.23.0` is a meta-package pulling `Windowing.Common`, `Windowing.Glfw`,
  `Windowing.Sdl` (and GLFW/SDL native bindings). Platform Agent should confirm the selected window
  platform works on macOS (GLFW is typically prioritized) and document it.
- macOS OpenGL is capped at 4.1 and marked deprecated by Apple; 3.3 Core forward-compatible is
  supported and expected. Compiler/driver warnings from macOS are acceptable, but GL loading/version
  validation must succeed.
- High-DPI: `FramebufferSize` may differ from logical `Size`; viewport/clear must use framebuffer size.
- VSync makes `SwapBuffers()` block; the loop's delta-time handling must tolerate blocking swaps.
- The current dev machine is macOS; Windows/Linux runtime checks may be blocked by environment and
  must be reported honestly if not executed.
