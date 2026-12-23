# Phase 15 Plan — UI Images, 9-Slice and UI System Optimization

**Status: In progress** — Steps 1–2 implemented and awaiting owner confirmation; Steps 3–4 pending.
Phase 14 (2D rendering optimization) was accepted by the owner. Decisions are recorded in
[ADR-020](architecture/decisions/ADR-020-ui-images-and-optimization.md).

## Steps (each confirmed by owner before starting the next)

| Step | Content | Status |
| --- | --- | --- |
| 1 | `UIImage` widget + textured `UIButton` state textures/regions (normal/hover/pressed) + tests | **Implemented** |
| 2 | 9-slice image widget (border insets, 9-quad rendering, validation, tests) | **Implemented — awaiting confirmation** |
| 3 | UI system performance: layout dirty caching/single resolve, allocation-free ordered traversal, UI stats + tests | Pending |
| 4 | Update `--demo=ui` for 9-slice/UI performance, final visual screenshot/smoke runs, Phase 15 docs/QA | Pending |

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

## Known Limitations (Step 1)

- `UIImage` stretches to the element rect; no aspect-ratio modes or 9-slice yet.
- Textures/regions are not owned by widgets (caller manages texture lifetimes/assets).
- Buttons do not expose per-state flip flags; text behavior unchanged.
- Layout still resolves twice per frame and allocates ordered lists/iterators until Step 3.
