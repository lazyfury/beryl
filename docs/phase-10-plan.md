# Phase 10 Plan — Text Rendering and UI System (Large Milestone)

**Status: Implemented** — automated tests, all demo smoke runs and visual UI/world-label check verified;
owner acceptance pending.

Phase 10 addresses the remaining high-priority demo gap (no text/HUD) and introduces a screen-space UI
layer alongside world-space 2D text labels. It is split into two milestones that share one text
pipeline:

- **10A — Text/font pipeline + world-space labels**: font asset loading/rasterization, glyph atlas,
  deterministic text layout, world-space `TextLabel` component.
- **10B — UI system**: retained UI tree, screen-relative anchored `UIViewport`s, panels/labels/buttons,
  screen-pass rendering with clipping, mouse hit-testing and click events.

Rules from [`AGENTS.md`](../AGENTS.md) and ADRs 001–013 apply. Decisions are recorded in
[ADR-014](architecture/decisions/ADR-014-text-rendering.md) and
[ADR-015](architecture/decisions/ADR-015-ui-system.md) (both Accepted — owner approved, implemented).

## 1. Scope

### 10A — Text/font pipeline and world-space labels (`Engine.Text`)

- Font package: **`StbTrueTypeSharp 1.26.13`** (Unlicense OR MIT, pure C# TTF rasterizer, no native
  dependencies) pinned in `Directory.Packages.props`, referenced only by `Engine.Text`.
- Font asset:
  - `FontFace` (CPU font data; immutable, cacheable via `AssetManager`; no GPU resources).
  - `TrueTypeFontLoader : IAssetLoader<FontFace>` (TTF/TrueType bytes; rejects invalid fonts with
    `AssetLoadException`).
  - Add an open-license TTF font asset (e.g., `Assets/Fonts/Inter-Regular.ttf`, OFL) plus its license
    file, copied to Sandbox output.
- Text layout (CPU, deterministic, testable without GPU):
  - `TextLayoutOptions`: `FontSize` (logical units per em), `HorizontalAlignment`
    (Left/Center/Right), `VerticalAlignment` (Top/Middle/Bottom), `WordWrap`/`WrapWidth`, `LineSpacing`
    multiplier.
  - `TextLayout` / `TextLayoutResult`: measured `Bounds`/`LineCount` and per-glyph placements (UTF-16
    input decoded to codepoints; `\n` newlines; word wrapping at spaces with long-word breaking;
    kerning; missing glyphs map to a visible fallback/`U+FFFD`; tabs expanded or rejected explicitly).
  - Unit convention: layout coordinates are top-left origin, +X right, +Y down (same as UI/screen
    space); glyph rasterization size is derived from `FontSize` × raster scale (UI: framebuffer/logical
    DPI scale; world labels: configurable pixels-per-world-unit).
- Glyph atlas + rendering:
  - `FontAtlas`/`TextRenderer`: dynamic glyph rasterization into RGBA8 atlas pages owned as
    `ITexture`s (white RGB + coverage alpha, linear filtering); shelf packing with multiple pages;
    glyph cache keyed by `(codepoint, rasterPixelSize)`; deterministic single-threaded creation;
    deterministic disposal (context-current).
  - Text is drawn as textured quads through `Renderer2D` (reusing its batching/shader/blending); atlas
    texture changes flush batches as with sprites.
- World-space labels:
  - `TextLabel : Component` (in `Engine.Text`): `Font` (`FontFace` reference), `Text`,
    `FontSize` (world units em height), `Color`, alignment/wrap/line-spacing options,
    `PixelsPerUnit`/rasterization scale. Position/rotation/scale come from the entity
    `Transform.WorldMatrix`; supports placement in 2D world space (camera pan/zoom moves/scales labels).
  - `TextRenderer.DrawWorldLabels(Renderer2D renderer, Scene scene)` draws all visible world labels
    during the world render pass (after sprites; world labels use the camera already bound in
    `Renderer2D`). App/scene code calls it explicitly (no runtime edge).
- Tests: font loader validation/errors; layout metrics/newlines/wrapping/alignment/kerning/missing
  glyphs; atlas packing/glyph cache/multi-page/overflow/disposal with fake graphics device; text quad
  generation/regions/color/batching; world label transform integration with fake renderer/scene.

