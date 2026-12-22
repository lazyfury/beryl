# ADR-002: Component-Based Object Model with ECS Migration Path

- **Status:** Accepted
- **Date:** 2026-12-23
- **Owner approval:** Approved (project bootstrap decisions)

## Context

The engine needs a way to represent game objects, their data and behavior. The long-term direction may be data-oriented design, but Milestone 1 and the first scene implementation must stay small, understandable and testable.

## Problem

Should the initial object model be a full archetype ECS, a traditional deep inheritance hierarchy, or a component-based architecture designed to evolve into a data-oriented ECS?

## Considered alternatives

1. **Archetype ECS from day one** — high performance potential, but significant complexity (storage, queries, archetype churn, iteration APIs) before any scene or rendering exists. Distracts from Milestone 1 and risks speculative abstractions.
2. **Classic OOP inheritance hierarchy** (`GameObject` → `Sprite` → `AnimatedSprite`, …) — simple at first, but rigid and hard to evolve toward composition or data-oriented layouts.
3. **Component-based object model, ECS-migration-friendly** — keeps identity, data and logic separated:
   - **Entity**: identity only.
   - **Component**: data/state (e.g., `Transform`).
   - **System**: processing logic, driven by the runtime loop, not by components themselves.
   - **Scene**: ownership and organization of entities/components.
   Storage is simple at first but can later be replaced with data-oriented storage behind stable scene/system APIs.

## Decision

Adopt a **component-based architecture** initially, with a future migration path toward data-oriented ECS:

- Keep Entity, Component, System and Scene distinct.
- Component lifecycle (creation, update, destruction) is centrally coordinated by `Engine.Runtime`; components must not control the global game loop.
- `Transform` uses 3D mathematics from the beginning (`Vector3` position, `Quaternion` rotation, `Vector3` scale), supports parent-child hierarchy, and exposes local and world transformations.
- Start with straightforward component storage; do not build a complicated ECS storage system before the first working scene implementation.
- Preserve interfaces/contracts that allow storage and iteration to become data-oriented later without changing game-facing concepts.

## Consequences

- Faster path to a working first scene and 2D renderer.
- Clear ownership and lifecycle rules for components via the runtime coordinator.
- Future ECS work can change storage/iteration internals behind scene/system APIs.
- Contributors must not introduce ad-hoc component processing inside components (no hidden loops or global singletons).
- `Engine.Scene` is created in Phase 2 and must remain independent of OpenGL and Platform.
