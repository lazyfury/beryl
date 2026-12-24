# ADR-025: Gameplay Visibility Queries and Lightweight Sensors

- **Status:** Accepted (visibility/sensor pass, implemented)
- **Date:** 2026-12-24
- **Owner approval:** Requested by owner ("玩法触发器（潜行视野/光照触发）开始吧")

## Context

The Phase 16 CPU lightmap already casts occlusion rays from point lights against box/polygon
occluders, and the owner asked whether it could be used as a gameplay detector or whether a
lightweight point/radius + geometry-scan trigger should be added for stealth vision / light triggers.

## Problem

Provide deterministic gameplay visibility detection (range, cone, line-of-sight, target shapes,
enter/exit events) that runs in update/fixed-update without a GPU context or lightmap sampling, while
reusing existing scene occluder geometry and keeping rendering independent.

## Considered Alternatives

1. **Sample `Lighting2DRenderer` lightmap** — rejected: render-pass only, low-resolution, mixes
   ambient/color/intensity, not deterministic for fixed-step gameplay and has no target/cone/event
   semantics.
2. **Add sensors to `Engine.Physics`/Aether raycasts** — viable but couples triggers to the physics
   backend and requires colliders for detection targets/occluders; heavier than needed and harder to
   keep Aether types out of gameplay.
3. **Chosen: pure CPU visibility layer in `Engine.Rendering`** — `Visibility2D` raycast/line-of-sight
   queries, `VisibilityTarget2D` shape sampling, `VisibilitySensor2D` component and
   `VisibilitySensorSystem` scan/events over existing `BoxOccluder2D`/`PolygonOccluder2D` components.

## Decision

- Add `Visibility2D.TryRaycast` / `HasLineOfSight` with AABB slab prefilter and segment-edge tests
  shared conceptually with the lighting occluder transforms, plus reusable `VisibilityQuery` snapshot
  (`Rebuild` + queries) and `ComputeVisibilityPolygon` (uniform angular rays + occluder-vertex rays
  ±ε) for visibility polygons; no graphics context needed.
- Add `Renderer2D.DrawTriangle` (solid-color triangle stored as a degenerate-quad slot, sharing
  batching/blend/culling rules) for smooth 2D polygon fills without a new renderer backend.
- Add `VisibilityTarget2D` (`Circle`/`Box`/`Polygon` sample points) and `VisibilitySensor2D`
  (radius, direction, field of view up to 360°, optional line-of-sight, `VisibleTargets`).
- Add `VisibilitySensorSystem.Step(scene)` with deterministic scene-order scanning, sensor/target
  own-occluder ignoring, disabled/destroyed cleanup and queued `TargetEntered`/`TargetExited` events
  dispatched after state updates.
- Add `--demo=sensor` stealth demo (rotating guard cone + circular lamp trigger, occluder walls,
  player ghost, smooth visibility-polygon fill/outline with dark occlusion shadows, HUD/status/logs).
- No new projects, packages or reference edges; no changes to lighting/rendering pipelines.

## Consequences

- Plus: cheap deterministic stealth/light triggers and line-of-sight for gameplay without GPU work;
  shares occluder components with 2D lighting; unit-testable without a window/device; smooth
  visibility polygons for stealth vision; 11 new Rendering tests (10 Visibility2D/VisibilityQuery
  tests covering query geometry, snapshot rebuild, visibility polygon cone/full-circle shadows,
  component validation, cone/range/full-circle sensors, shape sampling/self-ignore, events/cleanup;
  plus 1 Renderer2D.DrawTriangle batching/validation test).
- Limits: target visibility is sample-based (visible fraction approximate); one sensor/target
  component per entity is scanned; no layers/masks, awareness memory or broadphase yet; occluder edge
  list rebuilt each scan step.
- Verification: 377 tests pass (Rendering 77), build 0 warnings, format checks pass, all 12 demo
  smokes exit 0; `--demo=sensor` verified with keyboard movement producing guard detection
  (`Sensor 'Guard' detected 'Ghost' ...`) and loss events plus screenshots.
