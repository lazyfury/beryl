# Phase 6 Plan — 2D Physics via Aether.Physics2D (Wrapped)

**Status: Implemented** — automated checks, smoke run and visual physics verified; owner acceptance
pending.

Phase 6 follows Phase 5 (texture regions + sprite animation; accepted). Instead of implementing a
physics solver from scratch, Phase 6 wraps a mature, pure-C# 2D physics engine
([`Aether.Physics2D`](https://www.nuget.org/packages/Aether.Physics2D) 2.2.0, MS-PL, no native
dependencies) behind engine-owned components and a `PhysicsSystem`.

Rules from [`AGENTS.md`](../AGENTS.md) and ADRs 001–009 apply unchanged. The physics decisions are
recorded in [ADR-010](architecture/decisions/ADR-010-physics-foundations.md) (Accepted — owner approved,
implemented).

## 1. Scope

In scope:

- Add pinned package **`Aether.Physics2D 2.2.0`** to `Directory.Packages.props`; reference it only from
  the new `Engine.Physics` project (public API exposes only engine/System.Numerics types, never
  `nkast.Aether.*` types).
- New `Engine.Physics` project (references `Engine.Scene`; package `Aether.Physics2D`).
- Engine-facing components (passive data):
  - `BodyType`: `Static`, `Dynamic`, `Kinematic`.
  - `Rigidbody2D : Component`: `Type` (default `Dynamic`), `LinearVelocity` (`Vector2`, default zero),
    `AngularVelocity` (radians/second, default 0), `LinearDamping` (`>= 0`, default 0),
    `AngularDamping` (`>= 0`, default 0), `GravityScale` (finite, default 1), `FixedRotation`
    (default false), `IsBullet` (default false). Setters validate and throw
    `ArgumentOutOfRangeException` on invalid values.
  - `BoxCollider2D : Component`: `Size` (`> 0` per axis, default 1×1), `Offset` (default zero),
    `Density` (`>= 0`, default 1), `Friction` (`>= 0`, default 0.5), `Restitution` (`[0, 1]`,
    default 0), `IsSensor` (default false).
  - `CircleCollider2D : Component`: `Radius` (`> 0`, default 0.5), `Offset`, `Density`, `Friction`,
    `Restitution`, `IsSensor` (same defaults/validation as box).
  - Multiple collider components per entity are supported (one fixture each); colliders require a
    `Rigidbody2D` on the same entity to participate.
- `PhysicsSystem` (processing; owns per-scene physics worlds):
  - `Gravity` (`Vector2`, default `(0, -9.81)`, finite validation).
  - `Step(Scene scene, float fixedDeltaSeconds)`: validates scene/delta; lazily creates a physics world
    and rigidbodies for live scene entities; removes bodies for destroyed/removed entities; synchronizes
    component/Transform state into the world; steps the solver; writes body position (XY, preserving
    Transform Z), Z-rotation, and linear/angular velocity back to `Transform`/`Rigidbody2D`.
  - `Dispose()` clears all owned worlds; `Clear(Scene scene)` optional to drop a scene's tracked bodies.
  - Bodies/fixtures are created on first encounter; collider shape/property changes after creation are
    not rebuilt in Phase 6 (documented; recreate entity or clear the scene's physics state).
- Sandbox demo: static floor and dynamic body (e.g., crate with visible rotation) rendered with
  existing `SpriteRenderer`s; `PhysicsSystem.Step(scene, fixedDelta)` called from `OnFixedUpdate`; keep
  all existing scene content, input, animation, asset loading, smoke mode and teardown order.
- Tests: new `Tests/Engine.Physics.Tests` using the real Aether backend (deterministic CPU stepping, no
  window/GPU) covering component validation, gravity/velocity integration, static/kinematic rules,
  floor collision/resting, restitution bounce, circle/circle and box/circle collisions, rotation
  synchronization, destroyed entity cleanup, Transform teleport sync, determinism, invalid arguments,
  and entities without a rigidbody/collider being ignored.
- Documentation: ADR-010 (package, license, wrapper boundary, scope), module dependencies, lifecycle
  fixed-update note, overview/README/AGENTS.

Out of scope (unchanged from roadmap):

- Writing our own solver, collision detection, or broadphase code.
- Third-party types leaking into public APIs; runtime `Physics →` edge; editor gizmos/control panels.
- Joints, raycasts, collision callbacks/triggers/events, character controllers, 3D physics, audio.
- Continuous collision edge cases beyond the library's `IsBullet` toggle; transform hierarchy parent/
  scale support (physics operates on root entity `LocalPosition` XY and Z-rotation; scale ignored).

## 2. Architecture (owner approved)

See [ADR-010](architecture/decisions/ADR-010-physics-foundations.md). Summary of the decisions:

1. **Introduce `Aether.Physics2D 2.2.0`** (NuGet, MS-PL, pure C# net8.0 assembly compatible with
   .NET 10, no dependencies, no native libraries) as the physics backend. Package pinned centrally and
   referenced only by `Engine.Physics`.
2. **Why Aether over alternatives:** mature Farseer-lineage engine with stable API, docs/samples,
   CCD, joints, sleeping, friction/restitution, polygons/circles, active 2025 release, and pure managed
   deployment. `Box2D.NET 3.1.654` (Box2D v3 C# port, net10 target, MIT) is a viable alternative but has
   a lower-level lowercase API and less C# documentation; `HughPH.Box2D` is rejected for requiring
   native libraries and an extra `JetBrains.Annotations` dependency; `Box2D.NetStandard` is alpha-only;
   `Box2DSharp` is old.
3. **Backend isolation:** `Engine.Physics` owns the adapter layer. Public components/system use
   `System.Numerics.Vector2` and engine types only; `nkast.Aether.*` types are internal implementation
   details, so the backend could be swapped later without changing game code.
4. **Module edges:** `Engine.Physics → Engine.Scene` only (plus package ref). No `Engine.Core`,
   `Engine.Rendering`, `Engine.Graphics`, `Engine.Platform` or `Engine.Runtime` dependency; add
   `Sandbox.Game → Engine.Physics` and `Tests/Engine.Physics.Tests → Engine.Physics, Engine.Scene`.
5. **Scheduling:** application calls `PhysicsSystem.Step(scene, fixedDelta)` in `OnFixedUpdate` with the
   fixed timestep; runtime does not own/schedule physics in Phase 6.
6. **Rotation support:** Aether solves full 2D rigid-body rotation; `Transform` Z-rotation maps to body
   angle (radians) and back. Physics assumes root transforms (no parent) and uses world-space collider
   sizes/offsets; scale/parent hierarchy are not propagated in Phase 6.
7. **Events/triggers deferred:** contact callbacks, sensors events, collision filtering, joints and
   queries are exposed by Aether but not wrapped yet; Phase 6 focuses on rigid-body simulation.

## 3. Milestone 6 Waves

| Wave | Work package | Key deliverables | Status |
| --- | --- | --- | --- |
| 1 | Architecture/contracts | Finalize/approve ADR-010; pin `Aether.Physics2D 2.2.0`; create `Engine.Physics` with `BodyType`, `Rigidbody2D`, `BoxCollider2D`, `CircleCollider2D`, `PhysicsSystem` contracts; update docs | Done |
| 2 | Wrapper + sync | Implement adapter around Aether (World per scene, body/fixture creation, component↔body sync, transform Z-rotation mapping, cleanup of removed entities, deterministic ordering) | Done |
| 3 | Tests | Add `Tests/Engine.Physics.Tests` using real Aether backend with tolerances; cover integration, collisions/bounce, rotation, kinematic/static, cleanup, teleport sync, determinism, invalid args | Done |
| 4 | Sandbox demo | Add static floor + dynamic crate/ball driven from `OnFixedUpdate`; keep existing content/input/animation/assets/smoke mode/teardown order | Done |
| 5 | QA | Build 0 warnings, full test run, dependency audit (Aether only in `Engine.Physics`; no third-party types in public API), smoke run, visual check, docs status update | Done |

## 4. Acceptance Criteria

Automated:

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: existing 143 tests plus new `Engine.Physics.Tests` covering at least:
  - component defaults and validation for `Rigidbody2D`, `BoxCollider2D`, `CircleCollider2D`;
  - dynamic body falls under gravity and advances with velocity; `GravityScale = 0` removes gravity;
    static body does not move; kinematic body moves by velocity and ignores gravity;
  - dynamic box comes to rest on a static floor without falling through after repeated fixed steps;
  - restitution produces a bounce off a static floor (upward velocity after impact);
  - circle-circle and box-circle collisions separate/resolve; multiple colliders on one entity;
  - `Transform.LocalPosition` XY and Z-rotation stay in sync with the body; setting Transform teleports
    the body at the next step; Z coordinate is preserved; component velocity reflects solver response;
  - destroyed/removed entities have bodies cleaned up and no longer influence remaining bodies;
  - entities with colliders but no `Rigidbody2D` are ignored; entities with no colliders do not collide;
  - deterministic stepping: two identical scenes stepped identically produce matching positions/velocities;
  - invalid scene/delta/gravity arguments throw clear exceptions; `Dispose` idempotent; stepping after
    dispose throws.
- Dependency audit: `Aether.Physics2D` referenced only by `Engine.Physics`; no `nkast.Aether` types in
  any public engine API; `Engine.Physics` references only `Engine.Scene`; graph acyclic.
- Sandbox smoke run exits with code 0 and ordered teardown logs.

Manual (macOS first, Windows/Linux when available):

- Static floor and falling/bouncing dynamic body visibly behave plausibly (falls, rests/bounces, crate
  rotates when landing off-center) alongside the existing animated sprite, textured sprite, orbiting
  quad and colored quads; input pan/zoom/Escape and resize still work.
- No physics NaNs/instability in normal runs; package license (MS-PL) note acknowledged.

## 5. Planned Module Edges and Packages

| Edge / package | Reason | Status |
| --- | --- | --- |
| `Aether.Physics2D 2.2.0` package in `Engine.Physics` | Mature pure-C# 2D physics backend (no native deps) | Added (Phase 6) |
| `Engine.Physics` as separate project | Engine-facing physics components/system + backend wrapper | Added (Phase 6) |
| `Engine.Physics → Engine.Scene` | Components derive from `Component`; system reads/writes `Transform` | Added (Phase 6) |
| `Sandbox.Game → Engine.Physics` | Demo creates bodies/colliders and steps physics | Added (Phase 6) |
| `Tests/Engine.Physics.Tests → Engine.Physics, Engine.Scene` | Unit tests with real Aether backend | Added (Phase 6) |

`Engine.Rendering`, `Engine.Animation`, `Engine.Assets`, `Engine.Input`, `Engine.Graphics`, `Engine.Core`
and `Engine.Runtime` stay physics-free. No other new packages.

## 6. Delivered (Phase 6)

- Package pinned: `Aether.Physics2D 2.2.0` in `Directory.Packages.props` (pure managed, MS-PL, no
  native assets); referenced only by `Engine.Physics`.
- `Engine.Physics` (refs `Engine.Scene`): `BodyType`, `Rigidbody2D`, `BoxCollider2D`,
  `CircleCollider2D` (validated setters), and `PhysicsSystem` wrapping Aether worlds per scene
  (lazy body/fixture creation, multi-collider support, Transform XY + Z-rotation sync, component
  velocity/damping/type sync, per-body gravity force honoring `GravityScale`, stale body cleanup,
  `Clear(Scene)`, deterministic stepping, idempotent `Dispose`).
- `Sandbox.Game`: static physics floor + dynamic crate (rotation/tumble) and bouncing ball rendered via
  `SpriteRenderer`, stepped from `OnFixedUpdate`; existing animated sprite, textured sprite, orbiting
  quad, colored quads, input and smoke mode preserved.
- `Tests/Engine.Physics.Tests` (24 tests): component defaults/validation, argument/disposal validation,
  free fall + Z preservation, `GravityScale = 0`, static/kinematic rules, box resting on floor,
  restitution bounce, circle/circle and multi-collider contacts, sensor passthrough, rotation sync and
  fixed rotation, bidirectional Transform/velocity sync, destroyed floor removal, collider-only and
  rigidbody-only edge cases, `Clear` resync, deterministic identical-scene stepping.

## 7. Verification

Automated (macOS, .NET SDK 10.0.405):

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 167 passed, 0 failed (Core 11, Mathematics 4, Scene 24, Rendering 20, Assets 39,
  Input 12, Animation 33, Physics 24).
- Sandbox smoke run `--exit-after-frames=60`: exit code 0; 11 entities (including physics floor/crate/
  ball), textures/spritesheet loaded, ordered teardown, no physics errors.
- Visual check (macOS window screenshots): title `MyGameEngine Sandbox — 2D Renderer + Input + Assets +
  Animation + Physics`; floor bar, falling/resting crate and bouncing cyan ball visible alongside the
  existing animated sprite, textured sprite, orbiting quad and colored quads; crate rotation shown
  while tumbling.
- Dependency audit: `Aether.Physics2D` referenced only by `Engine.Physics`; public APIs contain no
  `nkast.Aether.*` types (all internal conversion); `Engine.Physics` references only `Engine.Scene`;
  rendering/animation/assets/input/core/runtime stay physics-free; graph acyclic.

Manual / platform checks:

- Input controls remain accepted from Phase 3; Windows/Linux runtime remains unverified.
- Owner acceptance of Phase 6 is pending.

## 8. Risks and Notes

- **Third-party license:** `Aether.Physics2D` is MS-PL; package metadata is preserved via NuGet and
  the dependency is documented in ADR-010. Version is pinned centrally; upgrading requires build/test
  on all platforms and wrapper compatibility checks.
- **Backend isolation:** all `nkast.Aether.*` types stay `internal`/local to `Engine.Physics`; public
  APIs use `System.Numerics.Vector2` and engine types. Conversions at the adapter boundary are explicit.
- **Component/body sync semantics:** before each step Transform position/rotation and component
  velocities/properties are pushed into the body; after the step body state is written back. Collider
  shape/property changes after body creation are not applied in Phase 6.
- **Fixed-step behavior:** callers must step in `OnFixedUpdate` with the fixed delta; tests call `Step`
  directly. Accumulator catch-up advances physics multiple times per rendered frame.
- **Transform assumptions:** entities must be scene roots; rotation is Z-only (quaternion mapped to/from
  radians); scale is ignored for colliders; parent hierarchy is not composed into physics positions.
- **Solver tolerance/determinism:** iterative solvers produce approximate results; tests use tolerances
  and loose bounds. Same-machine repeated runs with identical inputs are deterministic; cross-platform
  bit-exactness is not guaranteed.
- **Audio deferred:** still requires a new native audio backend/package and platform device
  verification; will be planned separately.
- **NuGet availability:** `Aether.Physics2D 2.2.0` was verified fetchable from NuGet and loadable on
  .NET 10 via a temporary reflection project; the package must be restored normally in CI/dev machines.

## 9. Change Control

- Introducing `Aether.Physics2D 2.2.0` and the `Engine.Physics` project/edges requires owner approval of
  ADR-010 before implementation.
- Existing module public APIs stay unchanged; `Engine.Scene` remains backend-neutral and gets no
  physics-specific members.
- If the owner prefers `Box2D.NET 3.1.654` (Box2D v3 port, net10 target) over Aether, the same facade
  design applies with only the `Engine.Physics` adapter internals changing.
