# ADR-007: Input Abstraction and Frame-Phase Integration

- **Status:** Accepted (implemented in Phase 3)
- **Date:** 2026-12-23
- **Owner approval:** Approved

## Context

Phase 3 introduces keyboard and mouse input so the Sandbox can control the 2D camera. The engine rules
require:

- Game code and public engine contracts must never expose Silk.NET or platform-specific types.
- Backends are isolated behind engine contracts (`Engine.Platform` currently owns the Silk.NET window
  and already references `Silk.NET.Input`).
- The runtime distinguishes event processing, fixed update, variable update, render, and present;
  simulation correctness must not depend on rendering frame rate.
- Input must be deterministic and unit-testable without opening a real window.
- The project reference graph must stay acyclic.

The roadmap already anticipated an `Engine.Input` module for keyboard/mouse/gamepad state abstraction
beyond the initial Silk.NET integration in `Engine.Platform`.

## Problem

Where should input contracts and state logic live, how should the game observe input (polling vs
callbacks), when in the frame should input be sampled, and who owns the platform input resources?

## Considered alternatives

**A. Extend `IPlatformWindow` with input query members (no new project).** Smallest change, but the
window contract grows with key/button methods, edge detection logic ends up coupled to the platform
backend, and game code reads input through a platform object instead of a dedicated system. Hard to test
without a window.

**B. Callback/event-driven input (`OnKeyDown`/`OnMouseMove` on `IApplication`).** Simple for UI-style
handling but forces the engine to drive application methods, complicates fixed-timestep determinism and
replays, and leaves buffering/edge semantics unspecified. Rejected.

**C. Dedicated `Engine.Input` module with polling state, Silk backend in `Engine.Platform` (chosen).**
`Engine.Input` owns backend-agnostic enums and frame-state logic; `Engine.Platform` implements the raw
`IInputSource` via Silk.NET.Input and exposes it through `IPlatformWindow.CreateInputSource()`. The
runtime advances the injected input system once per frame after event processing. Logic is deterministic
and testable with a fake source; no Silk types leak; game reads a stable polled API.

**D. `Engine.Input` directly wraps `Silk.NET.Input`.** Fewest types, but leaks a backend dependency into
an engine module and prevents testing with fakes or swapping providers. Rejected.

## Decision

1. **Module split.** Create `Engine.Input` with no engine project references initially (uses
   `System.Numerics.Vector2` directly, like `Engine.Scene`). Public surface:
   - backend-agnostic `Key` and `MouseButton` enums;
   - `IInputSource : IDisposable`: raw polled state — key/button down queries, mouse position, wheel
     delta accumulated for the current frame, and a frame-reset operation;
   - `IInputState`: read-only query surface (`IsKeyDown`, `WasKeyPressed`, `WasKeyReleased`,
     `IsMouseButtonDown`, `WasMouseButtonPressed`, `WasMouseButtonReleased`, `MousePosition`,
     `MouseDelta`, `ScrollDelta`); `IInputSystem : IInputState` adds `Update()`;
   - `InputSystem : IInputSystem`: wraps an `IInputSource`, snapshots it in `Update()`, tracks
     previous/current state, and resets source frame-scoped deltas at the end of `Update()`.
2. **Platform backend.** `Engine.Platform` references `Engine.Input` and implements `SilkInputSource`
   around `IInputContext` obtained from the initialized window. It maps Silk.NET keys/buttons to engine
   enums, aggregates connected keyboards/mice, normalizes wheel values to a documented unit, and clears
   held state on focus loss. `IPlatformWindow.CreateInputSource()` returns `IInputSource` and throws if
   the window has not been initialized.
3. **Read model: polling.** Game code polls `InputSystem` during `OnFixedUpdate`/`OnUpdate`/`OnRender`.
   Edge flags (`WasKeyPressed`/`WasKeyReleased` and mouse equivalents) are true only in the frame where
   the transition occurred. There are no application input callbacks in Phase 3.
4. **Frame-phase integration.** `Engine.Input` is an engine system: `EngineRuntime` accepts an optional
   injected input system and calls `Update()` exactly once in `ProcessEvents()`, after
   `IPlatformWindow.DoEvents()` and before any fixed/variable update in that frame. All fixed updates in
   a catch-up frame observe the same input snapshot; edges do not repeat. The composition root shares
   the same `InputSystem` instance with the application; the runtime does not expose it publicly.
5. **Ownership and lifetime.** The composition root creates the `IInputSource` from the window after the
   window is initialized and owns it. Teardown order: `runtime.Dispose()` → application GPU/texture
   disposal → `inputSource.Dispose()` (releasing the Silk input context while the window still exists) →
   `device.Dispose()` → `window.Dispose()`.
6. **Dependency edges.** Add `Engine.Platform → Engine.Input`, `Engine.Runtime → Engine.Input`, and
   `Sandbox.Game → Engine.Input`, recorded in `docs/architecture/module-dependencies.md`. No new package
   references are added (`Silk.NET.Input 2.23.0` is already pinned). `Engine.Core`, `Engine.Scene`, and
   `Engine.Rendering` remain input-free.
7. **Scope.** Keyboard and mouse only in Phase 3; gamepad, text input, action mapping, cursor capture,
   and raw mouse motion are deferred to later phases.

## Consequences

- Input state and edge detection are unit-testable with a fake `IInputSource`, independent of a window
  or graphics context; the runtime stays backend-agnostic.
- Game code gains an ergonomic polled input API with no Silk.NET types; adding a different input backend
  later means implementing `IInputSource` only.
- `IPlatformWindow` and `EngineRuntime` gain additive contract members, coordinated in Phase 3 Wave 1.
- Input is sampled once per rendered frame: extremely short taps between frames may be missed if the
  backend only reports held state at poll time (Silk/GLFW state is event-driven; verify on each platform).
- Focus loss handling must be implemented in the platform source to avoid stuck keys; this is a
  documented backend responsibility.
- Mouse coordinates are logical client pixels (top-left origin, +Y down); converting to world space is
  application/rendering work, not part of `Engine.Input`.
