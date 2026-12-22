# ADR-013: Demo Feedback Iteration — Contact Events, Screen-Space Helpers, Render Stats

- **Status:** Accepted (implemented in Phase 9)
- **Date:** 2026-12-23
- **Owner approval:** Approved

## Context

The Sandbox capability demos (`docs/demos.md`) exercised rendering, animation, assets, input, physics
and audio together and exposed concrete gaps: no collision/trigger notifications for gameplay or
audio, no mouse-to-world conversion helper despite `IInputState.MousePosition` being logical client
pixels, and no renderer diagnostics to confirm batching behavior under stress. Phase 8+ feature work
was paused; this iteration addresses those three gaps without new modules, packages or reference
edges.

## Problem

1. How should physics contacts be surfaced so subscribers can react safely (play audio, destroy/spawn
   entities) without violating backend locking rules?
2. Where should screen↔world conversion live given rendering has no dependency on platform/window
   sizes?
3. What minimal renderer diagnostics are useful for demos and tests without adding a profiling system?

## Considered alternatives

**A. Fire physics contact callbacks synchronously inside Aether's callbacks.** Simple, but the world
is locked during `Step`; user code spawning/destroying bodies or calling physics APIs risks backend
exceptions/reentrancy. Rejected.

**B. Expose backend contact objects directly.** Leaks `nkast.Aether.*` types into public API and
couples game code to the backend. Rejected.

**C. Queue contact events during `Step`, dedupe per fixture pair, dispatch after `Step` returns
(chosen).** Engine-owned `PhysicsContact` record carries entities + trigger flag; subscribers run on
the stepping thread with the solver unlocked and may modify the scene safely. Backend stays internal.

**D. Put screen↔world conversion in a window/platform helper.** Would couple rendering math to
platform types or require app services; `Camera2D` already owns position/zoom/projection. A pure
method taking viewport size keeps `Engine.Rendering` independent.

**E. Expose live draw/batch counters or a profiler object.** Live counters complicate semantics and
profiling infrastructure is premature; per-frame immutable `Renderer2DStats` finalized in `End()` is
sufficient for demos/tests.

## Decision

1. **Physics contacts.**
   - Add `PhysicsContact(Entity EntityA, Entity EntityB, bool IsTrigger)` in `Engine.Physics`.
   - `PhysicsSystem` gains events `ContactBegun` and `ContactEnded`, raised after `Step` finishes
     (after world step/force clear/sync). Backend fixture callbacks append to per-scene queues; duplicate
     backend callbacks for the same fixture pair in one step are deduplicated (canonical both-order
     pair set). `IsTrigger` is true if either fixture is a sensor.
   - Event handlers may destroy/spawn entities; physics cleans up removed bodies on the next step.
     Payload excludes manifold points/normals for now.
2. **Camera screen-space helpers.** `Camera2D.ScreenToWorld(Vector2 screenPosition, Vector2
   viewportSize)` and `WorldToScreen(Vector2 worldPosition, Vector2 viewportSize)` use logical client
   pixels (top-left origin, +Y down), `Position`, `OrthographicSize`, and viewport aspect ratio.
   Inputs are validated (finite/positive viewport, finite positions, positive finite orthographic
   size). No platform dependency; callers supply the logical viewport size.
3. **Renderer stats.** Add `Renderer2DStats(int QuadCount, int DrawCallCount, int MaxQuadsInBatch)` and
   `Renderer2D.Stats`, reset in `Begin()` and finalized in `End()`; zero-sized framebuffer frames
   report zero. Counters track submitted quads, flushes/draw calls, and largest batch flush.
4. **Sandbox integration.** `IDemo.OnUpdate` receives the current logical viewport size supplied by
   the composition root from `IPlatformWindow.Size`; `IDemo.OnRenderComplete` receives
   `Renderer2DStats`. The `physics` demo spawns bodies at the left-click cursor via
   `Camera.ScreenToWorld`, subscribes to `ContactBegun` for first-contact logging and cooldown-limited
   impact audio, and unsubscribes/disposes cleanly. The `stress` demo logs renderer stats alongside
   frame timing.
5. **Scope/dependencies.** No new projects, NuGet packages or project references; additive public APIs
   in `Engine.Physics` and `Engine.Rendering` only. Remaining demo gaps (text/HUD, serialization,
   audio pooling, platform/input polish, 3D) stay future work.

## Consequences

- Demos/gameplay can react to collisions/triggers safely (audio, score, despawn) without backend
  types or solver-lock hazards; contact events are deterministic per step and testable with real
  Aether stepping.
- Mouse picking/click-spawning works with logical DPI-correct coordinates; rendering remains free of
  platform/window dependencies.
- Batching behavior is observable (`quads=2800, drawCalls=2, largestBatch=2500`) and testable without
  instrumenting GL calls; not a GPU profiler.
- Additive API surface; no breaking changes. Manifold/impact payloads and event filters remain future
  extensions.