### 10B — UI system (`Engine.UI`)

- **Coordinate systems:**
  - Screen/UI coordinates: **logical client pixels, top-left origin, +X right, +Y down** (identical to
    `IInputState.MousePosition`; no mouse coordinate conversion needed).
  - UI viewport local coordinates: origin at the resolved viewport top-left, logical pixels.
  - HiDPI: UI layout/hit-testing stay in logical pixels; rendering scales to framebuffer pixels via a
    screen-space projection and rasterizes text at `logical size × framebuffer/logical scale` for
    crisp glyphs; scissor rectangles convert logical→framebuffer pixels.
- **Screen-relative `UIViewport`:**
  - Layout model: `AnchorMin`/`AnchorMax` (normalized `[0,1]` screen coordinates) plus
    `OffsetMin`/`OffsetMax` (logical pixels relative to the anchored screen corners);
    `ResolveRect(screenLogicalSize)` returns the viewport rectangle:
    `min = AnchorMin * screenSize + OffsetMin`, `max = AnchorMax * screenSize + OffsetMax`.
  - Supports fixed-size anchored viewports and stretched viewports, e.g.:
    - full screen: anchors (0,0)-(1,1), offsets (0,0)-(0,0);
    - top-left HUD 240×120 at margin 16: anchors (0,0)-(0,0), offsets (16,16)-(256,136);
    - bottom-right 160×160 at margin 16: anchors (1,1)-(1,1), offsets (-176,-176)-(-16,-16);
    - centered 600×400: anchors (0.5,0.5)-(0.5,0.5), offsets (-300,-200)-(300,200).
  - Properties: `SortOrder` (render + hit-test order), `ClipContent` (scissor clipping to the resolved
    viewport rect), `Visible`, root element list; viewports reposition automatically when the window
    resizes.
- **Retained UI tree (independent of `Scene`):**
  - `UIElement` base: `AnchorMin`/`AnchorMax`/`OffsetMin`/`OffsetMax` relative to parent content rect
    (same model as viewport), `Visible`, `BlocksPointer`, children, resolved `UIRect`.
  - `UIPanel`: background color and optional texture + `TextureRegion?`.
  - `UILabel`: text properties (`Font`, `Text`, `FontSize` logical px, `Color`, horizontal/vertical
    alignment, wrapping/line spacing), draws via the shared text pipeline/atlas inside the element
    rect.
  - `UIButton`: `UILabel` content plus normal/hover/pressed colors and `Clicked` event.
  - Layout is deterministic top-down resolution in tree order; no auto-layout stacks/grids yet.
- **Rendering:**
  - Add additive `Renderer2D.BeginScreen(float viewportWidth, float viewportHeight)` establishing an
    orthographic logical-pixel projection (1 unit = 1 pixel, bottom-left origin/+Y up) with `End()` as
    usual; UI/text converts top-left/+Y-down coordinates into that space; UI panels/labels
    are submitted as quads/text through `Renderer2D` (reusing batching/shader/blending).
  - Add additive scissor contract to `Engine.Graphics`: `IGraphicsDevice.SetScissor(int x, int y, int
    width, int height)` / `ResetScissor()` in framebuffer pixels (top-left origin documented),
    implemented in OpenGL (`glScissor` Y-flip + enable/disable) and fakes/tests.
  - `UISystem`/`UIRenderer` draws viewports sorted by `SortOrder` (ties: insertion order) after the
    world pass: for each visible viewport, resolve/apply scissor if `ClipContent`, `BeginScreen`,
    draw panels/labels/buttons in tree order, `End`, reset scissor. One screen pass per viewport keeps
    scissor state changes safe with batching.
  - World pass draws sprites + world labels; UI pass draws viewports on top (screen space).
