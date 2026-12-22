# Phase 1 Learning Notes — Knowledge and Concepts

Reference notes for contributors working on Milestone 1. Read alongside
[`docs/project-context.md`](../project-context.md) and
[`docs/architecture/lifecycle.md`](../architecture/lifecycle.md).

## 1. .NET 10 / C# Engineering Basics

- **SDK-style projects** target `net10.0`; `Directory.Build.props` is the single source of truth for
  `TargetFramework`, `Nullable`, `ImplicitUsings`, `LangVersion`, `Deterministic`.
- **Central Package Management** (`Directory.Packages.props`): every `PackageReference` is versionless;
  Silk.NET versions must stay aligned (currently `2.23.0`).
- **`global.json`** pins the SDK (`10.0.405`, roll-forward latest feature).
- **Nullable reference types** are enabled: public APIs must not have ambiguous nullability.
- **`IDisposable`** is the deterministic cleanup mechanism for native/GPU resources; do not rely on
  finalizers.
- **`System.Diagnostics.Stopwatch`** provides a monotonic high-resolution clock; do not use
  `DateTime.Now` for delta time.
- **xUnit** runs deterministic unit tests; test projects reference only the project under test.

## 2. Layering and Dependency Inversion

- Project references form an acyclic graph (`docs/architecture/module-dependencies.md`).
- Abstractions live below implementations:
  - `Engine.Platform` defines the window/context abstraction; the Silk.NET implementation lives inside
    the same project, hidden behind `IPlatformWindow`/`IGraphicsContext`.
  - `Engine.Graphics` defines `IGraphicsDevice`; `Engine.Graphics.OpenGL` implements it.
  - `Engine.Runtime` depends only on `Engine.Platform`, `Engine.Graphics`, `Engine.Core`,
    `Engine.Rendering` — never on `Engine.Graphics.OpenGL`.
- **Composition root**: `Sandbox.Game` is the only place that constructs concrete backends and wires
  them into the runtime (see ADR-004).
- **Pure constructor injection**: no DI container, no static service locator, no static mutable state.
- **Interfaces only at real boundaries**: keep `Engine.Graphics` contracts minimal for Milestone 1.

## 3. Application Lifecycle and Ownership

- Phases: `Created -> Initialized -> Running -> Stopping -> Disposed` (explicit and ordered).
- Startup order (12 steps in `lifecycle.md`):
  1. Create application (sandbox/game object)
  2. Initialize platform/window
  3. Create graphics context (owned by the window/platform)
  4. Initialize graphics backend (binds to current context, validates GL 3.3 Core)
  5. Initialize engine systems
  6. Start application (`IApplication.OnStart`)
  7. Run game loop
  8. Stop application/systems (`IApplication.OnStop`)
  9. Dispose GPU resources (while context is current)
  10. Dispose graphics backend
  11. Destroy window/context
  12. Exit
- Shutdown is the reverse of construction. Disposal is idempotent and must also run on failure paths.
- **Invariant**: no GPU resource is created or destroyed after the context starts being torn down.
- **Phase 1 ownership split (ADR-004)**: the sandbox composition root creates, initializes, and disposes
  `IPlatformWindow` and `IGraphicsDevice` in strict order; `EngineRuntime` owns engine systems, the
  application hooks, and the loop, and never disposes the window/device.

## 4. Windows, Events, and Silk.NET (verified against 2.23.0)

- `Silk.NET.Windowing` 2.23.0 is a meta-package that pulls `Silk.NET.Windowing.Common`,
  `Silk.NET.Windowing.Glfw`, and `Silk.NET.Windowing.Sdl`. The concrete platform is chosen at runtime
  (`Window.PrioritizeGlfw()` / `PrioritizeSdl()` are available).
- Key API:
  - `Window.Create(WindowOptions)` -> `IWindow` (extends `IView`, implements `IGLContextSource`, `IDisposable`).
  - `IView`: `Initialize()`, `DoEvents()`, `DoUpdate()`, `DoRender()`, `Close()`, `IsClosing`,
    `IsInitialized`, `Size`, `FramebufferSize`, events `Load`, `Update`, `Render`, `Resize`,
    `FramebufferResize`, `Closing`, `FocusChanged`, `Run(Action)`.
  - `IWindow.GLContext` -> `IGLContext` (`MakeCurrent()`, `SwapBuffers()`, `SwapInterval(int)`,
    `IsCurrent`, `Handle`, function address lookup via `INativeContext`).
  - `WindowOptions` (Silk): `API`, `Size`, `Position`, `Title`, `WindowState`, `WindowBorder`,
    `VSync`, `ShouldSwapAutomatically`, `UpdatesPerSecond`, `FramesPerSecond`, `IsEventDriven`,
    `IsContextControlDisabled`, `Samples`, `PreferredDepthBufferBits`, `PreferredStencilBufferBits`,
    `SharedContext`, `IsVisible`.
- Requesting the context:
  `API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(3, 3))`.
- **Explicit loop**: Phase 1 does not use Silk's `Run(Action)` callback loop. The runtime owns the loop
  and calls the platform's `DoEvents()` each frame; rendering and presenting are explicit.
  Therefore `ShouldSwapAutomatically = false` (otherwise Silk would also swap buffers).
- `Closing` is a close *request*: the platform records it in `IsCloseRequested`; the runtime finishes
  orderly shutdown and the sandbox disposes resources before the process exits.
- High DPI: logical `Size` vs physical `FramebufferSize`; OpenGL viewport/clear must use the
  framebuffer size.
