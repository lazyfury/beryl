# 2D Visibility Queries and Gameplay Sensors

`Engine.Rendering` includes a lightweight, CPU-only visibility layer for gameplay triggers (stealth
vision cones, proximity/light triggers and line-of-sight checks). It shares the scene's existing
`BoxOccluder2D` / `PolygonOccluder2D` geometry with the lighting renderer but does **not** depend on
`Lighting2DRenderer`, a GPU context or the render pass.

## Public API

| Type | Purpose |
| --- | --- |
| `Visibility2D` | Static synchronous queries: `TryRaycast(scene, origin, direction, maxDistance, out hit, ignoreEntity?)` and `HasLineOfSight(scene, origin, target, maxDistance, ignoreEntity?)`. |
| `VisibilityQuery` | Reusable occluder snapshot for batched queries: `Rebuild(scene)`, then `TryRaycast(...)`, `HasLineOfSight(...)` and `ComputeVisibilityPolygon(...)` (boundary points ordered around origin for triangle-fan rendering, with occluder shadows; `Visibility2D.ComputeVisibilityPolygon` static wrapper). |
| `VisibilityHit2D` | Raycast result: `Distance`, `Point`, `Occluder` entity. |
| `VisibilityTarget2D` | Component marking a detectable entity; `Shape` (`Circle`/`Box`/`Polygon`), `CircleRadius`, `BoxSize`, `Polygon`, `Enabled`. |
| `VisibilitySensor2D` | Component sensor on an entity: `Radius`, `Direction`, `FieldOfViewDegrees` (360 = full circle), `RequireLineOfSight`, `Enabled`, `VisibleTargets`. |
| `VisibilityDetection` | Current detection result for one target: `Entity`, `Target`, `Distance`, `VisibleFraction`. |
| `VisibilitySensorSystem` | `Step(scene)` scans sensors/targets deterministically, updates `VisibleTargets` and raises `TargetEntered` / `TargetExited` after the scan. |

## Behaviour

- Sensor origin is the owning entity's world transform origin; occluders/targets use `WorldMatrix`
  transforms (rotation/scale supported for boxes and polygons).
- Target sample points: circle = center + 8 ring points (radius in world units); box = center +
  corners + edge midpoints; polygon = transformed vertices + vertex-average centroid. A target is
  detected when at least one sample point passes range, cone and line-of-sight tests;
  `VisibleFraction` is `visibleSamples / totalSamples`.
- Occluders owned by the sensor entity or the target entity are ignored during that pair's visibility
  tests, so an entity can carry both a target and its own occluder without shadowing itself.
- `VisibilitySensorSystem.Step` raises enter/exit only on changes between consecutive steps. Disabled,
  destroyed or removed sensors/targets raise exit events for their previous detections and clear
  `VisibleTargets`. Events are dispatched after state updates, so handlers may modify entities.
- `Visibility2D` and `VisibilitySensorSystem` are pure CPU, single-threaded and usable from
  `OnFixedUpdate` or `OnUpdate` without an initialized graphics device.

## Demo

```bash
dotnet run --project Sandbox/Sandbox.Game -- --demo=sensor
```

Stealth sensor demo: move the ghost with WASD/arrows around walls/crates; avoid a rotating 95° guard
vision cone (6.2u) and a circular 2.8u lamp light trigger. Each sensor also draws a world-space
visibility polygon via `VisibilityQuery.ComputeVisibilityPolygon`: a dark full-range base polygon
plus the bright occluded-visible polygon drawn as triangles with `Renderer2D.DrawTriangle`, and a
crisp outline around the visible boundary. **Bright filled polygon = visible**, **dark wedges inside
the range/cone = blocked by walls/crates (shadows)**, outer cone/ring lines = unoccluded range
boundary. HUD/ghost color/logs report `DETECTED`/`HIDDEN` and sensor enter/exit events.

## Limitations / Future Work

- Detection is sample-based rather than an exact visible-area integral (adequate for triggers and
  stealth cones; `VisibleFraction` is approximate). Visibility polygons use uniform angular sampling
  (≤3.5° steps) plus occluder-vertex rays ±ε, so curved/shadow boundaries are a close polygonal
  approximation rather than analytic curves.
- No collision layers/masks, per-sensor target filters beyond `Enabled`, or multiple targets/sensors
  per entity (first component of each type is used).
- Occluder queries rebuild a flat edge list per `Step`; broadphase acceleration can be added if scenes
  grow large. Line-of-sight is instantaneous (no memory/awareness state).
