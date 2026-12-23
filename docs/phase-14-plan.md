# Phase 14 Plan — 2D Rendering Optimization

**Status: In progress** — Steps 1–3 implemented and awaiting owner confirmation; Step 4 pending.
Phase 13 (3D) is paused per owner direction. Owner accepted the listed 2D directions and requested
step-by-step confirmation. Decisions are recorded in
[ADR-019](architecture/decisions/ADR-019-2d-render-optimization.md).

## Steps (each confirmed by owner before starting the next)

| Step | Content | Status |
| --- | --- | --- |
| 1 | Camera visibility bounds + 2D offscreen culling + `CulledQuadCount` stats + tests + stress log | **Implemented** (awaiting overall Phase 14 confirmation) |
| 2 | `SpriteRenderer.SortingOrder` (+ stable order) and `FlipX`/`FlipY` rendering controls + tests | **Implemented** |
| 3 | `SpriteAtlasBuilder`: pack multiple `ImageData`/regions into a generated atlas texture for fewer texture switches + tests | **Implemented — awaiting confirmation** |
| 4 | Extend stats/benchmark (`TextureSwitchCount` etc.), stress/atlas demo comparison, docs and Phase 14 QA | Pending |

### Step 1 delivered

- `Engine.Rendering.WorldBounds2D`: axis-aligned world rectangle (`Min/Max/Size/Contains/Intersects`,
  touching edges count as intersecting).
- `Camera2D.GetVisibleWorldBounds(aspectRatio)`: returns visible world bounds; validates finite
  `OrthographicSize` and aspect ratio.
- `Renderer2D.Begin(Camera2D camera, bool enableCulling)` overload; existing
  `Begin(Camera2D camera)` now enables culling by default. `BeginScreen` never culls.
- `DrawSprite` computes the four transformed corners once, tests their world AABB against visible
  bounds, and skips offscreen quads before flushing/binding/uploading vertices.
- `Renderer2DStats` adds optional `CulledQuadCount` (default 0 so existing 3-arg construction/tests
  remain source-compatible). `QuadCount` counts drawn (non-culled) quads.
- `BatchStressDemo` periodic log includes `culled={...}`.
- Tests: `Camera2DTests.GetVisibleWorldBounds_RespectsPositionAspectAndSize`;
  `Renderer2DTests.Culling_SkipsOffscreenSprites_AndCountsThemInStats`,
  `Culling_AllOffscreen_ProducesNoDrawCallsOrVertexUploads`, `Culling_Disabled_DrawsOffscreenSprites`,
  `Culling_UsesTransformedWorldAabbForRotatedSprites`, `BeginScreen_DoesNotCullInScreenSpace`.

### Step 2 delivered

- `SpriteRenderer.SortingOrder` (int, default 0; lower values draw first; equal order keeps stable
  scene/creation order), `FlipX`/`FlipY` booleans.
- `Renderer2D.DrawSprite(..., TextureRegion? region, bool flipX, bool flipY)` overload; existing
  4/5-parameter overloads delegate with `flipX = flipY = false`. UV swaps happen after region
  mapping, before quad emission; positions/transform/physics state are untouched.
- `Renderer2D.DrawSprites(Scene)` draws all live `SpriteRenderer` entities during the active pass:
  collects entries into a reusable list, stable-sorts by `(SortingOrder, insertion sequence)` via a
  cached comparison (no per-frame LINQ allocation), then forwards through `DrawSprite` so culling and
  texture-batching rules apply unchanged. Direct `DrawSprite` calls keep pure insertion order.
- Sandbox world pass now calls `_renderer.DrawSprites(_demo.Scene)` instead of manually iterating
  entities; default SortingOrder 0 preserves existing demo visuals.
- Tests (5 new): sorting by `SortingOrder` with stable insertion ties (verified via uploaded vertex
  order + stats), `DrawSprites` pass/scene validation, `FlipX`, `FlipY`, and forwarding
  `SpriteRenderer.FlipX/FlipY` through `DrawSprites`.

