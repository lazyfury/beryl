# Phase 16 Plan — 2D Lighting: Lightmap, Shadows and Culling

**Status: Implemented** — lightmap, hard shadows and culling implemented and verified; `--demo=lighting`
upgraded; owner acceptance pending. Decisions recorded in
[ADR-024](architecture/decisions/ADR-024-2d-lighting-lightmap-shadows-culling.md).

## 1. Goals

Turn the additive-overlay lighting preview into a reusable engine-level 2D lighting path with:

- **Ambient + colored point lights** composited over 2D sprites.
- **Shadow occlusion** from box occluders (hard shadows; moving lights sweep shadows correctly).
- **Culling**:
  - light culling by camera-visible world bounds (offscreen lights skipped before baking),
  - occluder culling by camera bounds and per-light world AABB,
  - pixel loop restricted to each light's screen-space bounding box (no full-canvas light loops).
- **Diagnostics** (`Lighting2DStats`) proving culling/shadow work.
- **Demo** `--demo=lighting` upgraded to use the engine lighting renderer, with occluder crates,
  orbiting lights, cursor light, HUD and periodic culling/shadow stats.
- No new packages or module edges; all rendering API changes stay behind `Engine.Graphics` /
  `Engine.Rendering` / `Engine.Graphics.OpenGL` boundaries.

## 2. Architecture decision (summary)

Compared alternatives:

1. **FBO/stencil shadow-volume GPU pipeline** — best long-term quality but requires new
   `IRenderTarget`/stencil contracts, window stencil buffers, multiple shader/state passes and large
   test surface. Deferred to a later GPU lighting phase.
2. **Bookkeeping-only additive overlay (ADR-023)** — cheap but no true occlusion/culling.
3. **Chosen: CPU-baked low-resolution lightmap + Multiply composite**.
   - `Lighting2DRenderer` bakes an RGBA lightmap for the camera's visible world rectangle
     (default max dimension 256, bilinear upscaled) from ambient + visible lights, with hard shadow
     rays against occluder box edges.
   - Uploads it to a cached texture and draws a world-space quad with `BlendMode.Multiply`
     (`DstColor, Zero`) over the already-rendered sprites, then restores `Alpha`.
   - Deterministic CPU math is unit-testable without a GPU context; zero new GPU state APIs beyond one
     blend mode; the pipeline is replaceable by an FBO/shader path later without changing components
     or demo code.

## 3. API and modules

### 3.1 `Engine.Graphics`
- `BlendMode` gains `Multiply`; `OpenGLGraphicsDevice.SetBlendMode` maps it to
  `glBlendFunc(DstColor, Zero)` (source RGB * destination RGB).

### 3.2 `Engine.Rendering` (components + renderer)
- `PointLight2D : Component`: `Color` (default warm white), `Radius > 0`, `Intensity >= 0`,
  `Enabled` (default true), `CastShadows` (default true). Position comes from the owning
  `Entity.Transform.WorldMatrix` origin.
- `BoxOccluder2D : Component`: `Size` (positive finite), `Offset` (finite, local); world corners come
  from the owning transform (rotation/scale supported); 4 edge segments cast hard shadows.
- `Lighting2DStats` readonly record struct: visible/culled light counts, visible/culled occluder
  counts, shadow ray/segment test count, lightmap dimensions.
- `Lighting2DRenderer : IDisposable` (device + optional `MaxLightmapDimension`, default 256, capped
  1024): `AmbientColor`, `Stats`, `Render(Renderer2D renderer, Scene scene, Camera2D camera,
  float aspectRatio)` (called inside active world pass after sprites), `GetLightmapPixel(x, y)` for
  diagnostics/tests; owns the lightmap texture, reallocates on aspect/resolution change, restores
  `BlendMode.Alpha` after the composite.

### 3.3 Baking algorithm
1. Resolve camera `WorldBounds2D` for aspect; choose lightmap size preserving aspect with
   `max(width, height) <= MaxLightmapDimension`.