- **Input and interaction:**
  - `UISystem.Update(IInputState input, Vector2 screenLogicalSize, float deltaSeconds)` resolves layout
    and routes pointer input in logical pixels: topmost viewport by sort order, topmost visible element
    under cursor, respecting viewport clipping and `BlocksPointer`; tracks hover/pressed/clicked
    states; `UIButton.Clicked` fires on press+release over the same button (disabled/hidden elements
    ignored).
  - Exposes `PointerOverUI` (and optional consumed state) so applications can avoid world clicks when
    the pointer is over blocking UI.
  - Keyboard focus/navigation, text input/IME, drag/scroll panels, touch/gamepad are out of scope for
    this milestone.
- Tests: viewport anchor/offset resolution at multiple screen sizes (examples above), element nested
  layout, screen pass quad/text batches + stats, scissor setup/reset per viewport, button
  hover/press/click state machine with fake `IInputState`, sort order/clipping/visibility/pointer
  blocking, HiDPI logical-vs-framebuffer conversion, disposal.
- Sandbox demo: add `--demo=ui` scene showing:
  - anchored viewports (top-left title/controls HUD, top-right stats/buttons, bottom-center panel) that
    stay anchored when resizing;
  - panel + labels + clickable buttons (e.g., toggle a counter/play tone);
  - world-space labels in the 2D scene (floating text at world positions, moving/rotating/scaling with
    the camera; e.g., labels above physics entities) proving world-space placement;
  - keep existing demos (`showcase`, `physics`, `stress`) and smoke mode working.

## 2. Architecture (owner approved)

See [ADR-014](architecture/decisions/ADR-014-text-rendering.md) and
[ADR-015](architecture/decisions/ADR-015-ui-system.md). Summary of the decisions:

1. **Font package/approach:** use `StbTrueTypeSharp 1.26.13` (Unlicense OR MIT) for TTF parsing and
   glyph rasterization; implement our own deterministic text layout and dynamic glyph atlas on top so
   rendering uses the existing `Renderer2D`/graphics contracts (no MonoGame/FontStashSharp runtime
   dependency). Alternative considered: `FontStashSharp` (zlib, higher-level atlas/layout, brings
   transitive packages including `StbImageSharp 2.30.15` + bitmap font library, less control over
   rendering integration).
2. **Module layout and edges:**
   - New `Engine.Text` (`Assets`, `Core`, `Graphics`, `Mathematics`, `Rendering`, `Scene` refs +
     `StbTrueTypeSharp` package): font assets, layout, atlas/text renderer, `TextLabel` component.
   - New `Engine.UI` (`Core`, `Graphics`, `Input`, `Mathematics`, `Rendering`, `Engine.Text` refs):
     retained UI tree, viewports, layout, rendering, input/buttons. `Engine.UI` does not reference
     `Scene`; world labels stay in `Engine.Text`.
   - `Sandbox.Game → Engine.Text, Engine.UI`; new `Tests/Engine.Text.Tests`,
     `Tests/Engine.UI.Tests`. No runtime edge; `Engine.Rendering` stays UI/Text-free except additive
     `BeginScreen`; `Engine.Graphics` gains additive scissor API; OpenGL is the only backend change.
3. **World-space text:** `TextLabel : Component` on scene entities using `Transform.WorldMatrix` +
   `FontFace`/`TextRenderer`, drawn during the world pass after sprites; camera pan/zoom/rotation/scale
   affect labels naturally. Font raster scale is configurable (`PixelsPerUnit`); no camera-zoom-aware
   re-rasterization or SDF in this milestone.
4. **Screen-relative viewports:** anchored `AnchorMin/AnchorMax` + `OffsetMin/OffsetMax` layout in
   logical pixels relative to the screen; UI is a retained tree independent of Scene; viewports render
   in `SortOrder` with optional scissor clipping and clip-aware pointer hit-testing.
5. **Rendering reuse:** text and UI render as textured quads through `Renderer2D` (no new shader/vertex
   format), with additive `Renderer2D.BeginScreen` for top-left pixel-space projections and additive
   `IGraphicsDevice.SetScissor/ResetScissor` for viewport clipping. UI renders after the world pass.
6. **Font asset:** add one open-license TTF (OFL/Apache-2.0, with license notice) under
   `Assets/Fonts/` loaded via `AssetManager`/`TrueTypeFontLoader`; font handles/source ownership follows
   existing asset rules (`AssetHandle<FontFace>` kept alive by owner).
