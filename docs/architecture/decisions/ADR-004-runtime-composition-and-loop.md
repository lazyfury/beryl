# ADR-004: Runtime Composition, Explicit Loop, and Presentation Ownership

- **Status:** Accepted (Phase 1 contract baseline — presented to the owner in the Wave 1 report)
- **Date:** 2026-12-23

## Context

Wave 1 of Phase 1 must fix the contracts between `Engine.Core`, `Engine.Platform`, `Engine.Graphics`,
`Engine.Graphics.OpenGL`, and `Engine.Runtime` before parallel implementation starts. The approved
higher-level documents require:

- A single rendering thread; OpenGL calls only in `Engine.Graphics.OpenGL`.
- The OpenGL context created and owned by the platform/window integration.
- Deterministic teardown with GPU resources disposed before the context.
- The runtime to distinguish event processing, fixed update, variable update, render, and present.
- `Engine.Runtime` to depend on abstractions only; `Sandbox.Game` as composition root.

Silk.NET 2.23 exposes both a callback-driven `IView.Run(...)` loop (with automatic buffer swapping via
`ShouldSwapAutomatically`) and an explicit manual loop via `Initialize()`, `DoEvents()`, and
`IGLContext.SwapBuffers()`.

## Problem

1. Who owns and drives the loop: Silk.NET's callback loop or an explicit loop driven by
   `Engine.Core.GameLoop`?
2. Who owns presentation (buffer swap)?
3. Who creates/initializes/disposes the window and graphics backend, given that the backend needs the
   context that only exists after the window is initialized?
4. Where does the graphics context abstraction live so that the OpenGL backend can load entry points
   without leaking Silk.NET types into public APIs?

## Considered alternatives

**A. Silk.NET callback loop (`Run` + Load/Update/Render events)** — less code, but frame phases, fixed
timestep accumulation, and shutdown are driven by the windowing library; automatic swapping conflicts
with explicit `Present`; harder to unit-test the loop in isolation.

**B. Runtime-driven explicit loop with injected abstractions (chosen)** — `EngineRuntime` drives the
loop using `IPlatformWindow.DoEvents()` and `IGraphicsDevice.Clear/Present`; `Engine.Core.GameLoop`
owns timing/fixed-step logic; `ShouldSwapAutomatically = false`; `VSync` still enabled. Predictable
phase order, fully testable Core logic, explicit shutdown.

**C. Runtime creates the OpenGL backend via a factory after initializing the window** — keeps all
lifecycle inside Runtime, but adds a factory indirection and makes Runtime responsible for disposing
objects created by the composition root, blurring ownership and test seams.

**D. Context abstraction in Engine.Graphics** — would require `Engine.Platform` to reference
`Engine.Graphics` (new edge) so the window can return it. The existing graph has
`Engine.Graphics.OpenGL -> Engine.Platform`, so placing `IGraphicsContext` in `Engine.Platform` needs no
new project references.

## Decision

1. **Explicit loop.** `EngineRuntime` drives each frame; the phases (events, fixed updates, variable
   update, render, present) are orchestrated by `Engine.Core.GameLoop` through `IGameLoopHost`.
   Silk.NET window options set `ShouldSwapAutomatically = false`; `VSync` remains configurable.
2. **Presentation belongs to the graphics device.** `IGraphicsDevice.Present()` swaps buffers via the
   platform context abstraction (`IGraphicsContext.SwapBuffers()`). Only the device presents.
3. **Composition root owns backend lifetimes.** `Sandbox.Game` creates, initializes, and disposes
   `IPlatformWindow` and `IGraphicsDevice` in strict order:
   `window.Initialize()` -> create/`device.Initialize()` -> construct `EngineRuntime` ->
   `runtime.Run()` -> `runtime.Dispose()` -> `device.Dispose()` -> `window.Dispose()`.
   `EngineRuntime` owns engine systems, application hooks, and the loop, and never disposes the window
   or device. The lifecycle order from `docs/architecture/lifecycle.md` is preserved; ownership of each
   step is explicit.
4. **Context abstraction lives in Engine.Platform.** `IGraphicsContext` exposes `MakeCurrent`,
   `SwapBuffers`, `SetSwapInterval`, `FramebufferWidth/Height`, and `nint GetProcAddress(string)`.
   The OpenGL backend loads entry points through this abstraction; no Silk.NET types appear in any
   public contract. The window owns the context; `IGraphicsContext` is not publicly disposable.
5. **Clear color in Milestone 1.** `Engine.Rendering` stays empty in Phase 1; `EngineRuntime` calls
   `IGraphicsDevice.Clear(RuntimeOptions.ClearColor)` during the render phase. Renderer2D/SpriteBatch
   will be introduced in Engine.Rendering in Phase 2 without changing these boundaries.

## Consequences

- The game loop is deterministic, unit-testable with fake `ITimeSource`/`IGameLoopHost`, and independent
  of Silk.NET's event loop behavior.
- Only one party swaps buffers, avoiding double swaps.
- Construction/disposal ordering is visible in `Sandbox.Game`; the runtime stays testable with fake
  window/device implementations and has no dependency on `Engine.Graphics.OpenGL`.
- `Engine.Runtime` assumes the window/device are initialized before `Run()`; misuse fails fast with
  clear exceptions rather than implicit initialization.
- Future GPU resources created by runtime-owned renderers must be released in `runtime.Dispose()` before
  the composition root disposes the device and window — matching lifecycle step 9/10.
- `Engine.Platform` contains both the window abstraction and the Silk.NET implementation; a later split
  into abstraction/implementation projects remains possible without changing this ADR's contracts.
