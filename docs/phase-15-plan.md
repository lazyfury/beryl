# Phase 15 Plan — UI Images, 9-Slice and UI System Optimization

**Status: Implemented** — Steps 1–4 implemented; automated checks, all eight demo smoke runs and
visual UI screenshot verified; owner acceptance pending.
Phase 14 (2D rendering optimization) was accepted by the owner. Decisions are recorded in
[ADR-020](architecture/decisions/ADR-020-ui-images-and-optimization.md).

## Steps (each confirmed by owner before starting the next)

| Step | Content | Status |
| --- | --- | --- |
| 1 | `UIImage` widget + textured `UIButton` state textures/regions (normal/hover/pressed) + tests | **Implemented** |
| 2 | 9-slice image widget (border insets, 9-quad rendering, validation, tests) | **Implemented — awaiting confirmation** |
| 3 | UI system performance: layout dirty caching/single resolve, allocation-free ordered traversal, UI stats + tests | **Implemented — awaiting confirmation** |
| 4 | Update `--demo=ui` for 9-slice/UI performance, final visual screenshot/smoke runs, Phase 15 docs/QA | **Implemented — awaiting confirmation** |

### Step 1 delivered

- `Engine.UI.UIImage : UIElement`: `Texture`, `Region`, `Color`, `FlipX`, `FlipY`; fills its resolved
  rect through `Renderer2D.DrawSprite` with region/flip support. `BlocksPointer` defaults to true
  (inherited); decorative images set it false.
- `Engine.UI.UIButton`: optional `NormalTexture`/`HoverTexture`/`PressedTexture` and
  `NormalRegion`/`HoverRegion`/`PressedRegion`. Existing state colors tint the selected state image;
  null textures keep the solid-color behavior. Fallback: pressed → hover → normal; hover → normal;
  region follows selected texture source. Input/hover/press/click behavior unchanged.
- `UISystem`: draws `UIImage`; button background resolution selects state texture/region/color;
  `DrawQuad` forwards optional `flipX`/`flipY` to `Renderer2D.DrawSprite`.
- Demo updated: `--demo=ui` now has a bottom-left "UIImage + textured button" viewport showing
  `UIImage` with a spritesheet region, a `FlipX` image, and a textured `UIButton` using normal /
  hover / pressed spritesheet frames (click increments the existing counter).
- Tests (3 new in `Tests/Engine.UI.Tests/UIRenderingTests.cs`, UI 21):
  - `Draw_UIImage_UsesRectRegionTintAndFlipFlags` (screen-space rect, UV flip, region, tint).
  - `Draw_UIButton_UsesTexturedStateRegionsAndTints` (normal/hover/pressed via input update; UVs/tints).
  - `Draw_UIButton_StateTextureNullFallsBackToNormalTextureAndRegion`.

### Step 2 delivered

- `Engine.UI.UINineSliceImage : UIElement`:
  - `Texture`, `Region`, `Color`, `BorderLeft/BorderTop/BorderRight/BorderBottom` (int >= 0, default 0).
  - Maps border insets 1:1 from source pixels to logical UI pixels; corners keep border size while
    edges/center stretch. When the destination rect is smaller than combined borders, destination
    border sizes shrink proportionally so pieces never overlap (empty pieces skipped).
  - Up to 9 quads drawn through the existing `DrawQuad` path; solid-color single quad fallback when
    `Texture` is null; children/labels still draw over the image via normal UI recursion.
  - Validation: negative border setters throw `ArgumentOutOfRangeException`; horizontal/vertical
    borders exceeding the source region throw `InvalidOperationException`; source region outside the
    texture throws `ArgumentException`.