7. **Scope boundaries:** TTF + basic Unicode (Latin/ASCII + UTF-8; no complex shaping/RTL/bidi/emoji),
   no rich text markup/SDF/outlines/shadows, no UI auto-layout stacks/scroll views/animations, no
   keyboard focus/IME/drag/touch/gamepad, no UI serialization/editor; these remain future work.

## 3. Milestone 10 Waves

| Wave | Work package | Key deliverables | Status |
| --- | --- | --- | --- |
| 1 | Architecture/contracts | Finalize/approve ADR-014/015; pin `StbTrueTypeSharp 1.26.13`; define `Engine.Text` and `Engine.UI` contracts; update docs | Done |
| 2 | Font + text layout | Create `Engine.Text`; `FontFace`/`TrueTypeFontLoader`/`TextLayout`/`TextLayoutOptions`; add open-license TTF + license; CPU tests | Done |
| 3 | Atlas + text rendering + world labels | `FontAtlas`/`TextRenderer`, `Renderer2D.BeginScreen`, `TextLabel` component + world label drawing; fake-device tests | Done |
| 4 | UI core + viewports | Create `Engine.UI`; `UIRect`/layout, `UIViewport` anchoring, `UIElement`/`UIPanel`/`UILabel`; layout tests | Done |
| 5 | Scissor + UI rendering | `IGraphicsDevice.SetScissor/ResetScissor` + OpenGL backend; `UISystem`/screen pass; clipping; render tests | Done |
| 6 | UI input + buttons | Hit-testing/pointer routing, `UIButton` states/`Clicked`, `PointerOverUI`, fake input tests | Done |
| 7 | Sandbox `ui` demo | Anchored viewports, panels/labels/buttons, world-space labels, resize/HiDPI check; existing demos/smoke intact | Done |
| 8 | QA/docs | Build 0 warnings, full tests, dependency/API audit, smoke + visual screenshots, package/font license notes, docs status | Done |

## 4. Acceptance Criteria

Automated:

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: all existing 197 tests plus new Text/UI tests covering at least:
  - font loader: valid TTF loads metrics; invalid/missing data throws `AssetLoadException`; asset
    manager cache integration;
  - layout: measure/line height/kerning, `\n`, word wrapping with long words, left/center/right and
    top/middle/bottom alignment, missing glyph fallback, empty text, deterministic output;
  - atlas/text renderer: dynamic glyph rasterization/cache keyed by size, page overflow allocates a
    new page, texture creation/disposal via fake device, glyph quad UVs/sizes/colors/batching, stats
    consistency;
  - world labels: transform matrix placement/rotation/scale, alignment origin, draw order after
    sprites, empty/no-font labels skipped without throwing;
  - UI layout: viewport anchor/offset resolution for fullscreen/top-left/bottom-right/centered at
    multiple screen sizes, resize behavior, nested element anchor/offset resolution, invalid sizes;
  - UI rendering: `BeginScreen` projection maps top-left logical pixels to clip space, panels/labels
    batched, scissor set/reset per clipped viewport, sort order, HiDPI scissor conversion, stats;
  - UI input: hover/press/click transitions on buttons (press+release same button; release outside
    cancels), topmost viewport/element priority, hidden/disabled/BlocksPointer, clipping excludes
    outside clicks, `PointerOverUI` flag, sort order;
  - disposal: `TextRenderer`/`UISystem` release atlas textures/GPU resources deterministically;
  - dependency/API audit: no StbTrueTypeSharp or backend types in public `Engine.Text`/`Engine.UI`
    APIs; edges as approved; no runtime/text/UI forbidden dependencies.
- Sandbox smoke runs (`--demo=ui`, existing demos) exit 0 with ordered teardown.

Manual (macOS first, Windows/Linux when available):

- `--demo=ui` shows crisp text in multiple sizes; world labels move/rotate/scale with the camera and
  can be placed anywhere in 2D world space; HUD viewports stay anchored at screen corners/center while
  dragging/resizing the window; clipping works; buttons react to hover/click and trigger actions/audio;
  existing demos still render correctly.

## 5. Planned Module Edges and Packages

