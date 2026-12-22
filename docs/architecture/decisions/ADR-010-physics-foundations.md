# ADR-010: 2D Physics Foundations Using a Wrapped Third-Party Backend (Aether.Physics2D)

- **Status:** Accepted (implemented in Phase 6)
- **Date:** 2026-12-23
- **Owner approval:** Approved

## Context

The engine has scene/component/transform infrastructure, a 2D renderer, input, assets and deterministic
sprite animation. 2D physics is the next domain system. The project rules require component-based
architecture (components data; systems processing), fixed-timestep simulation independent of rendering
FPS, deterministic/testable logic, explicit module boundaries and acyclic references, and avoiding
unnecessary third-party packages. The owner has directed that physics should reuse a recommended
third-party library rather than implementing a solver from scratch.

NuGet candidates were evaluated (checked against NuGet metadata and loadable on .NET 10):

- **Aether.Physics2D 2.2.0** — pure C#, no native dependencies, `net8.0` library compatible with
  `net10.0`, MS-PL, no package dependencies, 160k+ downloads; Farseer-lineage engine with CCD,
  friction/restitution, circles/polygons/chains, joints, sleeping, AABB/ray queries, callbacks.
  Simple `World`/`Body`/`Fixture` API. Chosen.
- **Box2D.NET 3.1.654** — pure C# port of Box2D v3, targets `net10.0`, MIT/Box2D lineage, actively
  maintained; lower-level lowercase API (`B2World`, `B2BodyDef`, `B2ShapeDef`, handlers) and less C#
  documentation. Viable alternative; same facade design would apply.
- **HughPH.Box2D** — C# bindings to native Box2D 3.2; brings native `runtimes/` libraries and an extra
  `JetBrains.Annotations` dependency. Rejected for added native deployment complexity.
- **Box2D.NetStandard** — alpha versions only. Rejected.
- **Box2DSharp** — old 0.6.0 release, low activity. Rejected.

## Problem

How should a third-party 2D physics engine be integrated without leaking its types into engine/game
APIs, while preserving the component/system model, fixed-step scheduling and deterministic tests? And
what features should the first physics milestone expose?

## Considered alternatives

**A. Hand-written 2D physics in `Engine.Physics`.** Educational, no dependencies, but the owner
explicitly prefers a proven library; full feature parity (CCD, stable stacking, joints, rotation)
would take significant effort. Rejected.

**B. Expose Aether.Physics2D types directly to game code.** No wrapper effort, but leaks third-party
types into engine/game API, couples scene/components and tests to Aether, and makes a future backend
swap breaking. Rejected.

**C. Wrap Aether.Physics2D behind engine-owned components and `PhysicsSystem` (chosen).** Game code
uses `Rigidbody2D`/`BoxCollider2D`/`CircleCollider2D` and `PhysicsSystem.Step(scene, dt)`; all Aether
types/conversions stay internal to `Engine.Physics`. Provides full solver quality with a small,
stable, backend-agnostic API and deterministic CPU-only tests.

**D. Put physics in `Engine.Scene`/`Engine.Rendering`.** Violates layering/roadmap. Rejected.

## Decision

1. **Package.** Add pinned `Aether.Physics2D` `2.2.0` to `Directory.Packages.props`; reference it only
   from `Engine.Physics`. License MS-PL is recorded here; upgrading requires cross-platform build/test
   and adapter review. No other new packages.
2. **Module placement.** New `Engine.Physics` references only `Engine.Scene` (plus the Aether package);
   add `Sandbox.Game → Engine.Physics` and `Tests/Engine.Physics.Tests → Engine.Physics, Engine.Scene`.
   `Engine.Rendering`, `Engine.Animation`, `Engine.Assets`, `Engine.Input`, `Engine.Graphics`,
   `Engine.Core` and `Engine.Runtime` remain physics-free. Public APIs expose only
   `System.Numerics`/engine types, never `nkast.Aether.*` types.