- `UISystem` wraps viewport `DrawElements` in `try/finally` so `Renderer2D.End()` always runs even if
  element drawing throws (renderer isn't left inside an active pass).
- `--demo=ui` bottom-left panel expanded with a generated 32×32 framed 9-slice texture (8px borders,
  gold/dark inner border + fill), displayed as a 148×38 `UINineSliceImage` with a centered
  `UILabel` child reading "UINineSliceImage".
- Tests (3 new in `Tests/Engine.UI.Tests/UIRenderingTests.cs`, UI 24):
  - `Draw_UINineSliceImage_DrawsNineQuadsWithExpectedRegionsAndRects` (9 quads, dest rects/source
    regions, tint).
  - `Draw_UINineSliceImage_SmallerThanBorders_ScalesDestinationBordersWithoutOverlap`.
  - `Draw_UINineSliceImage_ValidatesBordersAndRegion_AndKeepsRendererUsable` (negative props,
    horizontal/vertical overflow, bad region, renderer usable after throw, null-texture solid fallback).

### Step 2 review fixes

- `UIElement.AddChild` now rejects ancestor cycles (walking the parent chain), in addition to
  self-parenting and already-parented children.
- Root element ownership is tracked: `UIViewport.Add` rejects elements already attached to a viewport
  (or with a parent), `AddChild` rejects viewport-attached roots, and `UIViewport.Remove` detaches
  ownership so elements can be reattached. Prevents duplicate layout/draw/hit-test of the same root.
- `DrawNineSlice` horizontal/vertical border checks use `long` arithmetic so `int.MaxValue` border
  insets cannot overflow and bypass validation.
- 2 new layout tests (UI 26): `Element_AddChild_RejectsAncestorCycles`,
  `Viewport_Add_RejectsDuplicateAndAlreadyOwnedElements_AndAllowsReattachAfterRemove`; the existing
  9-slice validation test now also covers horizontal/vertical `int.MaxValue` border overflow.
- `dotnet build`: 0 warnings, 0 errors; `dotnet test`: 315 passed, 0 failed (UI 26);
  `--demo=ui --exit-after-frames=60`: exit 0.

### Step 3 plan (implemented)

Scope: UI system performance in `Engine.UI` only; no public breaking changes, no new packages/project
references, existing UI behavior/layout/input semantics unchanged.

#### 3.1 Layout dirty caching and single resolve

- Add per-`UIViewport` cache state: last resolved logical screen size + `_layoutDirty` flag.
  `ResolveLayout(screenLogicalSize)` skips the full-tree resolve when clean and the screen size is
  unchanged; otherwise resolves viewport + all elements and clears dirty.
- Add internal `ResolveLayoutIfNeeded(screenLogicalSize) : bool` (returns whether a full resolve ran);
  public `ResolveLayout` keeps its signature/behavior and delegates to it. `UISystem` uses it to count
  resolves for stats.
- Invalidation triggers (all walk up the parent chain to the root and mark its `OwnerViewport` dirty):
  - `UIElement.AnchorMin/AnchorMax/OffsetMin/OffsetMax` setters (on actual value change);
  - `UIElement.AddChild` / `RemoveChild` and `UIViewport.Add` / `Remove`;
  - `UIViewport.AnchorMin/AnchorMax/OffsetMin/OffsetMax` setters (mark itself dirty);
  - standalone elements not attached to a viewport: invalidation is a no-op (viewport `Add` marks
    dirty anyway).
- `UISystem.Update` and `UISystem.Draw` both call the cached resolve path, so a normal frame does the
  full resolve once (in `Update`) and `Draw` hits the cache; a layout change between `Update` and
  `Draw` (or a Draw-only call with changed screen size) still resolves correctly.
- No static/global state; invalidation propagates through explicit ownership already added in the
  Step 2 review fixes (`Parent` chain + root `OwnerViewport`).

#### 3.2 Allocation-free ordered traversal

- `UISystem` owns a reusable `List<UIViewport> _orderedViewports`; replace LINQ
  `OrderBy(...).ToList()` with clear + add + stable insertion sort over the reused list each
  Update/Draw (stable ties preserve registration order; handles `SortOrder` or `Viewports` changes
  without extra version bookkeeping). No heap allocation once capacity is warm.
- `UISystem` owns a reusable `List<UIButton> _buttons`; replace recursive `yield` iterators with a
  single allocation-free recursive collect pass per `Update` (skips invisible elements, preserves
  existing hidden/disabled/click semantics), then use that list for hover/pressed/click updates;
  removes the duplicate `UpdateButtons` + second enumeration and duplicate `IsHovered` write.
- `DrawNineSlice`: remove per-call tuple arrays; compute the 3 destination columns/rows and 3 source
  columns/rows via `stackalloc` spans or local iteration (zero per-slice heap allocation), keeping
  existing validation order (all validation before any quad) and long-arithmetic overflow checks.
- Text layout cache (internal, no public API): per `UILabel`/`UIButton` internal cache of the last
  `TextLayoutOptions`/`TextLayoutResult`, keyed by font reference, text, font size, alignment,
  word wrap, wrap width, line spacing, container size and DPI scale; recompute only when the key
  changes or the font is disposed. Removes per-frame `TextLayoutOptions`/layout result/layout
  internal allocations for unchanged labels/buttons.
- Minor: track whether scissor was actually enabled in `Draw` and only call `ResetScissor` when needed
  (keeps the current `finally` safety).

#### 3.3 UI stats/diagnostics

- New public `Engine.UI.UIStats` readonly record struct (snapshot via `UISystem.Stats`), analogous to
  `Renderer2DStats`:
  - `ViewportCount` (registered viewports),
  - `VisibleViewportCount`,
  - `ButtonCount` (visible buttons collected during update),
  - `LayoutResolveCount` (viewports fully re-resolved in the current/last resolve pass; 0 on cache
    hit),
  - `DrawPassCount` (screen passes begun/last draw),
  - `DrawnElementCount` (elements with a positive rect whose draw handler ran),
  - `NineSliceQuadCount` (quads actually emitted by `UINineSliceImage`, including its solid-color
    fallback quad when no texture is set),
  - `TextLayoutBuildCount` / `TextLayoutCacheHitCount` (text layouts recomputed vs served from cache
    during the last `Draw`).
- Semantics documented on `UISystem`: `Update` resets frame counters and fills layout/input counts;
  `Draw` resets/refills draw counts and adds any layout resolves it performed; stats reflect the
  most recent Update/Draw cycle (Draw-only test calls still report their draw counts).
- Optional sandbox log in Step 4 will surface these stats; Step 3 only exposes API + tests.

#### 3.4 Tests (new in `Tests/Engine.UI.Tests`)

- Layout cache: first `Update` resolves every viewport, second identical `Update` resolves 0; changing
  screen size, viewport anchor/offset, element anchor/offset/`SetFixedRect`, child add/remove,
  `RemoveChild`/re-add, and `UIViewport.Add`/`Remove` each force a resolve; a layout change between
  `Update` and `Draw` is reflected in `Draw`; standalone `UIViewport.ResolveLayout` still caches and
  resolves after invalidation.
- Ordering/traversal: existing sort-order/hit-test/button hover/press/click behavior preserved
  (including hidden/disabled/nested buttons and stable equal-`SortOrder` ties), `ButtonCount` matches
  visible buttons, repeated Update/Draw with unchanged UI stays consistent.
- Stats: `DrawPassCount` skips hidden/empty/clipped-out viewports; `DrawnElementCount`,
  `NineSliceQuadCount`, text layout build/hit counts (first draw builds, second draw hits; changing
  text/font size/rect/font/DPI scale rebuilds; disposed font throws instead of stale cache).
- Nine-slice: existing 9-quad and small-rect tests unchanged; validation/overflow tests still pass.
- Keep all existing 26 UI tests passing; total expected UI tests ~35.

#### 3.5 Verification / files

- Files: `Engine/Engine.UI/UISystem.cs`, `UIElement.cs`, `UIViewport.cs`, `UIWidgets.cs`, new
  `UIStats.cs` (+ internal text cache helper if split), UI tests, `docs/phase-15-plan.md`,
  `ADR-020`, `AGENTS.md` (status/test totals). No dependency/package changes.
- Verification: `dotnet build` 0 warnings; full `dotnet test` all pass; `--demo=ui` smoke run exit 0;
  optionally measure steady-state allocations of repeated `Update`/`Draw` (report, not a brittle
  assertion if the renderer/text renderer allocate internally); update docs/status.
- Risks/limitations: cached text layout keeps the last layout result per label/button (small bounded
  memory); layout invalidation walks parent chain per setter (bounded by tree depth);
  `UIStats.DrawnElementCount` counts elements with positive resolved rect (hidden/empty subtrees not
  counted); merging viewport passes into one screen pass remains deferred (scissor/batching
  boundaries, per ADR-020).

### Step 3 delivered

- **Layout cache**: `UIViewport` caches the last resolved logical screen size + dirty flag and exposes
  internal `ResolveLayoutIfNeeded` (public `ResolveLayout` delegates unchanged). Dirty is set by
  viewport anchor/offset setters, `UIViewport.Add`/`Remove`, element anchor/offset setters (on value
  change via parent-chain walk to root `OwnerViewport`), and `UIElement.AddChild`/`RemoveChild`.
  `UISystem.Update` resolves once; `UISystem.Draw` hits the cache unless layout changed between
  `Update` and `Draw` (Draw-only calls also resolve/cache correctly).
- **Allocation-free traversal**:
  - `UISystem` reuses `_orderedViewports` with stable insertion sort by `SortOrder` (ties keep
    registration order) instead of LINQ `OrderBy().ToList()`.
  - Reuses `_buttons` with one recursive collection pass per `Update` instead of two recursive
    `yield` enumerations; single hover/pressed loop (removes duplicate `IsHovered` write and
    `UpdateButtons` helper).
  - `DrawElements` uses indexed loops over `IReadOnlyList` (no interface enumerator boxing);
    `DrawNineSlice` uses `stackalloc` spans for the 3×3 dest/source spans (no per-slice tuple arrays).
  - New internal `TextLayoutCache` per `UILabel`/`UIButton` caches the last `TextLayoutResult` keyed
    by font reference, text (ordinal), font size, raster scale, alignment, word wrap, line spacing and
    container size; disposed fonts still trigger `ObjectDisposedException`.
  - Scissor state tracked (`scissorActive`): `ResetScissor` only called when a clipped viewport
    actually set it / when still active in `finally`.
- **`UIStats`** (`Engine.UI.UIStats` readonly record struct; exposed via `UISystem.Stats`):
  `ViewportCount`, `VisibleViewportCount`, `ButtonCount`, `LayoutResolveCount`, `DrawPassCount`,
  `DrawnElementCount`, `NineSliceQuadCount`, `TextLayoutBuildCount`, `TextLayoutCacheHitCount`.
  `Update` resets/refills layout+input counters; `Draw` resets/refills draw counters and adds any
  layout resolves it performed; Draw-only calls report their own layout resolves.
- **Tests** (9 new; UI 35): `UIStatsAndCachingTests` (layout cache invalidation matrix, standalone
  Draw/screen-size cache, stats for hidden/zero-size viewports + nine-slice quads, text layout cache
  build/hit/invalidation and disposed font, nested/hidden/disabled/hidden-viewport button traversal,
  stable equal-`SortOrder` ties, scissor reset count) and
  `UILayoutTests.Viewport_ResolveLayout_RecalculatesAfterLayoutChanges`.
- No dependency/package changes; `Engine.UI` still references only Core/Graphics/Input/Mathematics/
  Rendering/Text.

### Step 3 verification

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 324 passed, 0 failed (UI 35; all other suites unchanged).
- `--demo=ui --exit-after-frames=60`: exit 0 (8 world entities, 4 anchored UI viewports).
- Source audit: no LINQ/iterator/builder allocations remain in `UISystem` update/draw paths; steady-
  state per-frame heap allocations from UI traversal/layout/9-slice are eliminated (only renderer/text
  renderer internal work remains; not GC-asserted in unit tests to avoid flakiness).

### Step 4 delivered

- `--demo=ui`: bottom-left "UIImage + textured button" panel expanded (viewport height 260) with the
  existing region image / FlipX image / textured button, the 148×38 `UINineSliceImage` frame with
  centered label, plus a second 60×12 `UINineSliceImage` whose vertical borders (8+8 > 12) scale down
  (6 quads emitted, no overlap) and a live green `UIStats` readout (`pass/drawn/9s/layout/buttons`).
  The readout intentionally omits text build/hit counters so steady-state text stays cache-stable.
- `UiDemo` logs periodic UI stats every 30 frames: `viewports`, `visible`, `buttons`, `layoutResolves`,
  `drawPasses`, `drawnElements`, `nineSliceQuads`, `textBuilds`, `textHits`, `avgFrame`/FPS; captured
  from `UISystem.Stats` after `OnRenderScreen` draws.
- Controls text updated; initialize log mentions UIStats logging.
- No new engine API/tests/packages for Step 4; existing 324 tests remain green.

### Step 4 verification (macOS, .NET SDK 10.0.405)

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 324 passed, 0 failed (Core 11, Mathematics 4, Scene 24, Rendering 54, Assets 45,
  Input 12, Animation 33, Physics 28, Audio 20, Text 19, UI 35, Procedural 21, Models 18).
- All 8 Sandbox demo smoke runs `--exit-after-frames=60` (`showcase`, `physics`, `stress`, `ui`, `3d`,
  `graybox`, `model`, `atlas`) exit code 0.
- `--demo=ui --exit-after-frames=90` log confirms steady-state UI stats:
  `viewports=4, visible=4, buttons=4, layoutResolves=0, drawPasses=4, drawnElements=24,
  nineSliceQuads=15, textBuilds=0, textHits=16, avgFrame≈8.3 ms (~120 FPS)` — layout and text caches
  hit every frame, 15 nine-slice quads (9 big + 6 small scaled).
- Visual check (macOS window screenshot of `--demo=ui`): bottom-left panel shows region image,
  textured button, FlipX image, framed 9-slice widget with centered label, thin scaled small 9-slice
  frame, and live `UI: pass=4 drawn=24 9s=15 / layout=0 buttons=4 text cache` readout; top-left HUD,
  clipped top-right stats/buttons, bottom-center panel and world labels all render cleanly without
  overlap; HUD stats show `Clicks: 0 | Screen: 750x450`.
- Dependency/package audit: no project reference or package changes in Step 4; `Engine.UI` refs
  unchanged.

### Step 2 verification

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 313 passed, 0 failed (UI 24; all other suites unchanged).
- `--demo=ui --exit-after-frames=60`: exit 0 (8 world entities, 4 anchored UI viewports).
- Visual screenshot verified: bottom-left panel shows framed 9-slice widget with fixed gold corners,
  stretched edges/center, centered label, plus existing image/FlipX/textured button rows.
- No project reference/package changes (`Engine.UI` deps unchanged).

### Step 1 verification

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 310 passed, 0 failed (UI 21; all other suites unchanged).
- No project reference or package changes (`Engine.UI` refs unchanged; no Scene/backend leak).
- `--demo=ui --exit-after-frames=60` exit 0 (logs 8 world entities, 4 anchored UI viewports);
  macOS window screenshot verified the bottom-left panel renders the region image, FlipX image and
  textured button without overlapping other viewports. Step 4 will add 9-slice/UI performance showcase
  and final QA.

## Known Limitations (Phase 15)

- `UIImage` stretches to the element rect (no aspect-fit modes); `UINineSliceImage` stretches
  edges/center (no tiled fill), has no flip flags, and borders are source-pixel insets without a
  per-element scale multiplier.
- Textures/regions are not owned by widgets (caller manages texture lifetimes/assets).
- Buttons do not expose per-state flip flags or 9-slice backgrounds; text behavior unchanged.
- Layout invalidation walks the element parent chain per setter change (bounded by tree depth);
  per-widget text layout caches keep the last `TextLayoutResult` alive; each visible viewport still
  uses its own `Renderer2D.BeginScreen`/`End` pass (merging passes deferred per ADR-020).
- `UIStats.DrawnElementCount` counts drawable widgets with a positive resolved rect (container/base
  elements and hidden/empty subtrees are not counted); `ButtonCount` counts visible button elements
  collected during `Update` (including buttons in hidden viewports so stale hover/pressed state is
  cleared).