| Edge / package | Reason | Status |
| --- | --- | --- |
| `StbTrueTypeSharp 1.26.13` package in `Engine.Text` | Pure C# TrueType parsing/rasterization (Unlicense OR MIT) | Added (Phase 10) |
| `Engine.Text` new project → `Engine.Assets`, `Engine.Core`, `Engine.Graphics`, `Engine.Mathematics`, `Engine.Rendering`, `Engine.Scene` | Font loader, glyph atlas/text rendering via Renderer2D, world label component | Added (Phase 10) |
| `Engine.UI` new project → `Engine.Core`, `Engine.Graphics`, `Engine.Input`, `Engine.Mathematics`, `Engine.Rendering`, `Engine.Text` | Retained UI tree, viewports, rendering, input | Added (Phase 10) |
| `Sandbox.Game → Engine.Text`, `Engine.UI` | UI/text demo | Added (Phase 10) |
| `Tests/Engine.Text.Tests`, `Tests/Engine.UI.Tests` | New test projects | Added (Phase 10) |
| Additive APIs in existing modules | `Renderer2D.BeginScreen`, `IGraphicsDevice.SetScissor/ResetScissor` (+ OpenGL impl), `ITexture.UpdateRegion` (+ OpenGL impl) | Added (Phase 10) |

`Engine.UI` must not reference `Engine.Scene`; `Engine.Rendering` must not reference `Engine.Text`/
`Engine.UI`; `Engine.Text`/`Engine.UI` must not reference OpenGL/Silk/Platform/Window; public APIs
expose only engine/System.Numerics types. New edges must be added to
`docs/architecture/module-dependencies.md` and kept acyclic.

## 6. Delivered (Phase 10)

- Package `StbTrueTypeSharp 1.26.13` pinned and referenced only by `Engine.Text`; OFL font asset
  `Assets/Fonts/Lato-Regular.ttf` + `OFL.txt` added and copied to output.
- `Engine.Text`: `FontFace` (IDisposable CPU font), `TrueTypeFontLoader`, `TextLayoutOptions`,
  `TextLayoutEngine`/`TextLayoutResult`/`TextGlyphPlacement` (UTF-16 decode, newlines, word wrap,
  long-word breaking, kerning, missing-glyph `?` fallback, alignment, raster scale), `TextLabel :
  Component`, `TextRenderer` (dynamic 1024² glyph atlas pages, glyph cache, strip packing, atlas
  texture updates via `ITexture.UpdateRegion`, world/screen layout drawing).
- `Engine.Graphics`/`Engine.Rendering`: additive `ITexture.UpdateRegion` (+ OpenGL `glTexSubImage2D`),
  `IGraphicsDevice.SetScissor/ResetScissor` (+ OpenGL state), `Renderer2D.BeginScreen(width, height)
  (logical-pixel projection, 1 unit = 1 pixel, +Y up)`; test fakes updated.
- `Engine.UI`: `UIRect`, `UIElement` anchor/offset layout, `UIViewport` screen-relative anchoring with
  `SortOrder`/`ClipContent`/`Visible`, `UIPanel`, `UILabel`, `UIButton` (hover/press/click),
  `UISystem` (layout, pointer hit-testing with clipping/order/PointerOverUI, screen-space drawing with
  per-viewport scissor and DPI-scaled text).
- `Sandbox.Game`: new `--demo=ui` scene with three anchored viewports (top-left HUD, top-right clipped
  stats/buttons panel, bottom-center panel) and world-space labels (plain, rotating, scaled); fonts
  registered with `AssetManager`; existing demos/smoke unchanged.
- Tests: `Tests/Engine.Text.Tests` (19 tests) and `Tests/Engine.UI.Tests` (18 tests) plus 2
  `Renderer2D.BeginScreen` tests.

## 7. Verification

Automated (macOS, .NET SDK 10.0.405):

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 236 passed, 0 failed (Core 11, Mathematics 4, Scene 24, Rendering 28, Assets 39,
  Input 12, Animation 33, Physics 28, Audio 20, Text 19, UI 18).