- Input: `Silk.NET.Input` (also a meta-package over Common/Glfw/Sdl) is referenced by
  `Engine.Platform`, but Phase 1 defines no public input abstraction. Full input work is deferred.

## 5. OpenGL 3.3 Core Basics

- OpenGL is a **state machine**. Calls such as clear color, viewport, bound objects, and enabled
  capabilities act on the current context's state.
- **Context**: a driver-managed instance holding state and object namespaces.
  - A thread has at most one current context at a time.
  - A context is not safe for concurrent use from multiple threads.
  - All OpenGL work must happen on the thread that owns the context while it is current.
- **Core Profile** removes legacy fixed-function APIs; requires explicit objects such as VAOs and
  custom shaders. GLSL version for 3.3 Core is `#version 330 core`.
- **Function loading**: OpenGL entry points are resolved at runtime, not linked directly.
  - Silk.NET: `GL.GetApi(IGLContextSource | IGLContext | INativeContext | Func<string, IntPtr>)`.
  - Requires a current context before calling.
  - `GL` owns the loaded function table and implements `IDisposable`.
  - Our `Engine.Platform.IGraphicsContext` exposes `nint GetProcAddress(string)` so the backend can load
    functions without seeing Silk.NET context types. The backend must dispose the `GL` binding while the
    context is alive.
  - Validate with `glGetString(GL_VERSION | GL_RENDERER | GL_VENDOR | GL_SHADING_LANGUAGE_VERSION)`:
    require ≥ 3.3 and a Core profile; report clear diagnostics on failure.
- **Clearing and presenting**:
  - `glViewport(0, 0, framebufferWidth, framebufferHeight)` whenever the framebuffer size changes.
  - `glClearColor(r, g, b, a)` then `glClear(GL_COLOR_BUFFER_BIT)`.
  - The default framebuffer (0) is the window's back buffer.
  - Double buffering: render to back buffer; `SwapBuffers()` exchanges front/back = **Present**.
  - VSync (swap interval) makes the swap block to match display refresh.
  - Only one party may swap buffers; in Phase 1 it is `IGraphicsDevice.Present()` via
    `IGraphicsContext.SwapBuffers()`.
- Not in Milestone 1: shaders, VAOs/VBOs, textures, framebuffers/render targets, state caching.

## 6. Game Loop and Time

- Frame phases (fixed order): **Events -> Fixed updates -> Variable update -> Render -> Present**.
- **Delta time**: measured from an injected `ITimeSource`; first frame delta is 0; elapsed is clamped to
  `MaxFrameDelta` and negative values are treated as zero.
- **Fixed timestep with accumulator**:

  ```
  accumulator += clampedElapsed
  while accumulator >= fixedStep && steps < maxCatchUpSteps:
      FixedUpdate(fixedStep)
      accumulator -= fixedStep
      steps += 1
  // if capped, discard leftover backlog beyond the cap
  alpha = accumulator / fixedStep
  ```

  The catch-up cap prevents the "spiral of death". `alpha` is exposed as
  `GameTime.InterpolationAlpha` for future render interpolation.
- **Variable update** receives `GameTime` with `DeltaTime`, `TotalTime`, `FixedUpdateCount`,
  `InterpolationAlpha`.
- Simulation correctness must not depend on rendering frame rate.
- **Testability**: `GameLoop` takes `ITimeSource`, `GameLoopOptions`, and `IGameLoopHost`. Unit tests use
  a fake clock/host; `Tick()` allows stepping frames deterministically.
- Do not use `Thread.Sleep` to schedule frames; use VSync and the windowing layer.

## 7. Resource Ownership and Disposal

- One owner per resource; ownership is explicit in construction and documented.
- `IDisposable.Dispose()` is idempotent; do not rely on finalizers.
- Dispose GPU resources before the context is destroyed; never touch GL after context teardown.
- Raw GL handles (`uint`, `GLenum`, Silk types) must never appear in public engine APIs.
- Only `Engine.Graphics.OpenGL` may call OpenGL.
- Disposal order in the sandbox: `runtime.Dispose()` -> `device.Dispose()` -> `window.Dispose()`.

## 8. Cross-Platform Notes

- Window/context creation goes through Silk.NET's GLFW/SDL backends:
  Windows (WGL), Linux (GLX/EGL; X11/Wayland), macOS (CGL/NSOpenGL).
- macOS: OpenGL is deprecated but 3.3 Core forward-compatible works (max 4.1).
- High DPI scaling differs per platform — always use framebuffer size for viewport.
- File paths and asset lookup must remain platform-neutral.
- Runtime verification must be reported honestly per platform (executed vs blocked by environment).

## 9. Logging and Diagnostics

- `ILogger` in `Engine.Core`; no third-party logging library; injected, not static.
- Startup logs should include: window size/framebuffer size, requested GL version/profile, actual
  `GL_VERSION`/`GL_RENDERER`/shading language version, VSync state, clear color, exit reason.
- Lifecycle log lines are also an observable proof of teardown order for QA.

## 10. Testing Discipline

- Deterministic logic gets unit tests: `Color` conversions, `GameLoop` accumulator/clamping/catch-up,
  lifecycle ordering with fakes, option validation.
- Window/context/GL behavior needs a real desktop environment; headed integration checks are manual
  unless a suitable environment is available. Clearly report executed / not executed / blocked tests.
- Never claim a test passed if it was not run.
- Every change: build affected projects (0 warnings), run relevant tests, verify reference graph.
