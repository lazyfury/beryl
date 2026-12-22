# Phase 9 Plan — Demo Feedback Iteration: Contact Events, Screen-Space Helpers, Render Stats

**Status: Accepted** — owner confirmed acceptance (197 tests, demo smoke/visual checks).

Phase 9 follows the Sandbox capability demo evaluation (`docs/demos.md`). It addresses three concrete
gaps found while building the demos, without adding engine modules, packages or reference edges:

- **Physics contact events** — gameplay/demos can react to collisions/triggers (e.g., sounds).
- **Camera screen-space helpers** — convert logical mouse pixels to world coordinates and back.
- **Renderer2D diagnostics** — expose per-frame quad/draw-call/batch statistics.

Rules from [`AGENTS.md`](../AGENTS.md) and ADRs 001–012 apply unchanged. Decisions are recorded in
[ADR-013](architecture/decisions/ADR-013-demo-feedback-iteration.md).

## 1. Scope

In scope:

- `Engine.Physics`:
  - `PhysicsContact(Entity EntityA, Entity EntityB, bool IsTrigger)` record.
  - `PhysicsSystem.ContactBegun` / `ContactEnded` events raised after `Step` completes (solver
    unlocked), queued during the backend step so subscribers may safely modify/destroy entities.
  - One engine-level event per fixture pair per step (Aether invokes callbacks on both fixtures; events
    are deduplicated per step); `IsTrigger` true when either collider is a sensor.
- `Engine.Rendering`:
  - `Camera2D.ScreenToWorld(Vector2 screenPosition, Vector2 viewportSize)` and
    `WorldToScreen(Vector2 worldPosition, Vector2 viewportSize)`: logical client pixels (top-left
    origin, +Y down) ↔ world XY on the camera plane; validates finite/positive viewport and
    `OrthographicSize`.
  - `Renderer2DStats(QuadCount, DrawCallCount, MaxQuadsInBatch)` record and `Renderer2D.Stats`
    property finalized in `End()`; reset in `Begin()`; zero for empty/zero-sized frames.
- Sandbox demos:
  - `physics` demo subscribes to `ContactBegun` (logs first contact, plays tone with cooldown on
    impacts), supports **Left click** spawning at the cursor using `Camera.ScreenToWorld` (window
    logical size provided by composition root), keeps Space spawn; disposes/unsubscribes cleanly.
  - `stress` demo logs renderer stats (`quads`, `drawCalls`, `largestBatch`) with frame timings via
    `OnRenderComplete`.
  - `IDemo.OnUpdate` receives logical viewport size; app forwards viewport provider from
    `IPlatformWindow.Size` through the composition root.
- Tests: Camera screen mapping tests (corners/center/aspect/position/zoom, round-trip, invalid inputs),
  Renderer2D stats tests (quads/draw calls/largest batch, capacity flush, empty/zero framebuffer),
  Physics contact event tests (begin once with entities, sensor trigger flag, separation event,
  safe scene modification in handler).
- Documentation: ADR-013, `docs/demos.md` gap status update, phase-8 deferral stays, README/AGENTS/
  overview/module-dependencies status.

Out of scope (remaining demo gaps / future phases):

- On-screen text/HUD/font rendering pipeline; scene serialization/reset/prefabs; audio buffer
  sharing/voice pooling/music streaming; cursor capture/gamepad/UI demo selector; render-target
  diagnostics beyond basic counters; cross-platform runtime/OpenAL Soft packaging; 3D rendering.
- Changing `PhysicsSystem` solver/backend options; contact manifold points/normals (future extension).

## 2. Architecture

See [ADR-013](architecture/decisions/ADR-013-demo-feedback-iteration.md). Summary:

1. **Contact events are queued during the backend step and dispatched after `Step` finishes**, so
   Aether's world lock is released before user callbacks run and subscribers can spawn/destroy
   entities safely. Duplicate backend callbacks for the same fixture pair in one step are deduped.
