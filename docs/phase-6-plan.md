# Phase 6 Plan — 2D Physics Foundations

Phase 6 follows Phase 5 (texture regions + sprite animation; accepted). It adds a dependency-free,
deterministic 2D physics module (rigidbodies, colliders, collision detection, simple impulse resolution)
that runs on the fixed timestep and drives entity transforms.

Rules from [`AGENTS.md`](../AGENTS.md) and ADRs 001–009 apply unchanged. The physics decisions are
recorded in [ADR-010](architecture/decisions/ADR-010-physics-foundations.md) (Proposed — owner approval
required before implementation).

## 1. Scope

In scope:

- New `Engine.Physics` project (references `Engine.Scene` only; uses `System.Numerics.Vector2`/`Vector3`
  directly, no new packages).
- Components (passive data):
  - `BodyType`: `Static`, `Dynamic`, `Kinematic`.
  - `Rigidbody2D : Component`: `Type` (default `Dynamic`), `Mass` (`> 0`, default 1), `Velocity`
    (`Vector2`), `GravityScale` (finite float, default 1), `Restitution` (`[0, 1]`, default 0).
  - `BoxCollider2D : Component`: `Size` (`Vector2`, both components `> 0`, default 1×1), `Offset`
    (`Vector2`, default zero).
  - `CircleCollider2D : Component`: `Radius` (`> 0`, default 0.5), `Offset` (default zero).
- `PhysicsSystem` (processing):
  - Configurable `Gravity` (`Vector2`, default `(0, -9.81)`).
  - `Step(Scene scene, float fixedDeltaSeconds)`: validates scene/delta; clears contacts; integrates
    dynamic velocities/positions (gravity + velocity) and kinematic positions (velocity only); static
    bodies do not move; detects overlapping collider pairs in deterministic scene order; resolves
    dynamic contacts with restitution impulses and positional correction; exposes the step's `Contacts`.
  - Shape combinations: box-box (AABB), circle-circle, and box-circle; each entity contributes at most
    one collider (first `BoxCollider2D`, otherwise first `CircleCollider2D`).
  - `Contact(Entity A, Entity B, Vector2 Normal, float Penetration)` where `Normal` points from A
    toward B and `Penetration > 0`; contacts are recorded for all overlapping pairs (even when no body is
    dynamic), but responses apply only when at least one body is dynamic.
  - Kinematic bodies have infinite mass (not affected by gravity/impulses/positional correction) but
    move by their `Velocity`; static bodies have infinite mass and zero velocity.
  - Resolution: restitution combined as `max(RestitutionA, RestitutionB)`; impulse only when bodies are
    approaching along the contact normal; positional correction splits penetration by inverse mass
    (zero correction when both bodies are non-dynamic).
- Sandbox demo: add a static floor box colllider and a dynamic box/circle collider entity rendered with
  existing `SpriteRenderer`s; call `PhysicsSystem.Step(scene, fixedDelta)` from `OnFixedUpdate`; keep
  all existing demo content, input controls, animation and smoke mode.
- Tests: new `Tests/Engine.Physics.Tests` covering component defaults/validation, shape overlap and
  contact normals/penetration (all shape pairs), gravity/velocity integration, static/kinematic rules,
  impulse bounces, restitution mixing, positional correction, contacts cleared each step, determinism,
  scene iteration/destroyed entities, invalid arguments, and entities without colliders being ignored.
- Documentation: ADR-010, module dependencies, lifecycle note (fixed update), overview/README/AGENTS.

Out of scope (unchanged from roadmap):

- Rotational dynamics/torque, non-axis-aligned/rotated colliders, polygon/compound shapes, friction,
  joints/springs, continuous collision detection, sleeping/islands, broadphase spatial structures,
  character controllers, raycasting, 3D physics, editor gizmos, audio.
- Transforms with parents/rotation/scale are not supported for physics-driven entities in Phase 6:
  physics operates on `Transform.LocalPosition` XY and collider sizes are world-space; entities are
  expected at scene root with identity rotation/scale (documented; validation deferred).

## 2. Proposed Architecture (owner approval)

See [ADR-010](architecture/decisions/ADR-010-physics-foundations.md). Summary of owner decisions needed:

1. **New `Engine.Physics` module** with `Engine.Physics → Engine.Scene` (components derive from
   `Component`; the system reads/writes `Transform.LocalPosition`). No `Engine.Graphics`,
   `Engine.Rendering` or `Engine.Core` reference; no backend types or new packages.
2. **Pure C# implementation** (no Box2D/third-party physics): educational value, deterministic,
   dependency-free and unit-testable; scoped to 2D AABB/circle detection and simple impulse response.
3. **Component + system model**: components hold only data; `PhysicsSystem.Step(scene, dt)` is invoked
   explicitly by the application in `OnFixedUpdate` using `GameTime.FixedDeltaTime`-sized steps. The
   runtime does not schedule physics in Phase 6 (no `Runtime → Physics` edge).
4. **Fixed-step determinism:** physics advances only when `Step` is called; iteration order follows
   `Scene.Entities` and entity pair order (`i < j`). Contacts are exposed read-only for diagnostics/tests.
5. **Solver scope (owned):** gravity + linear velocity integration; impulse response using inverse mass
   and restitution; positional correction; no friction/rotation/joints/CCD/sleeping. One collider per
   entity; collider geometry in world units, ignoring transform rotation/scale.
