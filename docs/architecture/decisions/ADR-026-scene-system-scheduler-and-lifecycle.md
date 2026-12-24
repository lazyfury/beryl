# ADR-026: Scene System Scheduler and Scene Lifecycle Events

- **Status:** Accepted (Phase 17 Step 0, implemented)
- **Date:** 2026-12-24
- **Owner approval:** Approved ("OK，开始") for Phase 17 Step 0 start

## Context

`EngineRuntime` only invokes application hooks (`OnStart`, `OnFixedUpdate`, `OnUpdate`, `OnRender`,
`OnStop`). The runtime deliberately has no `Engine.Scene` reference (ADR-004); the composition root
owns the scene and currently each demo manually orders and advances its systems:

- `ShowcaseDemo` calls `PhysicsSystem.Step` in `OnFixedUpdate` and `SpriteAnimationSystem.Update`
  in `OnUpdate`.
- other demos call their systems in ad-hoc orders; Sky/UI/render systems are invoked from render
  callbacks.

The Godot architecture review identified this as the highest-leverage missing lifecycle concept
(F1 system scheduling/lifecycle propagation, F3 minimal scene state and lifecycle notifications).
As Phase 17 adds particles, tween/timers, tilemaps, serialization and other per-frame systems,
every application re-implementing ordering, pause and mutation rules would drift and become
error-prone.

## Problem

Provide deterministic, ordered per-frame system dispatch and scene lifecycle notifications without:

- making `Engine.Runtime` depend on `Engine.Scene` or own the scene;
- adding a new engine module/project or backend dependency;
- changing existing system APIs or demo behavior;
- using global static state or reflection.

## Considered Alternatives

1. **Move scene ownership and system dispatch into `EngineRuntime`** — rejected for this step:
   breaks `Engine.Runtime`'s abstraction-only dependency boundary and forces every application to
   use one scene model. The composition root can own a scheduler without that coupling.
2. **A new `Engine.Systems`/`Engine.Ecs` project** — rejected: module creation criteria (Phase 17
   §4) require a real reusable/backend boundary; the scheduler and lifecycle events belong with
   scene state and need no project references.
3. **Reflection/attribute-based lifecycle (`OnFixedUpdate`/`OnUpdate` on components)** — rejected:
   conflicts with the passive-component model (ADR-002) and avoids reflection overhead/behavior.
4. **Chosen: `Engine.Scene.SceneSystemScheduler` owned by the composition root/application**, with
   delegate registrations, explicit phase/order/enable/pause flags, plus `Scene` lifecycle events
   and `Scene.IsPaused`.

## Decision

### Scheduler (Engine.Scene, no project references)

- `SceneSystemPhase`: `FixedUpdate`, `VariableUpdate`, `Render`.
- `SceneSystemContext` (`readonly record struct`): `Scene`, `Phase`, `DeltaSeconds`, `TotalSeconds`,
  computed `IsScenePaused`.
- `SceneSystemCallback` delegate: `void (SceneSystemContext context)`.
- `SceneSystemScheduler`:
  - `Add(phase, order, name, callback, enabled = true, runWhenPaused = false)` returns a
    `SceneSystemHandle`; registration order is tracked separately as a deterministic tie-break.
  - `SceneSystemHandle` exposes immutable `Name`/`Phase`, mutable `Order`/`Enabled`/`RunWhenPaused`,
    and `IsRegistered`; no re-adding an existing handle.
  - `Remove(handle)` / `Clear()` invalidate handles; foreign handles are rejected.
  - `Run(scene, phase, deltaSeconds, totalSeconds = 0f)` snapshots matching systems, sorts by
    `(Order, registration sequence)`, and dispatches.
  - Systems added during dispatch run on the next `Run`; systems removed before their turn are
    skipped; order changes during dispatch apply next run.
  - Re-entrant `Run` throws `InvalidOperationException`.
  - Pause semantics: when `scene.IsPaused` is true, fixed/variable systems run only when
    `RunWhenPaused` is true; `Render` phase systems always run so paused UI can be presented.
  - Failure isolation: exceptions are collected, remaining systems still run, then the single
    original exception is rethrown (or an `AggregateException` for multiple failures).
  - Time values must be finite and non-negative; phases/names/callbacks are validated.
- Systems remain plain callbacks that capture their services (`PhysicsSystem`, renderer, input,
  etc.) in the composition root; existing systems keep their current APIs.

### Scene lifecycle (Engine.Scene)

- `Scene.IsPaused` (default false) is the single pause flag consumed by the scheduler.
- `Scene` events:
  - `EntityCreated` — raised after the entity is added to `Scene.Entities`.
  - `EntityDestroyed` — raised after descendants are destroyed, components detached, the entity is
    removed and `IsDestroyed` is true.
  - `ComponentAdded` / `ComponentRemoved` — raised for explicit non-`Transform` components after
    attach/detach; the required `Transform` is implicit and covered by entity events.
- Destroy order remains deterministic: descendants first (bottom-up), explicit components detached
  in reverse attachment order, then the entity is removed and destroyed.
- Event handlers run synchronously in the mutating call; exceptions propagate to the caller (event
  dispatch does not swallow errors). `ComponentRemoved` still fires via `finally` if an `OnDetach`
  hook throws, preserving state/event consistency.

### Migration

- `ShowcaseDemo` is the first migrated demo: `PhysicsSystem.Step` is registered as fixed-update
  order 0 and `SpriteAnimationSystem.Update` as variable-update order 10; behavior and output are
  unchanged. Other demos can migrate incrementally; UI render/input stays composed explicitly
  because it needs renderer/input arguments outside the scheduler context.
- `Engine.Scene` still has no project references; `Engine.Runtime` remains Scene-free; no packages,
  new projects or reference edges are added.

## Consequences

- Plus: deterministic system ordering with stable ties, explicit pause semantics, safe add/remove
  during dispatch, failure isolation, and scene/component lifecycle notifications usable by caches
  and future systems. No runtime/scene coupling; 16 new Scene tests (scheduler ordering/phases,
  context/timing, mutation, pause/opt-in, failure aggregation/rethrow, reentrancy, validation,
  lifecycle events/destroy ordering).
- Minus/limits: delegate registrations do not define a reusable `ISceneSystem` interface yet;
  existing demos still call most systems manually until migrated; `Scene.IsPaused` only affects
  scheduler dispatch (individual systems may ignore it if called directly); entity/component
  enable/visibility flags, groups and type-indexed queries are deferred until justified by profiling
  or editor needs; `Engine.Scene` now exposes events but still has no logger/diagnostics.
- Follow-up: migrate remaining demos incrementally; consider `ISceneSystem` adapter only when
  multiple reusable systems need it; revisit entity active flag with systems that honor it;
  render-phase systems can later share an explicit render context object if needed.
