# ADR-010: 2D Physics Foundations — Components, System Placement, and Solver Scope

- **Status:** Proposed
- **Date:** 2026-12-23
- **Owner approval:** Pending

## Context

The engine has scene/component/transform infrastructure, a 2D renderer, input, assets and a
deterministic sprite animation system. The next planned domain system is 2D physics. AGENTS.md requires
component-based architecture (components hold data; systems own processing), fixed-timestep simulation
independent of rendering FPS, deterministic and testable logic, explicit module boundaries and acyclic
project references. Adding a third-party physics library or an audio backend would introduce new native
dependencies; no new packages are needed for a pure C# 2D physics foundation.

## Problem

Where should physics components and processing live, how should physics be scheduled relative to the
game loop, and what solver scope is appropriate for the first iteration without overengineering?

## Considered alternatives

**A. Integrate a third-party 2D physics engine (Box2D/Farseer).** Robust full-featured solver, but hides
the internals the project aims to learn, adds dependencies and 1D/2D-specific APIs, and complicates
deterministic scene integration. Rejected for Phase 6.

**B. Put physics components/system in `Engine.Scene` or `Engine.Rendering`.** Fewer projects, but mixes
domain systems into the scene container/rendering and breaks the layering/roadmap (`Engine.Physics`
planned as a separate module). Rejected.

**C. New `Engine.Physics` module with data-only components and an application-stepped `PhysicsSystem`
(chosen).** Mirrors `Engine.Animation`: components (`Rigidbody2D`, `BoxCollider2D`, `CircleCollider2D`)
derive from `Component` (edge `Physics → Scene`), and `PhysicsSystem.Step(scene, fixedDelta)` integrates
and resolves collisions deterministically. No rendering/core/backend dependencies; fully unit-testable.

**D. Stateless utility functions operating on arrays (no components).** Fast/data-oriented but
inconsistent with the current component-based scene UX and requires boilerplate at call sites. Rejected.

## Decision

1. **Module placement.** Create `Engine.Physics` referencing only `Engine.Scene` (uses
   `System.Numerics.Vector2`/`Vector3` directly). No `Engine.Core`, `Engine.Rendering`,
   `Engine.Graphics`, `Engine.Platform` or OpenGL/Silk dependencies; no new packages. Add
   `Sandbox.Game → Engine.Physics` for the demo and `Tests/Engine.Physics.Tests → Engine.Physics,
   Engine.Scene`.
2. **Components (passive data).**
   - `BodyType { Static, Dynamic, Kinematic }`.
   - `Rigidbody2D : Component` — `Type` (default `Dynamic`), `Mass` (`> 0`, default 1), `Velocity`
     (`Vector2`, default zero), `GravityScale` (finite float, default 1), `Restitution` (`[0, 1]`,
     default 0); mutating setters validate and throw `ArgumentOutOfRangeException` on invalid values.
   - `BoxCollider2D : Component` — `Size` (each component `> 0`, default `(1, 1)`), `Offset` (default
     zero).
   - `CircleCollider2D : Component` — `Radius` (`> 0`, default 0.5), `Offset` (default zero).
   - Components never drive the loop; they hold configuration/state only.
3. **`PhysicsSystem`.** Holds `Gravity` (`Vector2`, default `(0, -9.81)`); `Step(Scene scene,
   float fixedDeltaSeconds)` validates arguments (null scene → `ArgumentNullException`; delta must be
   finite and `> 0` → `ArgumentOutOfRangeException`), clears the previous step's contacts, then:
   1. integrates dynamic velocities (`Velocity += Gravity * GravityScale * dt`) and positions
      (`Transform.LocalPosition.xy += Velocity * dt`, preserving Z) for dynamic bodies; kinematic
      bodies move by velocity only; static bodies do not move;
   2. detects overlapping collider pairs in deterministic order (`Scene.Entities` insertion order,
      pairs `i < j`; first `BoxCollider2D` else first `CircleCollider2D` per entity) using AABB
      box-box, circle-circle, and box-circle tests;
   3. appends a `Contact(Entity A, Entity B, Vector2 Normal, float Penetration)` for every overlap,
      with `Normal` pointing from A toward B and `Penetration > 0`;
   4. resolves contacts where at least one body is dynamic: impulse `j = -(1 + e) * v_n /
      (invMassA + invMassB)` only when `v_n < 0` (approaching), with `e = max(restitutionA,
      restitutionB)`; then positional correction splitting penetration by inverse mass (static and
      kinematic bodies have inverse mass 0; no correction when both are non-dynamic).
   Exposes `IReadOnlyList<Contact> Contacts` for the most recent step.
4. **Transform assumptions.** Physics operates on `Transform.LocalPosition` XY and treats collider
   sizes/radii/offsets as world-space geometry; entities are expected at scene root with identity
   rotation/scale in Phase 6. No parent/rotation/scale transform handling; no validation error is
   required yet (documented limitation).
5. **Scheduling.** Applications call `PhysicsSystem.Step(scene, fixedDelta)` in `OnFixedUpdate` using
   the loop's fixed delta; the runtime does not reference `Engine.Physics` in Phase 6. This preserves
   fixed-timestep determinism and the application-driven system model used by animation.
6. **Solver scope.** Linear motion only: gravity, velocity integration, impulse response with
   restitution, positional correction. Explicitly out of scope: angular motion, friction, joints,
   continuous collision detection, sleeping/islands, broadphase acceleration, triggers/events,
   raycasting, 3D physics, editor gizmos. Contacts are exposed for diagnostics/tests rather than an
   event system.
7. **Sandbox demo.** Add a static floor collider (with colored sprite) and one dynamic collider entity
   (with colored sprite) stepped from `OnFixedUpdate`; keep all Phase 2–5 scene content, input,
   animation, asset loading, smoke mode and teardown order intact.

## Consequences

- Physics is deterministic, dependency-free, fast to build/test, and easy to reason about; components
  integrate with the existing scene/transform model and sprites.
- `Engine.Physics → Engine.Scene` keeps physics below rendering/animation and above scene; graph stays
  acyclic and no GL/Silk types leak.
- The naive O(n²) broadphase and single-pass sequential impulse solver are sufficient for small demos
  but not for large stacks/high speeds; tunneling/jitter are documented limitations to address in a
  later physics iteration (broadphase, iterations, friction, rotation).
- Runtime remains free of a physics dependency; a future scene system scheduler can own stepping
  without changing the public components/system, but Phase 6 applications invoke `Step` themselves.
- Audio remains a separate future phase because it requires a new native backend package and platform
  device verification, which is outside this approval.