### Step 2 verification

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 300 passed, 0 failed (Rendering 53; all other suites unchanged).
- All seven demo smoke runs `--exit-after-frames=60` exit 0; no dependency/package changes.

### Step 3 delivered

- `Engine.Assets.SpriteAtlasBuilder`:
  - Constructor: `maxWidth`/`maxHeight` (1–4096, default 2048), `padding` (non-negative, default 1),
    `filter` (default Linear), `wrap` (default ClampToEdge); exposes read-only settings and `Count`.
  - `Add(key, ImageData)` and `Add(key, ImageData, x, y, width, height)`; validates key uniqueness
    (ordinal), null image, region bounds/size; keeps source references until `Build`.
  - `Build(IGraphicsDevice)`: requires initialized device and ≥1 entry; deterministic shelf packing
    within max dimensions, trims final atlas to used outer extents (NPOT allowed on GL 3.3); copies
    pixel regions and extrudes edge pixels into the padding border to avoid linear-filter bleed;
    uploads one texture; throws `InvalidOperationException` on capacity/oversize without creating a
    texture; builder can be built repeatedly (each result owns its own texture).
- `Engine.Assets.SpriteAtlas`: owns the generated `TextureAsset` + read-only named
  `TextureRegion` dictionary; `Width`/`Height`/`Count`/`Regions`, `TextureAsset`, `Texture`,
  `GetRegion`, `TryGetRegion`, idempotent `Dispose` (regions remain queryable; texture getters throw
  `ObjectDisposedException`).
- Sprites using different entries assign the same `atlas.Texture` + per-entry `SourceRegion`, so
  existing `Renderer2D` region batching draws them in one batch (verified by existing same-texture
  region test).
- Tests (6 new in `Tests/Engine.Assets.Tests/SpriteAtlasTests.cs`): constructor/Add validation, Build
  validation/device checks, padding extrusion + region/texture settings, shelf wrapping +
  determinism + disposal, sub-region extraction + source immutability, capacity overflow without
  texture creation.

### Step 3 verification

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 306 passed, 0 failed (Assets 45; all other suites unchanged).
- No project reference or package changes (`Engine.Assets` still references only `Engine.Graphics`;
  no Rendering dependency). All demo smoke runs remain verified after earlier steps; final combined
  Phase 14 smoke/demo check is scheduled for Step 4.

### Step 1 verification (macOS, .NET SDK 10.0.405)

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 295 passed at Step 1 completion (Rendering 48; all other suites unchanged).
- Sandbox stress smoke run `--exit-after-frames=60`: exit 0; periodic log includes culled count.
- No project reference or package changes; `Engine.Rendering` remains backend/asset-free.

## Future 2D Backlog (listed per owner request; not yet scheduled)

- Tilemap system: tile layers, tileset regions, collision layers, chunk/chunk culling.
- UI image and 9-slice widgets (`UIImage`/`NineSlice`) using `TextureAsset`/regions.
- Camera2D feel: smooth follow, world bounds clamping, screen shake, pixel-perfect snapping.
- 2D particle system (CPU simulation; batched through `Renderer2D`).
- 2D post-processing/lighting (requires render-target/FBO abstraction first).
- Animation frame events and physics debug drawing.
- Scene serialization/prefabs (path-based, no UUIDs).

## Known Limitations (Steps 1–3)

- Culling uses conservative world AABB; geometry expanded by custom shaders is not considered.
- Sorting is applied by `DrawSprites`; direct interleaved `DrawSprite` calls remain insertion order
  and are not re-sorted. Sorting happens per frame in the renderer (no cached sorted list).
- Atlas packing has no removal/repack-incremental API (build a new builder); no mipmap generation
  or trimming of fully transparent borders; padding defaults to a 2×padding gap between sprites.
- Screen-space (`BeginScreen`) and UI passes never cull. `FlipX/FlipY` affects rendered UVs only
  (not physics/collision shapes).