- Sandbox smoke runs `--exit-after-frames=60` (`showcase`, `physics`, `stress`, `ui`): all exit 0;
  `ui` logs font load and `8 world entities, 3 anchored UI viewports`, plus ordered teardown.
- Visual check (macOS window screenshot of `--demo=ui`): crisp font rendering, world-space labels
  visible in 2D scene, anchored panels/labels/buttons rendered at expected screen positions, clipped
  top-right panel; demo world-label positions/sizes were tuned afterward (re-screenshot pending display
  availability; automated layout/scissor checks cover the tuned layout).
- Dependency audit: `StbTrueTypeSharp` referenced only by `Engine.Text`; public APIs contain no
  Stb/OpenGL/Silk types; edges exactly as approved; graph acyclic; OFL license file included.
- Known nuance: `ITexture.UpdateRegion` was added (not explicitly listed in the original plan) to
  support incremental glyph-atlas uploads; recorded in ADR-014/015 and dependency notes.

Manual checks pending: click buttons (`Increment Counter`, `Play Tone`, `Toggle World Label`), drag
resize the window to confirm anchored viewports follow, and camera pan/zoom over world labels
(automation permission still blocks synthetic input). Windows/Linux runtime remains unverified.

## 8. Risks and Notes

- **Font licensing/package availability:** `StbTrueTypeSharp 1.26.13` metadata verified on NuGet
  (Unlicense OR MIT, pure managed, no dependencies); NuGet endpoint had transient SSL failures before,
  so restore may need retry/mirror. The bundled TTF font requires an open license (OFL/Apache-2.0)
  and a committed license file; verify font redistribution terms.
- **Text quality/DPI:** dynamic atlas rasterizes per pixel size; UI raster scale must use
  framebuffer/logical scale for crisp text on HiDPI; world labels rasterize at a configurable
  pixels-per-world-unit and can blur when the camera zooms far in/out (no SDF/zoom-aware rasterization
  in this milestone). Atlas overflow allocates additional pages (extra texture flushes); extremely
  large/many-size text may pressure atlas memory.
- **Layout complexity:** basic UTF-16→codepoint handling, `\n`, word wrapping, kerning, alignment;
  no bidi/complex shaping/grapheme clusters/rich text/markup/ellipsis; long-word breaking and whitespace
  normalization must be specified by tests. Layout caching is optional; per-frame layout of many
  labels may cost CPU (can cache later).
- **Scissor + batching:** scissor state is orthogonal to Renderer2D batches; UI renderer uses one
  BeginScreen/End pass per viewport and sets/resets scissor around it. OpenGL scissor uses framebuffer
  pixels bottom-left; contract defines top-left conversion; HiDPI logical→framebuffer scaling must be
  verified. Forgetting to reset scissor would clip world/next frame.
- **UI tree/lifetime:** retained UI elements reference `FontFace`/`ITexture` owned elsewhere; owners
  must keep assets alive while rendered (same rule as `SpriteRenderer`). `UISystem` disposes text
  atlas textures while context is current; element trees are plain managed objects.
- **Input semantics:** left-button press/release matching, hover, order/clipping; no keyboard focus,
  text input/IME, scrolling, drag, touch/gamepad in Phase 10. `PointerOverUI` must be checked by apps
  to suppress world clicks; world and UI input remain single-threaded frame-phase driven.
- **Module layering:** adding `Engine.Text`/`Engine.UI` edges must keep the graph acyclic and avoid
  leaking StbTrueTypeSharp types or backend types into public APIs; `Renderer2D.BeginScreen` and
  scissor API changes require updating fake devices in existing tests.
- **Platform verification:** only macOS runtime is verified; Windows/Linux and font/text rendering
  differences (DPI/font hinting) remain unverified.

## 9. Change Control

- New package `StbTrueTypeSharp 1.26.13`, new `Engine.Text`/`Engine.UI` projects/edges, additive
  `Renderer2D.BeginScreen` and `IGraphicsDevice.SetScissor/ResetScissor` require owner approval of
  ADR-014/ADR-015 before implementation.
- Existing module public APIs remain source-compatible (interface additions to `IGraphicsDevice` affect
  existing test fakes and must be updated). Font/renderer ownership and disposal rules follow ADR-003.
