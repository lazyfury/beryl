# ADR-024: 2D Lighting via CPU Lightmap, Hard Shadow Occlusion and Culling

- **Status:** Accepted (Phase 16, implemented)
- **Date:** 2026-12-23
- **Owner approval:** Requested by owner ("detailed plan first, add shadow occlusion and culling")

## Context

ADR-023 delivered an additive-overlay 2D lighting preview without occlusion or culling. The owner
requested a detailed plan and implementation that adds real shadow occlusion and light/occluder
culling while staying within the current architecture (no new packages, backend details isolated).

## Problem

Provide reusable 2D lighting components/rendering with hard shadows and bounded CPU/GPU cost,
testable without a GPU context, and a clear upgrade path to a future FBO/shader lighting pipeline.

## Considered Alternatives

1. **FBO + stencil shadow volumes / shader lightmap** (best GPU scalability/quality) — requires new
   render-target/stencil contracts, window stencil buffers and custom shader passes; larger scope and
   hardware-dependent tests. Deferred.
2. **Keep additive overlay only** — cannot subtract light in shadow, no occlusion.
3. **Chosen: CPU-baked low-res lightmap + Multiply composite** — deterministic, testable, supports
   colored point lights and hard shadows from box and polygon occluders, camera/light-AABB culling
   and per-light pixel bounds; reuses existing texture upload and `Renderer2D` batching with one new
   blend mode.

## Decision

- Add `BlendMode.Multiply` (`DstColor, Zero`) to graphics/OpenGL; `Renderer2D.SetBlendMode` already
  flushes/resets batches (ADR-023).
- Add `Engine.Mathematics.Polygon2D` (immutable validated polygon shape/edges), plus `PointLight2D`,
  `BoxOccluder2D`, editable `PolygonOccluder2D` scene components and
  `Lighting2DRenderer`/`Lighting2DStats` in `Engine.Rendering` (no new project references/packages).
- `Lighting2DRenderer.Render` bakes an aspect-preserving lightmap (max dimension configurable, default
  256, cap 1024) for camera visible bounds: ambient fill, camera-bounds light culling, occluder
  relevance (camera bounds or a visible shadow-casting light's AABB), per-light AABB occluder
  candidate culling, per-light pixel bounds, smooth radial falloff, ray/AABB slab prefilter then hard
  segment shadow tests against box/polygon edges; uploads texture and draws a world quad with
  Multiply, restoring Alpha.
- Upgrade `--demo=lighting`: orbiting/cursor `PointLight2D` entities, crate `BoxOccluder2D`s, HUD and
  periodic stats log (light/occluder counts, culled counts, shadow ray tests, lightmap size).
- Tests cover culling counts, shadow occlusion on/off, radius/ambient behavior, validation/resize and
  blend transition.

## Consequences

- Plus: genuine hard shadows/occlusion and explicit culling with deterministic unit tests; colored
  ambient/lights composite correctly via multiply; component/demo API stays stable if an FBO/shader
  backend replaces CPU baking later; no new packages/edges.
- Limits: CPU bake at low resolution (bilinear upscaled), hard shadows only, no normal maps/specular/
  soft shadows; polygon occluders assume simple polygons (self-intersection not validated); lightmap
  pixel cost scales with visible light screen area.
- Verification: 366 tests pass (Mathematics 7 incl. 3 `Polygon2D` tests; Rendering 66 incl. 9 lighting
  tests), build 0 warnings, format checks pass, all 9 demo smokes exit 0; `--demo=lighting` logs
  `lights=4, occluders=13 (11 box + 2 rotating polygon), lightmap=256x154, shadowRayTests≈60k–125k,
  avgFrame≈12–20 ms`; macOS screenshot confirms moving colored light pools, box/polygon hard shadow
  wedges, ambient darkness and HUD; mouse verification confirms cursor light, wheel zoom, clean
  window-button exit, UI button clicks and physics click-spawn.
- Review hardening: offscreen-light/offscreen-occluder shadow culling, overexposure byte clamping,
  lightmap texture reallocation exception safety, try/finally blend restore, finite polygon area
  validation and polygon-aware stats/renderer docs (3 new Rendering tests).
