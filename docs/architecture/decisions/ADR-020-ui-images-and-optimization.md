# ADR-020: UI Images, 9-Slice and UI System Optimization

- **Status:** Accepted (Phase 15, incremental; Steps 1–4 implemented, owner acceptance pending)
- **Date:** 2026-12-23
- **Owner approval:** Approved (UI direction; step-by-step confirmation expected)

## Context

Phase 10 delivered the retained UI system (`UIElement`/`UIViewport`/`UIPanel`/`UILabel`/`UIButton`,
`UISystem`) with anchored layout, pointer routing, scissor clipping and text rendering. Remaining gaps:

- `UIButton` backgrounds are solid colors only; there is no `UIImage` widget for textured UI or
  image buttons.
- No 9-slice/inset image drawing for scalable panels/buttons from a single sprite.
- `UISystem` resolves layout twice per frame (once in `Update`, again in `Draw`), allocates an
  ordered viewport list with LINQ on every `Update`/`Draw`, enumerates buttons twice via iterator
  methods, and draws each viewport in its own `Renderer2D.BeginScreen`/`End` pass.
- No UI-specific diagnostics (layout resolves, draw passes, quads/culled).

Phase 14 (2D rendering optimization) was accepted; Phase 15 addresses UI capability and UI-system
efficiency incrementally, pausing for owner confirmation between steps.

## Problem

Add textured UI capability and improve UI system efficiency while preserving existing UI APIs,
layout conventions (top-left origin, +Y down logical pixels), input behavior and the no-Scene /
no-backend boundary of `Engine.UI`.

## Considered Alternatives

1. **Separate image/button widgets vs extending existing widgets (chosen Step 1).** Add a dedicated
   `UIImage` element and optional per-state texture/region fields on `UIButton` rather than a new
   image-only button class. Preserves existing `UIButton` events/behavior and solid-color defaults;
   avoids duplicating input logic. Alternative `ImageButton : UIButton` would add inheritance for
   little gain.
2. **9-slice as a separate `UINineSliceImage` vs mode on `UIImage` (Step 2 planned).** Plan to add a
   dedicated widget/handler with border insets (left/top/right/bottom) emitting 9 quads (corners
   fixed, edges/center stretched) reusing the underlying texture/region; avoids complicating simple
   `UIImage` stretch semantics and matches engine's simple element model.
3. **UI performance (Step 3 planned).** Incremental dirty-layout caching (resolve once per
   screen-size/structure/property change) and reusable ordered viewport/button lists (remove
   per-frame LINQ/iterator allocations), plus optional UI diagnostics; alternative merging all
   viewport passes into one screen pass is complicated by scissor clipping/batching boundaries and
   deferred to a later measurement-driven step.
4. **Demo/docs (Step 4 planned).** Update `--demo=ui` to show `UIImage`/textured button/9-slice and
   verify screenshots, stats and smoke runs.

## Decision

Implement Phase 15 in ordered steps with owner confirmation between steps:

1. **Step 1 (implemented):**
   - Add `UIImage : UIElement` with `Texture`, `Region`, `Color`, `FlipX`, `FlipY`; rendered via
     `Renderer2D.DrawSprite` using the existing `DrawQuad` path; inherits `BlocksPointer = true`
     (set false for decorative images).
   - Extend `UIButton` with optional `NormalTexture`/`HoverTexture`/`PressedTexture` and
     `NormalRegion`/`HoverRegion`/`PressedRegion`; existing `NormalColor`/`HoverColor`/`PressedColor`
     tint the selected state texture, or fill solid color when no texture exists.
   - State texture selection: pressed uses pressed texture (falling back hover then normal); hover uses
     hover texture (falling back normal); region falls back along the same chain. Default null
     textures preserve previous solid-color button rendering.
   - `UISystem.DrawElements` handles `UIImage`; `DrawQuad` gains optional flip flags and forwards them
     to `Renderer2D.DrawSprite(..., region, flipX, flipY)`.
2. **Step 2 (implemented):** `UINineSliceImage` with integer border insets (source pixels mapped 1:1 to
   logical UI pixels, destination borders scaled down if the element is smaller than the combined
   borders), optional source `Region`, color tint, up to 9 quads (empty pieces skipped), solid-color
   fallback when `Texture` is null, validation errors for negative/overflowing borders and out-of-bounds
   regions; `UISystem` draw pass now ensures `Renderer2D.End` in a `finally` block on draw errors; UI
   demo shows a generated 9-slice frame.
3. **Step 3 (implemented):** UI system performance: per-viewport dirty-layout caching with parent-chain
   invalidation and single resolve per Update/Draw cycle, reusable stable-ordered viewport list and
   single-pass button collection, indexed/stackalloc draw traversal, internal per-widget text layout
   cache, `UIStats` diagnostics (`UISystem.Stats`), scissor reset only when active; 9 new UI tests.
4. **Step 4 (implemented):** `--demo=ui` expanded with region image, textured button, FlipX image,
   9-slice frame + small scaled-border 9-slice, live `UIStats` readout and periodic UI stats log
   (`layoutResolves=0, textBuilds=0, textHits=16` steady state); all 8 demo smoke runs and macOS visual
   screenshot verified; docs/QA updated.

Future UI backlog: UI layout stacks/grid helpers, keyboard/gamepad focus navigation, scroll views,
tooltips, world-space UI anchors (requires Engine.Scene/UI boundary discussion).

## Consequences

- Plus: UI can display arbitrary textures/regions/sprites with tint/flip; buttons support textured
  normal/hover/pressed states without changing click/input behavior; no new packages/edges.
- Minus/limits: `UIImage` stretches to its rect (no aspect fit modes yet); `UINineSliceImage` stretches
  edges/center (no tiled fill mode), has no flip flags, and borders are source-pixel insets without
  per-element scale multiplier; texture fields are not ownership-managed (caller disposes textures);
  per-state flip flags not exposed on buttons; layout resolution is cached per viewport (invalidation
  walks the element parent chain), text layouts are cached per label/button, and viewport passes remain
  separate screen passes (merging into one pass deferred). UI demo live stats readout intentionally
  omits text build/hit counters to avoid self-invalidating its own text layout cache each frame.
