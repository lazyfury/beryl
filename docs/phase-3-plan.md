# Phase 3 Plan — Input System and Interactive Camera

**Status: Accepted** — automated checks passed and the owner confirmed manual interactive acceptance
of the Sandbox input demo.

Phase 3 follows Phase 2 (Scene foundation + 2D renderer; 2A and 2B implemented, 2B visual acceptance
verified on macOS). It introduces backend-agnostic input, the first engine system driven by the runtime
frame phases, and an interactive Sandbox demo.

Rules from [`AGENTS.md`](../AGENTS.md) and ADRs 001–006 apply unchanged. The input decisions are recorded
in [ADR-007](architecture/decisions/ADR-007-input-abstraction.md) (Accepted — owner approved, implemented).

## 1. Scope

In scope:

- New `Engine.Input` module: backend-agnostic key/button enums, raw input source contract, and a
  polled `InputState`/`InputSystem` that tracks per-frame state and edge transitions deterministically.
- Silk.NET input integration in `Engine.Platform` (`SilkInputSource`), exposed without leaking Silk.NET
  or platform types into public contracts.
- Runtime integration: input is advanced once per frame after event processing and before fixed update.
- Sandbox demo: WASD/arrow-key camera panning, mouse-wheel zoom, Escape to request stop.
- Unit tests for input state transitions, mouse delta, scroll accumulation/reset, and multi-key handling.
- Documentation: ADR-007, module dependency updates, lifecycle frame-phase note, README/roadmap status.

Out of scope (unchanged from roadmap):

- Gamepad, touch, text/IME input, action mapping/rebinding, input recording/replay, input buffering.
- Cursor capture, cursor visibility modes, raw mouse motion, UI focus handling, on-screen widgets.
- Asset handles/caching, audio, physics, animation, editor, 3D renderer, render targets, asynchronous
  uploads, multiple rendering threads, Vulkan.

## 2. Architecture (owner approved)

See [ADR-007](architecture/decisions/ADR-007-input-abstraction.md). Summary of the decisions:

1. **New `Engine.Input` project** (contracts + deterministic state logic, no engine project references;
   uses `System.Numerics.Vector2`). `Engine.Platform` references `Engine.Input` and implements the
   Silk.NET backend, mirroring how `Engine.Graphics.OpenGL` implements `Engine.Graphics`.
2. **Polling with per-frame edges** instead of application callbacks: `IInputSource` exposes raw current
   state (keys down, mouse buttons down, mouse position, wheel delta accumulated for the frame).
   `InputSystem` snapshots the source once per frame (`Update()`), computes `IsKeyDown`,
   `WasKeyPressed`, `WasKeyReleased`, `IsMouseButtonDown`, `WasMouseButtonPressed`,
   `WasMouseButtonReleased`, mouse position/delta, and scroll delta, then resets the source's
   frame-scoped deltas.
3. **Platform exposure:** `IPlatformWindow.CreateInputSource()` creates and returns an `IInputSource`
   (disposable; throws if the window is not initialized). The composition root owns the source and
   disposes it before the window/context.
4. **Runtime hook:** `EngineRuntime` accepts an optional injected `IInputSystem`; `ProcessEvents()` calls
   `IPlatformWindow.DoEvents()` and then advances the input system exactly once. The runtime does not
   expose input to game code; the composition root shares the same `InputSystem` instance with the
   application as `IInputState` (read-only). `Engine.Core`, `Engine.Scene` and `Engine.Rendering` stay
   input-free.
5. **Key model:** backend-agnostic `Key` and `MouseButton` enums in `Engine.Input`; the Platform backend
   maps Silk.NET key/button values and aggregates input across connected devices. Unknown/unhandled
   keys are ignored, never exposed as raw Silk types.
6. **Frame semantics:** input is sampled once per rendered frame. `OnFixedUpdate` calls in the same frame
   all observe the same snapshot (edge flags do not repeat across catch-up steps); `OnUpdate` and
   `OnRender` observe the same snapshot.
