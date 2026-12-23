# ADR-019: 2D Rendering Optimization

- **Status:** Accepted (Phase 14, implemented; all 4 steps done, owner acceptance pending)
- **Date:** 2026-12-23
- **Owner approval:** Approved (all listed directions accepted; step-by-step confirmation requested)

## Context

`Renderer2D` batches quads into a shared 4096-quad dynamic vertex buffer and flushes on texture
changes/capacity/End. However:

- Every `SpriteRenderer` submitted to the world pass is processed even when completely offscreen.
- `SpriteRenderer` has no explicit sorting order or UV flip controls; layering depends on entity
  creation order.
- Multiple distinct textures cause one flush (draw call) per texture switch; there is no texture
  atlas packing helper.
- `Renderer2DStats` reports quads/draw calls/largest batch but not culling or texture-switch behavior.

Phase 13 (3D) is intentionally paused by the owner; Phase 14 focuses on 2D rendering optimization in
small, owner-confirmed steps.

## Problem

Improve 2D rendering throughput and control without breaking existing `Renderer2D` behavior, while
making each optimization independently verifiable and easy to accept.

## Considered Alternatives

1. **Camera culling + stats first (chosen Step 1).** Low risk, measurable, additive API; reuses each
   quad's transformed world AABB against `Camera2D` visible bounds. Alternative full-screen GPU
   feedback/scissor tricks are unnecessary for CPU-side batching.
2. **Sorting/flip controls (Step 2 planned).** Add explicit `SortingOrder` + `FlipX`/`FlipY` on
   `SpriteRenderer`, preserving stable insertion order within equal order. Alternative relying on
   scene insertion order/negative Transform scale is error-prone and interacts badly with physics.
3. **Texture atlas packing (Step 3 planned).** Add `SpriteAtlasBuilder` to pack multiple
   `ImageData`/regions into one generated atlas texture (padding, deterministic packing), so sprites
   referencing the atlas share one batch. Alternative multi-texture sampler arrays require GL
   constraints/texture-array conversion and complicate public contracts; atlas is simpler and useful
   for content workflows too.
4. **Stats/benchmark/demo finalization (Step 4 planned).** Extend stats (e.g. texture switch count)
   and benchmark/demo coverage. Alternative micro-optimizing vertex layout/dynamic buffer orphaning
   has bounded gain while batch fragmentation remains.

## Decision

Implement Phase 14 in ordered steps, pausing for owner confirmation after each step:

1. **Step 1 (implemented):** add `WorldBounds2D`; add `Camera2D.GetVisibleWorldBounds(aspectRatio)`;
   add `Renderer2D.Begin(Camera2D, bool enableCulling)` (existing `Begin(camera)` defaults to culling
   enabled); compute transformed quad AABB in `DrawSprite` and skip offscreen quads before touching
   batch/texture state; add `Renderer2DStats.CulledQuadCount` (default 0 for source compatibility);
   `BeginScreen` never culls; update stress demo log; tests.
2. **Step 2 (implemented):** `SpriteRenderer.SortingOrder` (lower draws first, stable scene order for
   ties), `FlipX`/`FlipY`, `Renderer2D.DrawSprite` flip overload, and
   `Renderer2D.DrawSprites(Scene)` (collect + stable sort + draw, respecting culling/batching);
   Sandbox world pass now uses `DrawSprites`; tests/demo verification.
3. **Step 3 (implemented):** `SpriteAtlasBuilder` + `SpriteAtlas` in `Engine.Assets` (no new project
   edges): deterministic shelf packing of `ImageData`/sub-regions, edge-extrusion padding, trimmed
   NPOT atlas texture, single `TextureAsset` + read-only named `TextureRegion` map; tests cover packing,
   extraction, extrusion, validation, capacity failure and deterministic disposal.
4. **Step 4 (implemented):** `Renderer2DStats.TextureSwitchCount` (optional last param default 0; counts
   non-empty texture-change flushes); `--demo=atlas` packed 4 procedural images via `SpriteAtlasBuilder`
   and compares 4 separate textures vs 1 atlas texture side by side plus offscreen sprites; stress/atlas
   logs include texture switches and culled counts; `SandboxApplication` forwards world-pass stats
   (captured after world `End`, before UI pass) to `IDemo.OnRenderComplete`; docs/QA completed.

Future 2D backlog (approved to record, not part of Phase 14): Tilemap, UI image/9-slice widgets,
Camera2D smoothing/bounds/shake/pixel-perfect, 2D particle system, 2D post-processing/lighting
(render-target prerequisite), animation events/physics debug drawing, scene serialization/prefabs.

## Consequences

- Plus: offscreen 2D sprites cost only a transformed AABB test; large worlds/camera pans reduce vertex
  uploads and batch pressure; culling is opt-out and visible in stats.
- Minus: AABB test adds a few transforms per submitted sprite (already needed for vertices); quads
  touching the view edge are conservatively kept; culling does not account for a future custom shader
  that expands geometry outside the AABB.
- Compatibility: additive APIs and optional record parameter keep existing callers/tests compiling;
  culling defaults to enabled for `Begin(camera)` while `BeginScreen`/UI pass remains uncullable.
- Step 2 keeps direct `DrawSprite` insertion order unchanged; only `DrawSprites(scene)` applies
  `SortingOrder` (stable within equal order, default 0 preserves prior scene order). `FlipX/FlipY`
  mirror UVs for the selected region/full texture without touching Transform/physics state.
- Step 4 `Renderer2DStats.TextureSwitchCount` counts only texture-change flushes while a batch is
  non-empty (capacity flushes are already reflected in `DrawCallCount`). `OnRenderComplete` now reliably
  reports world-pass stats even when a demo draws a UI screen pass afterwards.
- Step 3 atlas lives in `Engine.Assets` (`SpriteAtlasBuilder`, `SpriteAtlas`) so it stays free of
  Rendering dependencies; sprites in different atlas entries share one `Texture` and existing
  `TextureRegion` batching handles them. Packing uses a 2×padding gap between actual sprite pixels
  (padding around every entry) and trimmed NPOT dimensions; atlas entries cannot be removed after Add
  (build a new builder to repack).
