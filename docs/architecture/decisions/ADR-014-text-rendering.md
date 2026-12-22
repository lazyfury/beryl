# ADR-014: Text Rendering Pipeline and World-Space Labels

- **Status:** Accepted (implemented in Phase 10)
- **Date:** 2026-12-23
- **Owner approval:** Approved

## Context

The engine has 2D rendering (`Renderer2D`, `Camera2D`, `TextureRegion`), asset loading
(`AssetManager`, `IAssetLoader<T>`), scene components/transforms, input and screen-space camera
helpers, but no text or font pipeline. The UI/text milestone requires crisp labels in two contexts:

1. **World-space labels** placed anywhere in the 2D scene (entities with Transform hierarchy,
   positioned/rotated/scaled, affected by Camera2D pan/zoom).
2. **Screen-space UI labels** (within screen-relative UI viewports, logical pixels, DPI-aware).

Both contexts should share one font asset, layout and glyph-atlas pipeline, while keeping modules
backend-agnostic and avoiding a heavyweight UI/rendering framework dependency.

## Problem

How should TTF font data be loaded and rasterized, how should text be laid out deterministically, how
should glyph textures be owned/rendered, and how should world-space labels integrate with Scene/
Renderer2D without leaking third-party or graphics-backend types?

## Considered alternatives

**A. Hand-write TTF parsing/rasterization.** No dependency but significant complexity/risk. Rejected.

**B. FontStashSharp (zlib, platform-agnostic).** Provides font systems, dynamic atlases and layout,
but brings transitive packages (`StbImageSharp 2.30.15`, `Cyotek.Drawing.BitmapFont`,
`FontStashSharp.Rasterizers.StbTrueTypeSharp`, `System.Numerics.Vectors`) and more integration/version
overlap with existing `StbImageSharp 2.30.16`; rendering integration with our `Renderer2D` requires
adapting its vertex APIs. Viable fallback, but heavier than needed.