2. **Screen-space helpers live on `Camera2D`** and take the logical viewport size explicitly
   (top-left origin, +Y down), avoiding coupling `Engine.Rendering` to window/platform size. The
   Sandbox composition root supplies `IPlatformWindow.Size` to the application/demo.
3. **Renderer stats are per-frame counters finalized in `Renderer2D.End()`** and exposed as an
   immutable record; zero-sized frames report zero. No API changes to shaders/buffers/textures.
4. **No new projects, packages or reference edges**; public additions are limited to
   `Engine.Physics` (contact record/events) and `Engine.Rendering` (camera helpers/stats record).

## 3. Milestone 9 Waves

| Wave | Work package | Key deliverables | Status |
| --- | --- | --- | --- |
| 1 | Contracts/ADR | Approve ADR-013; define `PhysicsContact`/events, `Camera2D` screen helpers, `Renderer2DStats` | Done |
| 2 | Physics contacts | Queue/dedupe contact begin/end callbacks, dispatch after step, tests | Done |
| 3 | Camera + render stats | `ScreenToWorld`/`WorldToScreen` with validation; `Renderer2DStats` counters/stats; tests | Done |
| 4 | Demo integration | Physics click-spawn + contact-driven audio; stress render-stat logging; viewport provider wiring | Done |
| 5 | QA | Build 0 warnings, full tests, demo smoke runs, visual/log checks, docs update | Done (owner accepted) |

## 4. Verification

Automated (macOS, .NET SDK 10.0.405):

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 197 passed, 0 failed (Core 11, Mathematics 4, Scene 24, Rendering 26, Assets 39,
  Input 12, Animation 33, Physics 28, Audio 20).
- New/updated tests:
  - Camera: 4 new tests (corner/center mapping, camera position/zoom, round-trip inverse, invalid
    viewport/position/orthographic size).
  - Renderer2D: stats for mixed textures, empty frames, zero framebuffer, capacity flush.
  - Physics: contact begin once with entity pair, sensor trigger flag, separation event, handler
    safely destroying an entity during event dispatch.
- Sandbox smoke runs `--exit-after-frames=60` (`showcase`, `physics`, `stress`): all exit 0:
  - `physics`: logs `First physics contact: Floor <-> StackCrate0 (trigger=False)` and ordered
    teardown;
  - `stress`: logs `render: quads=2800, drawCalls=2, largestBatch=2500` with ~8.3 ms avg frame.
- Dependency audit: no new packages/projects/edges; public APIs remain backend-agnostic.

Manual checks pending: audible collision-driven tone and mouse click spawning in the physics demo
(macOS automation permission still blocks synthetic input); Windows/Linux runtime remains unverified.

## 5. Risks and Notes

- **Contact event semantics:** events are per fixture pair per step, ordered by callback occurrence;
  multiple colliders on an entity can emit multiple contacts. Events fire after the solver step;
  handlers must not call `PhysicsSystem.Step` recursively. Destroying entities in handlers is
  supported (tested); physics bodies are cleaned up on the next step.
- **Contact payload:** `PhysicsContact` carries entities and trigger flag only; manifold points/normals
  and impact velocities are future additions.
- **Screen-space mapping:** viewport size must be the logical client area matching `MousePosition`
  (not framebuffer pixels on HiDPI); camera helpers validate inputs and do not cache viewport size.
- **Render stats:** counters cover quads submitted and draw calls/flushes issued; they are not a GPU
  profiler and do not include CPU upload/transform time. Stats are updated at `End()` (previous frame
  during `OnUpdate`).
- **Sandbox input:** click spawning requires the window logical size provider; headless smoke runs do
  not exercise mouse input. Physics contact-driven audio depends on optional audio device.

## 6. Change Control

- `Engine.Rendering` gains `Camera2D` mapping methods and `Renderer2DStats`/`Renderer2D.Stats`;
  `Engine.Physics` gains `PhysicsContact` and contact events. Additive only; existing APIs unchanged.
- No new projects, packages or edges; Phase 8 asset-database/UUID proposal remains deferred until a
  real serializer/editor need arises.
