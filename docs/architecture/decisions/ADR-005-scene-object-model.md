# ADR-005: Scene Object Model and Transform Hierarchy

- **Status:** Accepted (implemented in Phase 2A)
- **Date:** 2026-12-23

## Context

ADR-002 chose a component-based object model with a future data-oriented ECS migration path, while
keeping the concepts Entity, Component, System and Scene distinct. Milestone 2A creates the
`Engine.Scene` module that will host gameplay objects and feed render data in Milestone 2B.

The engine already fixed its math conventions: right-handed coordinate system, +Y up, -Z forward,
`System.Numerics` row-vector `Matrix4x4`, `Vector3` position/scale, `Quaternion` rotation.

## Problem

How should entities, components, scenes and transforms be represented so that:
- the API stays small and ergonomic for the first 2D renderer,
- component lifecycle is centrally coordinated rather than self-driven,
- transform hierarchy is correct, safe and ready for 3D later,
- progression toward data-oriented ECS storage remains possible without changing game-facing concepts.

## Considered alternatives

1. **Pure identity handles + scene-owned component storage (ECS-shaped from day one)** — best for later
   data-oriented iteration, but introduces storage/query machinery before any renderer exists and
   moves component access away from ergonomic entity APIs.
2. **Entity objects with a required Transform and an ordered component list (chosen)** — simple,
   explicit identity and ownership, direct component APIs, close to the initial component-based goal;
   storage can later be replaced behind scene/system APIs without changing concepts.
3. **Transform-only scene graph nodes carrying all data** — conflates identity, hierarchy and data;
   makes future ECS migration and non-transform components awkward.

## Decision

1. **Entity** is a sealed class owned by exactly one `Scene`:
   - stable scene-local `int Id` (1-based, monotonically increasing, never reused within a scene, even
     after `Clear()`);
   - `Name`, owning `Scene`, required `Transform`, ordered component list, `IsDestroyed` flag;
   - `AddComponent<T>()` / `AddComponent<T>(T)` / `GetComponent<T>()` / `TryGetComponent<T>` /
     `HasComponent<T>()` / `RemoveComponent(Component)` / `RemoveComponent<T>()`;
   - multiple components of the same type are allowed; `GetComponent<T>()` returns the first attached match.
2. **Component** is an abstract class holding data/state and a back-reference to its `Entity`:
   - lifecycle hooks `OnAttach()` / `OnDetach()` are `protected internal virtual` and are invoked
     centrally by `Entity`/`Scene`; components never drive the global loop;
   - adding an already-attached component or adding a `Transform` is rejected;
   - `Transform` is created by the entity and cannot be added/removed as a component.
3. **Transform : Component** uses 3D mathematics from the start:
   - `LocalPosition` (`Vector3`), `LocalRotation` (`Quaternion`), `LocalScale` (`Vector3`);
   - `LocalMatrix = CreateScale * CreateFromQuaternion * CreateTranslation` (row-vector convention);
   - `WorldMatrix = LocalMatrix * Parent.WorldMatrix` for row vectors; root world matrix = local matrix;
   - single-parent hierarchy with `Parent`, `Children`, `IsRoot`, `ChildCount`, `SetParent(Transform?)`;
   - `SetParent` preserves local values (no world-position-stays), rejects self-parenting, cycles,
     destroyed entities, and transforms belonging to different scenes (`InvalidOperationException`).
4. **Scene** is a plain container (`Name`, `Entities`, `EntityCount`, `CreateEntity`, `DestroyEntity`,
   `Clear`), with no update logic. System processing is coordinated by `Engine.Runtime` (Phase 2B).
   - `DestroyEntity` validates ownership, destroys descendants recursively (bottom-up), detaches
     components in reverse attachment order, detaches the root transform, removes the entity, marks it
     destroyed, and is idempotent for an already destroyed entity.
   - Destroyed entities reject component mutations with `InvalidOperationException`.
5. **Dependencies:** `Engine.Scene` currently has no project references; it uses `System.Numerics`
   directly. `Engine.Core`/`Engine.Mathematics` references are added only when actually needed.

## Consequences

- Game-facing API stays small and easy to test (24 unit tests in `Tests/Engine.Scene.Tests`).
- Rules that must be preserved: recursive destroy, destroyed-entity guards, reverse detach order,
  cycle/cross-scene rejection, required Transform, monotonic non-reused ids.
- No component execution hooks yet: processing belongs to systems coordinated by `Engine.Runtime`
  (not to components), so an ECS-style system layer can be added in Phase 2B/3.
- `SetParent` does not preserve world position; if needed later it must be a separate explicit API
  (e.g. `SetParent(parent, worldPositionStays: true)`) documented in an ADR revision.
- `Engine.Rendering` may reference `Engine.Scene` in Phase 2B to read transform/component data for
  rendering; `Engine.Scene` never references Rendering, Graphics or backends.
