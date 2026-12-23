# Phase 14 Plan — 2D Rendering Optimization

**Status: In progress** — Step 1 implemented and awaiting owner confirmation; Steps 2–4 pending.
Phase 13 (3D) is paused per owner direction. Owner accepted the listed 2D directions and requested
step-by-step confirmation. Decisions are recorded in
[ADR-019](architecture/decisions/ADR-019-2d-render-optimization.md).

## Steps (each confirmed by owner before starting the next)

| Step | Content | Status |
| --- | --- | --- |
| 1 | Camera visibility bounds + 2D offscreen culling + `CulledQuadCount` stats + tests + stress log | **Implemented — awaiting confirmation** |
| 2 | `SpriteRenderer.SortingOrder` (+ stable order) and `FlipX`/`FlipY` rendering controls + tests | Pending |
| 3 | `SpriteAtlasBuilder`: pack multiple `ImageData`/regions into a generated atlas texture for fewer texture switches + tests | Pending |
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

### Step 1 verification (macOS, .NET SDK 10.0.405)

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 295 passed, 0 failed (Rendering 48; all other suites unchanged).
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

## Known Limitations (Step 1)

- Culling uses conservative world AABB; geometry expanded by custom shaders is not considered.
- No sorted rendering/atlas yet; texture switches still flush the batch until Step 3.
- Screen-space (`BeginScreen`) and UI passes never cull.
