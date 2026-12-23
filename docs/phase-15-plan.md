# Phase 15 Plan — UI Images, 9-Slice and UI System Optimization

**Status: In progress** — Step 1 implemented and awaiting owner confirmation; Steps 2–4 pending.
Phase 14 (2D rendering optimization) was accepted by the owner. Decisions are recorded in
[ADR-020](architecture/decisions/ADR-020-ui-images-and-optimization.md).

## Steps (each confirmed by owner before starting the next)

| Step | Content | Status |
| --- | --- | --- |
| 1 | `UIImage` widget + textured `UIButton` state textures/regions (normal/hover/pressed) + tests | **Implemented — awaiting confirmation** |
| 2 | 9-slice image widget (border insets, 9-quad rendering, validation, tests) | Pending |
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