7. **Robustness:** focus loss or window deactivation clears held keys/buttons (no stuck input); scroll
   delta is reset every frame even if no events arrive.

## 3. Milestone 3 Waves

| Wave | Work package | Key deliverables | Status |
| --- | --- | --- | --- |
| 1 | Architecture contracts | Finalize/approve ADR-007; create `Engine.Input` project with `Key`, `MouseButton`, `IInputSource`, `IInputState`, `IInputSystem`, `InputSystem` public contracts; add `IPlatformWindow.CreateInputSource()`; add optional input hook to `EngineRuntime`; update `module-dependencies.md`, `lifecycle.md`, `overview.md`, `README.md` | Done |
| 2 | Input logic + tests | Implement `InputSystem` state/edge/delta bookkeeping; add `Tests/Engine.Input.Tests` with a fake `IInputSource` (deterministic, no window) | Done |
| 3 | Silk input backend | Implement `SilkInputSource` in `Engine.Platform`: create `IInputContext` from the initialized window, map keys/buttons, aggregate devices, track wheel accumulation, clear state on focus loss, dispose context deterministically | Done |
| 4 | Runtime + Sandbox | Wire input in `EngineRuntime.ProcessEvents()`; construct source/system in `Sandbox.Game` (composition root) and share with app; WASD/arrows pan camera, wheel zooms with clamped `OrthographicSize`, Escape calls `RequestStop()`; keep smoke mode and existing 2B demo | Done |
| 5 | QA | Build 0 warnings; full unit test run; dependency audit (no Silk/GL types in public contracts; no forbidden edges); smoke run `--exit-after-frames=60` exit code 0; manual interactive checks listed below; docs status update | Done |

## 4. Acceptance Criteria

Automated:

- `dotnet build` succeeds with 0 warnings and 0 errors.
- `dotnet test` passes all existing tests (59) plus new `Engine.Input` tests covering at least:
  - key/button down, pressed-once edge, released-once edge across frame updates;
  - multiple keys held simultaneously; repeated `Update()` with unchanged source produces no repeated
    pressed edges;
  - mouse position and mouse delta (including first-frame delta = 0);
  - scroll delta accumulation and reset on the next update;
  - source reset/`EndFrame` called exactly once per `Update()`;
  - invalid/uninitialized use throws clear exceptions.
- Dependency audit: `Engine.Input` has no backend/Silk references; only `Engine.Platform` references
  Silk.NET.Input; `Engine.Scene` and `Engine.Rendering` have no input dependency; graph remains acyclic.
- Sandbox smoke run exits with code 0 and ordered teardown logs.

Manual (macOS first, Windows/Linux when available):

- Window opens and still renders the Phase 2B scene (textured sprite, orbiting quad, colored quads).
- WASD and arrow keys move the camera smoothly; mouse wheel zooms in/out within clamps; Escape exits
  cleanly through the normal teardown path.
- Releasing all keys stops motion immediately; focus loss/regaining does not leave keys stuck.
- Window resize still renders correctly (viewport follows framebuffer size).

## 5. Planned Module Edges

| Edge | Reason | Status |
| --- | --- | --- |
| `Engine.Platform → Engine.Input` | Platform implements `SilkInputSource` and exposes it through `IPlatformWindow` | Added (Phase 3) |
| `Engine.Runtime → Engine.Input` | Runtime advances the injected input system after event processing | Added (Phase 3) |
| `Sandbox.Game → Engine.Input` | Composition root creates/shares the input system and reads input in the demo | Added (Phase 3) |

`Engine.Input` itself has no engine project references initially (uses `System.Numerics` directly, like
`Engine.Scene`). No new third-party packages: `Silk.NET.Input 2.23.0` is already pinned and referenced
by `Engine.Platform`. Any new edge is recorded in `docs/architecture/module-dependencies.md` before
implementation.

## 6. Delivered (Phase 3)