6. **Audio deferred:** an audio system needs a new native backend package (for example `Silk.NET.OpenAL`)
   and platform device verification; it will be planned separately after physics.

## 3. Milestone 6 Waves

| Wave | Work package | Key deliverables | Status |
| --- | --- | --- | --- |
| 1 | Architecture contracts | Finalize/approve ADR-010; define `BodyType`, `Rigidbody2D`, `BoxCollider2D`, `CircleCollider2D`, `Contact`, `PhysicsSystem` contracts; update docs | Proposed |
| 2 | Components + geometry | Create `Engine.Physics` (`Engine.Scene` ref); implement validated components and shape overlap/contact generation for box-box, circle-circle, box-circle | Proposed |
| 3 | Simulation + solver | Implement `PhysicsSystem.Step`: validation, contacts reset, integration, pair detection, impulse resolution, positional correction; deterministic ordering | Proposed |
| 4 | Tests | Add `Tests/Engine.Physics.Tests` covering components, geometry/contacts, integration rules, impulse/correction, determinism, invalid args and scene behavior | Proposed |
| 5 | Sandbox + QA | Add floor + dynamic physics entity demo in `Sandbox.Game` using `OnFixedUpdate`; keep existing content/input/animation/smoke mode; build 0 warnings, full tests, dependency audit, smoke run, visual check, docs update | Proposed |

## 4. Acceptance Criteria

Automated:

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: existing 143 tests plus new `Engine.Physics.Tests` covering at least:
  - defaults and validation for `Rigidbody2D` (mass, restitution, gravity scale, finite checks),
    box collider (positive size), circle collider (positive radius);
  - box-box overlap/touch/separated contacts with expected normal/penetration; circle-circle; box-circle
    (both ordering variants);
  - dynamic body integrates gravity and velocity; static body stays fixed; kinematic body moves by
    velocity without gravity/impulse; dynamic with `GravityScale = 0` moves only by velocity;
  - dynamic-vs-static bounce reflects normal velocity by restitution (`max` mixing); dynamic-vs-dynamic
    impulse conserves approximate momentum split by inverse mass; positional correction separates
    overlapping bodies proportionally; approaching-only impulse (separating bodies untouched);
  - contacts cleared/rebuilt each `Step`, deterministic pair order, destroyed entities skipped, entities
    without colliders/rb ignored, invalid `fixedDeltaSeconds` (<= 0, NaN, Infinity) and null scene throw;
  - `Engine.Physics` references only `Engine.Scene`; no OpenGL/Silk/Platform/Rendering/Core references;
    graph acyclic; no new packages.
- Sandbox smoke run exits with code 0 and ordered teardown logs.

Manual (macOS first, Windows/Linux when available):

- Static floor and dynamic body visibly behave as expected (falls under gravity, rests/bounces on floor)
  without tunneling at normal frame rates; existing animated sprite, textured sprite, orbiting quad,
  colored quads, pan/zoom/Escape and resize work unchanged.
- No physics-induced jitter/NaN logs in smoke or normal runs.

## 5. Planned Module Edges

| Edge | Reason | Status |
| --- | --- | --- |
| `Engine.Physics` as separate project | Backend-agnostic 2D physics components/system (ADR-010) | Proposed (Phase 6) |
| `Engine.Physics → Engine.Scene` | Components derive from `Component`; system reads/writes `Transform` | Proposed (Phase 6) |
| `Sandbox.Game → Engine.Physics` | Demo application creates bodies/colliders and steps physics | Proposed (Phase 6) |
| `Tests/Engine.Physics.Tests → Engine.Physics, Engine.Scene` | Unit tests for components/geometry/system | Proposed (Phase 6) |

`Engine.Rendering`, `Engine.Animation`, `Engine.Assets`, `Engine.Input`, `Engine.Graphics`, `Engine.Core`
and `Engine.Runtime` stay physics-free. No new third-party packages.

## 6. Risks and Notes

- **Fixed-step behavior:** physics must run in `OnFixedUpdate` with the fixed delta to keep simulation
  independent of render FPS; tests call `Step` directly. Catch-up steps advance physics multiple times
  per rendered frame (expected).
- **Tunneling/penetration:** without CCD and with full positional correction, fast bodies can tunnel at
  large timesteps or jitter in multi-contact stacks; Phase 6 targets simple 2D demos and documents this
  limitation. Sandbox uses moderate velocities/gravity.
- **Shape/transform assumptions:** no rotation, scale or parent transforms for physics entities; box
  collider is axis-aligned in local/world space. Documented; future phases may add rotation support.
- **One collider per entity:** if an entity has multiple collider components the system deterministically
  uses the first box or circle; tests cover this choice. Trigger-only colliders/events are out of scope.
- **Determinism:** float math with fixed iteration order is deterministic on a machine; cross-platform
  bit-exactness is not guaranteed (documented). No random numbers or traversal-order-dependent containers.
- **No runtime integration:** applications must call `PhysicsSystem.Step`; future scene scheduler may
  own systems, but Phase 6 keeps the application-driven model consistent with animation/input.
- **Audio note:** deferred due to new native backend/package and platform verification; not part of
  Phase 6.

## 7. Change Control

- New public `Engine.Physics` module and `Sandbox.Game → Engine.Physics` edge require owner approval of
  ADR-010 before implementation.
- Existing module public APIs stay unchanged; `Engine.Scene` remains backend-neutral and gets no
  physics-specific members (the system lives in `Engine.Physics` and uses existing `Transform`).
