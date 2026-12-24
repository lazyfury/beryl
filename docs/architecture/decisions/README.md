# Architecture Decision Records (ADRs)

Significant architectural decisions are recorded here. Do not silently reverse a decision — create a new ADR or supersede an existing one, and request owner approval before implementing a breaking change.

## Index

| ADR | Title | Status |
| --- | --- | --- |
| [ADR-001](ADR-001-graphics-api.md) | Graphics API and bindings: OpenGL 3.3 Core Profile via Silk.NET | Accepted |
| [ADR-002](ADR-002-component-architecture.md) | Component-based object model with ECS migration path | Accepted |
| [ADR-003](ADR-003-resource-ownership.md) | Single-thread context ownership and deterministic GPU disposal | Accepted |
| [ADR-004](ADR-004-runtime-composition-and-loop.md) | Runtime composition, explicit loop, and presentation ownership | Accepted (Phase 1 baseline) |
| [ADR-005](ADR-005-scene-object-model.md) | Scene object model and Transform hierarchy | Accepted (Phase 2A, implemented) |
| [ADR-006](ADR-006-rendering-2d-pipeline.md) | 2D rendering pipeline and graphics resource contracts | Accepted (Phase 2B, implemented) |
| [ADR-007](ADR-007-input-abstraction.md) | Input abstraction and frame-phase integration | Accepted (Phase 3, implemented) |
| [ADR-008](ADR-008-asset-system.md) | Asset paths, reference-counted cache, and texture assets | Accepted (Phase 4, implemented) |
| [ADR-009](ADR-009-sprite-animation.md) | Sprite animation, texture regions, and animation system placement | Accepted (Phase 5, implemented) |
| [ADR-010](ADR-010-physics-foundations.md) | 2D physics via wrapped Aether.Physics2D backend | Accepted (Phase 6, implemented) |
| [ADR-011](ADR-011-audio-foundations.md) | Audio foundation via wrapped Silk.NET.OpenAL backend | Accepted (Phase 7, implemented) |
| [ADR-012](ADR-012-asset-database.md) | Asset database and stable asset UUID `.meta` sidecars | Deferred (proposed; Phase 8 paused for demo/capability evaluation) |
| [ADR-013](ADR-013-demo-feedback-iteration.md) | Demo feedback: physics contact events, camera screen-space helpers, renderer stats | Accepted (Phase 9, implemented) |
| [ADR-014](ADR-014-text-rendering.md) | Text rendering pipeline and world-space labels | Accepted (Phase 10, implemented) |
| [ADR-015](ADR-015-ui-system.md) | UI system: retained tree, screen-relative viewports, input and clipping | Accepted (Phase 10, implemented) |
| [ADR-016](ADR-016-3d-rendering-foundation.md) | 3D rendering foundation: camera, meshes, depth buffer, lit material | Accepted (Phase 11, implemented) |
| [ADR-017](ADR-017-procedural-assets.md) | Procedural prototype and graybox asset library | Accepted (Phase 12, implemented) |
| [ADR-018](ADR-018-3d-polish-and-model-import.md) | 3D rendering polish (MSAA/culling/alpha cutoff/tiling) and OBJ model import | Accepted (Phase 13, implemented) |
| [ADR-019](ADR-019-2d-render-optimization.md) | 2D rendering optimization: culling, sorting/flip, texture atlas, stats | Accepted (Phase 14, implemented and owner-accepted) |
| [ADR-020](ADR-020-ui-images-and-optimization.md) | UI images, textured button states, 9-slice and UI system optimization | Accepted (Phase 15, Steps 1–4 implemented) |
| [ADR-021](ADR-021-hardening-limits-and-state.md) | Asset resource limits, path containment and rendering exception safety | Accepted (hardening pass, implemented) |
| [ADR-022](ADR-022-performance-caches-and-dependency-ci.md) | Physics/text caching, read-only views and dependency CI | Accepted (P1 follow-up pass, implemented) |
| [ADR-023](ADR-023-additive-blend-and-lighting-demo.md) | Additive blend mode and 2D lighting prototype demo | Implemented (preview/prototype) |
| [ADR-024](ADR-024-2d-lighting-lightmap-shadows-culling.md) | 2D lighting via CPU lightmap, hard shadow occlusion and culling | Accepted (Phase 16, implemented) |
| [ADR-025](ADR-025-2d-visibility-and-gameplay-sensors.md) | 2D gameplay visibility queries and lightweight stealth/light sensors | Accepted (visibility/sensor pass, implemented) |
| [ADR-026](ADR-026-scene-system-scheduler-and-lifecycle.md) | Scene system scheduler and scene lifecycle events | Accepted (Phase 17 Step 0, implemented) |

> **Status note:** "Accepted" in this index refers to the architectural decision record. Feature-level
> owner acceptance is tracked in [`README.md`](../../../README.md) / phase plans; Phases 12, 13, 15 and 16
> are currently implemented and awaiting feature acceptance.

## Template

```markdown
# ADR-NNN: Title

- **Status:** Proposed | Accepted | Superseded by ADR-NNN | Deprecated
- **Date:** YYYY-MM-DD
- **Owner approval:** Pending | Approved

## Context
What situation and constraints make this decision necessary?

## Problem
What specific question must be answered?

## Considered alternatives
Option A — pros/cons.
Option B — pros/cons.
Option C — pros/cons.

## Decision
The chosen option and the scope of the decision.

## Consequences
Positive, negative and follow-up implications. What becomes easier or harder?
What must future contributors know?
```