- `Engine.Input` (no project references): `Key`, `MouseButton`, `IInputSource`, `IInputState`,
  `IInputSystem`, `InputSystem`.
- `Engine.Platform`: `SilkInputSource` (key/button mapping, device aggregation, scroll accumulation,
  focus-loss suppression, deterministic disposal), `IPlatformWindow.CreateInputSource()`.
- `Engine.Runtime`: optional injected `IInputSystem`, advanced once per frame in `ProcessEvents()` after
  `DoEvents()`.
- `Sandbox.Game`: composition root creates `SilkInputSource` + `InputSystem`, shares `IInputState` with
  `SandboxApplication`, disposes the source before the device/window; WASD/arrows pan, wheel zooms
  (clamped 2–20), Escape requests stop; startup logs the controls.
- `Tests/Engine.Input.Tests`: 12 tests covering constructor validation, pre-update state, pressed/released
  edges, re-press, independent multi-key/multi-button edges, mouse position/delta, scroll capture/reset,
  reset call count, unknown key handling.

## 7. Verification

Automated (macOS, .NET SDK 10.0.405):

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 71 passed, 0 failed (Core 11, Mathematics 4, Scene 24, Rendering 15, Assets 5, Input 12).
- Sandbox smoke run `--exit-after-frames=30`: exit code 0; window + OpenGL init, input source creation,
  scene render loop and ordered teardown logs complete without errors.
- Dependency audit: `Engine.Input` has no project/package references; only `Engine.Platform` references
  `Silk.NET.Input`; `Engine.Core`/`Engine.Scene`/`Engine.Rendering` have no `Engine.Input` edge; graph is
  acyclic; no Silk/OpenGL types in public contracts.
- 2B scene rendering is unchanged by Phase 3; the smoke run clears, renders and presents without errors.

Manual interactive checks — **accepted by the owner** (macOS Sandbox run):

- WASD/arrow panning, mouse-wheel zoom clamps, Escape exit, focus-loss unstuck behavior, and resize
  rendering confirmed working. Windows/Linux runtime input behavior remains unverified.

## 8. Risks and Notes

- **Silk.NET input event timing:** `IInputContext` state is updated when window events are pumped; verify
  on macOS/GLFW that polling after `DoEvents()` reflects the current frame. If scroll or mouse position
  lags one frame on a backend, document the behavior rather than hiding it.
- **Wheel units:** Silk.NET scroll values are backend-dependent (ticks vs pixels). Normalize to a
  documented unit in `SilkInputSource` and clamp in the Sandbox camera controller.
- **Focus loss:** GLFW/SDL may not emit key-up events when the window loses focus; explicitly clear
  held state on focus loss to avoid stuck keys.
- **HiDPI coordinates:** `MousePosition` is reported in logical client pixels; document the coordinate
  space (origin, top-left, +Y down) and do not mix it with framebuffer pixels without an explicit
  conversion.
- **Key mapping coverage:** define an explicit map from Silk.NET keys to engine `Key` values; unmapped
  keys are ignored. Keep the engine enum compact but sufficient for 2D games (letters, digits, function
  keys, arrows, modifiers, space, enter, escape, tab, backspace, editing keys).
- **Fixed-step catch-up:** edge flags are sampled once per frame; catch-up fixed updates within one frame
  must not re-trigger a pressed edge. Document this in `lifecycle.md` and test it in `Engine.Input`.
- **Platform backend validation:** `Silk.NET.Input` API behavior differs between GLFW and SDL providers;
  verify the selected windowing provider on macOS at minimum, and report Windows/Linux as unverified if
  they cannot be run.

## 9. Change Control

- `Engine.Scene`, `Engine.Rendering` and `Engine.Core` public APIs remain unchanged in Phase 3.
- `IPlatformWindow` gains `CreateInputSource()`; `EngineRuntime` gains an optional input-system
  constructor parameter. Both are additive but coordinated as contract changes and recorded in ADR-007.
- New public module `Engine.Input` requires owner approval of the proposed ADR before implementation.