3. **Components (passive data).**
   - `BodyType { Static, Dynamic, Kinematic }`.
   - `Rigidbody2D : Component` — `Type` (default `Dynamic`), `LinearVelocity` (`Vector2`, default
     zero), `AngularVelocity` (radians/s, default 0), `LinearDamping` (`>= 0`, default 0),
     `AngularDamping` (`>= 0`, default 0), `GravityScale` (finite, default 1), `FixedRotation`
     (default false), `IsBullet` (default false); setters validate and throw
     `ArgumentOutOfRangeException` for invalid values.
   - `BoxCollider2D : Component` — `Size` (both `> 0`, default `(1, 1)`), `Offset` (default zero),
     `Density` (`>= 0`, default 1), `Friction` (`>= 0`, default 0.5), `Restitution` (`[0, 1]`,
     default 0), `IsSensor` (default false).
   - `CircleCollider2D : Component` — `Radius` (`> 0`, default 0.5), `Offset`, `Density`, `Friction`,
     `Restitution`, `IsSensor` (same defaults/validation).
   - Multiple collider components on one entity are supported (one fixture per collider); a
     `Rigidbody2D` is required for an entity to participate physically.
4. **`PhysicsSystem`.** Owns per-scene Aether worlds/bodies; `Gravity` (`Vector2`, default
   `(0, -9.81)`); `Step(Scene scene, float fixedDeltaSeconds)` validates arguments (null scene →
   `ArgumentNullException`; delta must be finite and `> 0` → `ArgumentOutOfRangeException`), then:
   - lazily creates a world/body for live entities with `Rigidbody2D`, creating one fixture per
     collider component (`CreateRectangle(width, height, density, offset)` or
     `CreateCircle(radius, density, offset)`, applying friction/restitution/isSensor);
   - removes bodies for entities that were destroyed or removed from the scene;
   - synchronizes component/Transform state into bodies (`Transform.LocalPosition` XY, Z-rotation via
     `Quaternion` ↔ radians, type, velocities, damping, gravity scale, fixed-rotation, bullet);
   - steps the world with `fixedDeltaSeconds`;
   - writes body position (XYZ with Transform Z preserved), Z-rotation, linear/angular velocity back
     to `Transform`/`Rigidbody2D` for dynamic/kinematic bodies.
   `Dispose()` clears all tracked worlds idempotently; stepping after disposal throws
   `ObjectDisposedException`. Optionally `Clear(Scene)` removes a scene's tracked state (wave 1
   finalizes naming).
5. **Scheduling.** Applications call `PhysicsSystem.Step(scene, fixedDelta)` in `OnFixedUpdate` using
   the fixed timestep. The runtime does not reference `Engine.Physics` in Phase 6.
6. **Transform/sync assumptions.** Physics uses root `Transform.LocalPosition` XY and Z-axis rotation;
   Z position is preserved and scale/parent hierarchy are not propagated to physics (documented
   limitation). Collider geometry is in world units.
7. **Scope of wrapper.** Rigid-body dynamics, collision response, damping, gravity scale, sensors flag
   and CCD bullet flag are exposed. Aether contact callbacks/events, collision filtering, joints,
   raycasts, character controllers, editor gizmos and 3D physics are not wrapped in Phase 6; they can
   be added behind the facade later without breaking game-facing APIs.
8. **Lifecycle/creation semantics.** Bodies/fixtures are created on first `Step` where the entity is
   seen; changing collider shape/creation properties after that is not rebuilt in Phase 6 (documented;
   recreate entity or `Clear(scene)`). Component velocity/type transforms are synchronized each step.
9. **Sandbox demo.** Add a static floor body and a dynamic crate body rendered with existing
   `SpriteRenderer`s, stepped from `OnFixedUpdate`; keep existing content, input, animation, assets,
   smoke mode and teardown order intact.
10. **Audio deferred.** Audio still requires a new native backend/package and device verification; it
    will be planned separately.

## Consequences

- Game code gets a compact, engine-native 2D physics API with full library solver quality (rotation,
  stacked stability, friction/restitution, CCD toggle) without writing or maintaining a solver.
- Third-party dependency footprint is confined to `Engine.Physics`; public contracts stay
  backend-agnostic, and a future switch (e.g., to `Box2D.NET`) only touches the adapter internals.
- Tests run on CPU without a window/GPU; iterative solver results require tolerances, and cross-platform
  bit-exactness is not guaranteed.
- Packaging/licensing: `Aether.Physics2D` 2.2.0 is pure managed (no native runtimes), MS-PL; the
  version is pinned centrally. NuGet restore must fetch it on each machine/CI.
- Transform hierarchy/scale, physics contact events, joints/queries and late collider edits remain
  limitations/next steps; documented so callers are not surprised.