**C. `StbTrueTypeSharp 1.26.13` (Unlicense OR MIT, pure C# port of stb_truetype) with engine-owned
layout/atlas/rendering (chosen).** Handles TTF parsing/rasterization reliably; no native dependencies
or transitive packages; we control deterministic layout, dynamic atlas pages, glyph metrics and draw
via existing `Renderer2D` quads (no new shader/vertex format). Aligns with the project's
educational/architectural goals.

**D. Pre-baked bitmap font atlases only.** Simple rendering but requires external tooling, fixed sizes
(blurry scaling), no arbitrary TTF assets; not suitable for UI text sizes/DPI. Rejected.

**E. Put text into `Engine.Rendering` directly.** Smallest project count, but font asset loading/
rasterization/layout is domain logic and would make Rendering depend on Assets/package. Dedicated
`Engine.Text` keeps boundaries clean.

## Decision

1. **New `Engine.Text` module.** References `Engine.Assets` (asset loader contract), `Engine.Core`
   (logging), `Engine.Graphics` (ITexture/IGraphicsDevice/TextureRegion), `Engine.Mathematics`
   (Color), `Engine.Rendering` (Renderer2D), `Engine.Scene` (Component base); package
   **`StbTrueTypeSharp 1.26.13`** pinned in `Directory.Packages.props` and referenced only here.
   Public APIs expose only engine/System.Numerics types; StbTrueTypeSharp types stay internal.
2. **Font assets.** `FontFace` holds immutable CPU font data (TTF bytes/metrics/rasterization
   internals) and is loaded via `TrueTypeFontLoader : IAssetLoader<FontFace>` through `AssetManager`
   (path identity as before). Invalid/missing fonts throw `AssetLoadException`. A bundled open-license
   TTF (OFL or Apache-2.0) with license file under `Assets/Fonts/` is copied to Sandbox output and kept
   alive by its owner (`AssetHandle<FontFace>`), mirroring texture/audio asset rules.
3. **Deterministic text layout (CPU).** `TextLayoutOptions` (`FontSize` in logical units per em,
   horizontal alignment Left/Center/Right, vertical alignment Top/Middle/Bottom, word wrap/wrap width,
   line spacing multiplier) produces `TextLayout` with measured bounds/line count and per-glyph
   placements (codepoint, position, size/advance/bearing). Rules: UTF-16→codepoint decoding, `\n`
   newlines, word wrap at spaces with long-word breaking, kerning, missing glyph fallback, explicit
   tab handling, top-left +Y-down layout coordinates. Layout is pure/deterministic and testable
   without GPU. Complex scripts/RTL/bidi/rich text/emoji are out of scope.
4. **Glyph atlas + text rendering.** `FontAtlas`/`TextRenderer` (owned by app/UI system; created with
   `IGraphicsDevice`/`ILogger`; disposed while context is current) dynamically rasterizes glyphs into
   RGBA8 `ITexture` pages (white RGB + alpha coverage, shelf packing; multiple pages when full; glyph
   cache keyed by `(codepoint, rasterPixelSize)`). Glyph pixels are uploaded incrementally via an
   additive `ITexture.UpdateRegion(x, y, width, height, rgbaPixels)` contract (OpenGL
   `glTexSubImage2D`). Text is emitted as textured quads through
   `Renderer2D.DrawSprite(transform, size, atlasTexture, color, region)`, reusing batching, shader and
   alpha blending; texture changes flush batches. Raster pixel size = requested logical font size ×
   raster scale (UI: framebuffer/logical DPI scale; world labels: configurable `PixelsPerUnit`).
   No SDF/outline/shadow/zoom-aware rerasterization in this milestone.
5. **World-space labels.** `TextLabel : Component` in `Engine.Text` holds `Font` (`FontFace`),
   `Text`, `FontSize` (world-unit em height), `Color`, alignment/wrap/line spacing, and raster scale
   (`PixelsPerUnit`). Layout local coordinates (top-left/Y-down) are mapped to Y-up world local space
   and transformed by `Entity.Transform.WorldMatrix` (position/rotation/scale; hierarchy supported).
   `TextRenderer.DrawWorldLabels(Renderer2D, Scene)` draws visible labels during the world pass (caller
   invokes it after sprites; app-driven like animation/physics, no `Runtime → Text` edge; layering/
   sorting by z/layer is future work).
6. **Screen pass support.** Additive `Renderer2D.BeginScreen(float viewportWidth, float
   viewportHeight)` sets an orthographic logical-pixel projection (1 unit = 1 logical pixel, origin at
   the bottom-left, +Y up, matching sprite/text UV orientation); `End()` behaves as before. UI code
   converts top-left/+Y-down screen rectangles into this space (`centerY = screenHeight - y - h/2`).
   World pass (`Begin(Camera2D)`) and screen pass are separate `Begin`/`End` sequences in a frame.
7. **Dependencies/scope.** No runtime edge; `Engine.Rendering`/`Engine.Graphics` do not reference
   `Engine.Text`; no OpenGL/Silk/Platform types in `Engine.Text`; existing libs stay backend-agnostic.

## Consequences

- One shared, testable text pipeline provides both world-space labels and UI labels; no new shader or
  vertex format and no native font dependency.
- Full control over atlas ownership/disposal, deterministic layout and rendering integration; future
  SDF/rich text/fallback chains can build on `FontFace`/`TextLayout`/`TextRenderer`; switching to
  FontStashSharp later would only affect `Engine.Text` internals.
- Adding `Engine.Text → Assets/Graphics/Rendering/Scene` edges and the `StbTrueTypeSharp` package
  requires dependency table updates; public APIs remain free of third-party/backend types.
- Limitations: TTF/basic Unicode text only; fixed rasterization scale means world labels may blur at
  extreme camera zoom; atlas memory grows with distinct font sizes/pages; per-frame layout of many
  labels may cost CPU (caching is a future optimization); font asset license must be preserved.
