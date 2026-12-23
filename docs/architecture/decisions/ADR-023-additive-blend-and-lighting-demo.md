# ADR-023: Additive Blend Mode and 2D Lighting Prototype Demo

- **Status:** Implemented (preview/prototype)
- **Date:** 2026-12-23
- **Owner approval:** Requested by owner ("2D lighting? add it to a demo")

## Context

The engine already has batched 2D sprite rendering, procedural textures and UI/HUD support, but no
dedicated 2D lighting pipeline. Proper 2D lighting (light accumulation/lightmaps, normal maps, shadows)
needs render-target/FBO abstraction and shader work that is a larger future phase. The owner asked to
see 2D lighting in a demo now to evaluate the visual direction.

## Decision

Add the minimal graphics/rendering capability needed for a convincing preview, without a new module
or package:

1. **`Engine.Graphics.BlendMode`** (`Alpha`, `Additive`) and
   `IGraphicsDevice.SetBlendMode(BlendMode)` (default interface no-op keeps existing mock/backends
   source-compatible). `OpenGLGraphicsDevice` maps Alpha to `SrcAlpha/OneMinusSrcAlpha` and Additive to
   `SrcAlpha/One`.
2. **`Renderer2D.SetBlendMode(BlendMode)`**: requires an active pass; flushes the current batch before
   changing device blend state so already-queued quads keep their blend mode; resets to `Alpha` on
   `Begin`/`BeginScreen`/`End`; counts the flush as normal draw-call stats.
3. **`--demo=lighting` (`LightingDemo`)**: checker floor + colored crates/orbs rendered normally, then
   an ambient-darkness overlay (`alpha≈0.78` dark navy), then three orbiting radial point lights plus a
   cursor-following warm light drawn additively with a generated radial-falloff texture (128×128 RGBA
   alpha). HUD explains the prototype and controls; free-camera WASD/arrows + wheel zoom.
4. Tests: `Renderer2DTests.SetBlendMode_FlushesCurrentBatch_AndResetsAfterEnd` verifies device blend
   transitions, batch flush/draw counts, and reset after `End`.

## Consequences

- Plus: immediately visible 2D lighting effect using existing sprite batching/procedural assets, zero
  new packages/modules; additive blend primitive is reusable for particles/glow later.
- Limits: this is a **screen-space overlay prototype**, not a true lightmap/FBO lighting system: no
  normal maps, shadows/occluders, light culling or dynamic light accumulation; overlays dim UI only if
  drawn after UI (demo draws before screen pass). Full 2D lighting remains a future phase requiring
  `RenderTarget2D`/FBO abstraction and shader passes.
- Verification: build 0 warnings; all tests pass (Rendering 57; total 354); `--demo=lighting`
  `--exit-after-frames=90` exit 0; macOS screenshot verified ambient dark scene with warm/cyan/magenta
  orbiting lights, cursor light and HUD.