2. Fill float RGB accumulator with ambient RGB.
3. Collect visible lights (`Enabled`, AABB intersects camera bounds; offscreen → culled count) with
   world position = transform origin. Collect visible occluders (world AABB intersects camera bounds;
   offscreen → culled count).
4. For each visible light:
   - Compute world AABB and clip to camera pixel rectangle; per-light cull occluders whose world AABB
     does not intersect the light AABB; build candidate segment list.
   - For each pixel in that rectangle: skip outside light radius; smooth falloff
     `t = 1 - d/r; f = t*t*(3-2t)`; if `CastShadows` and candidate segments exist, first test the
     ray against the occluder AABB (slab test) and only then test the four edges (2D cross-product
     intersection, counting actual edge tests) and skip if blocked; accumulate
     `light.Color * Intensity * f`.
5. Clamp accumulator to [0,1], write RGBA8 lightmap pixels (row 0 = world top), update texture region;
   draw world quad with `BlendMode.Multiply`.

### 3.4 Demo `--demo=lighting`
- Ambient dark-blue lightmap composite; floor checker + crates/orbs as before; crates (and several
  orbs/pillars) get `BoxOccluder2D` so lights cast moving hard shadows.
- 3 orbiting `PointLight2D` entities (warm/cyan/magenta) + cursor-following `PointLight2D`; HUD shows
  controls + live culling/lightmap stats; periodic log every 30 frames with light/occluder counts,
  culled counts and shadow ray tests.
- Remove the old manual additive overlay code from the demo (ADR-023 preview remains valid history).

## 4. Tests

`Tests/Engine.Rendering.Tests`:
- `Lighting2DRenderer_CullsOffscreenLightsAndOccluders`: visible/culled counts, lightmap size bounds,
  composite uses Multiply then restores Alpha.
- `Lighting2DRenderer_CastsShadowBehindOccluder`: sample lightmap behind occluder vs lit side; shadow
  pixel near ambient, lit pixel brighter; disabling `CastShadows` brightens the shadow pixel.
- `Lighting2DRenderer_RespectsLightRadiusAndAmbient`: outside radius stays ambient; ambient color
  affects unlit pixels.
- `Lighting2DRenderer_Resize...` or validation test for aspect-size changes/reallocation and argument
  validation.
- `Renderer2DTests.SetBlendMode_...` extended/reused for `Multiply`.
- Component validation tests (`PointLight2D`, `BoxOccluder2D`).

## 5. Verification (macOS, .NET SDK 10.0.405)

- `dotnet build`: 0 warnings; `dotnet test`: **358 passed** (Rendering 61 incl. 4 new lighting tests;
  architecture dependency rules pass).
- `dotnet format` whitespace/style/analyzers: pass.
- All 9 Sandbox demos smoke (`--exit-after-frames=60`/`90`) exit 0.
- `--demo=lighting --exit-after-frames=90` log:
  `lights=4 (culled=0), occluders=11 (culled=0), shadowRayTests≈110k–137k, lightmap=256x154,
  avgFrame≈11 ms` (AABB slab prefilter cut edge tests from ~700k to ~110k).
- macOS screenshot verified: colored warm/cyan/magenta light pools, hard shadow wedges cast behind
  crates/pillars/orbs, dark-blue ambient unlit areas, cursor light, HUD text; deterministic unit tests
  verify offscreen light/occluder culling counts and shadow on/off pixels.

## 6. Limitations / Future Work

- CPU bake at low resolution: soft/blocky edges mitigated by bilinear filter; no normal maps,
  specular highlights, colored shadows or soft penumbra; hard shadows only; pixel accumulation cost
  scales with light screen coverage (acceptable at 256 lightmap and small light count).
- Occluders are convex transformed boxes (4 segments), not arbitrary polygons.
- `BlendMode.Multiply` multiplies into the main framebuffer; a future `RenderTarget2D` FBO + shader
  lighting pass can replace this while keeping `PointLight2D`/`BoxOccluder2D`/stats API stable.
