# Phase 16 Plan — 2D Lighting: Lightmap, Shadows and Culling

**Status: Implemented** — lightmap, hard shadows and culling implemented and verified; `--demo=lighting`
upgraded; owner acceptance pending. Decisions recorded in
[ADR-024](architecture/decisions/ADR-024-2d-lighting-lightmap-shadows-culling.md).

## 1. Goals

Turn the additive-overlay lighting preview into a reusable engine-level 2D lighting path with:

- **Ambient + colored point lights** composited over 2D sprites.
- **Shadow occlusion** from box occluders and editable polygon occluders (hard shadows; moving/rotating
  lights and shapes sweep shadows correctly).
- **Culling**:
  - light culling by camera-visible world bounds (offscreen lights skipped before baking),
  - occluder culling by relevance (camera bounds or a visible shadow-casting light's world AABB)
    and per-light world AABB,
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
     rays against occluder box/polygon edges.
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
- `Engine.Mathematics.Polygon2D`: immutable validated polygon shape (>=3 finite points, non-zero area,
  convex/concave, ordered points close implicitly, `Points`/`Count`/`Area`/`PointSpan`/`GetEdge`).
- `PolygonOccluder2D : Component`: polygon occluder with editable local points (`Points`, `PointCount`,
  `Area`, `SetPoints`, `SetPoint`, `AddPoint`, `RemovePoint`; keeps at least 3 points and valid area);
  defaults to unit square; each polygon edge casts hard shadows and supports rotation/scale through
  the entity transform.
- `Lighting2DStats` readonly record struct: visible/culled light counts, visible/culled occluder
  counts, shadow ray/segment test count, lightmap dimensions.
- `Lighting2DRenderer : IDisposable` (constructor `(device, maxLightmapDimension = 256)`, capped
  1024; exposes `MaxLightmapDimension`): `AmbientColor`, `Stats`, `Render(Renderer2D renderer, Scene scene, Camera2D camera,
  float aspectRatio)` (called inside active world pass after sprites), `GetLightmapPixel(x, y)` for
  diagnostics/tests; owns the lightmap texture, reallocates on aspect/resolution change (creating the
  new texture before disposing the old one), restores `BlendMode.Alpha` after the composite.

### 3.3 Baking algorithm
1. Resolve camera `WorldBounds2D` for aspect; choose lightmap size preserving aspect with
   `max(width, height) <= MaxLightmapDimension`.
2. Fill float RGB accumulator with ambient RGB.
3. Collect visible lights (`Enabled`, AABB intersects camera bounds; offscreen → culled count) with
   world position = transform origin. Collect occluders from both `BoxOccluder2D` (4 corners) and
   `PolygonOccluder2D` (N points), transformed by the entity world matrix into a reused flat point
   buffer; keep occluders whose world AABB intersects camera bounds or a visible shadow-casting
   light's radius AABB, otherwise culled count.
4. For each visible light:
   - Compute world AABB and clip to camera pixel rectangle; per-light cull occluders whose world AABB
     does not intersect the light AABB; build candidate segment list.
   - For each pixel in that rectangle: skip outside light radius; smooth falloff
     `t = 1 - d/r; f = t*t*(3-2t)`; if `CastShadows` and candidate segments exist, first test the
     ray against the occluder AABB (slab test) and only then test each occluder edge (4 for boxes,
     N for polygons; 2D cross-product intersection, counting actual edge tests) and skip if blocked;
     accumulate `light.Color * Intensity * f`.
5. Clamp accumulator to [0,1], write RGBA8 lightmap pixels (row 0 = world top), update texture region;
   draw world quad with `BlendMode.Multiply`.

### 3.4 Demo `--demo=lighting`
- Ambient dark-blue lightmap composite; floor checker + crates/orbs as before; crates/pillars/orbs get
  `BoxOccluder2D`; two additional slowly rotating polygon occluders — a concave 7-point arrow/chevron
  rock and a regular pentagon rock — are rendered with procedural polygon textures generated from the
  same points and cast polygon-shaped moving hard shadows.
- 3 orbiting `PointLight2D` entities (warm/cyan/magenta) + cursor-following `PointLight2D`; HUD shows
  controls + culling/shadow info; periodic log every 30 frames with light/occluder counts, culled
  counts and shadow ray tests (13 occluders = 11 boxes + 2 polygons).
- Remove the old manual additive overlay code from the demo (ADR-023 preview remains valid history).

## 4. Tests

`Tests/Engine.Rendering.Tests`:
- `Render_CullsOffscreenLightsAndOccluders_AndCompositesWithMultiply`: visible/culled counts,
  lightmap size bounds, composite uses Multiply then restores Alpha.
- `Render_CastsHardShadowBehindOccluder_AndDisablingShadowsRemovesIt`: sample lightmap behind
  occluder vs lit side; shadow pixel near ambient, lit pixel brighter; disabling `CastShadows`
  brightens the shadow pixel.
- `Render_ResizesLightmapForAspectRatio_AndValidatesState`: aspect-size changes/reallocation and
  argument validation.
- `Renderer2DTests.SetBlendMode_FlushesCurrentBatch_AndResetsAfterEnd`: blend-mode flush/reset and
  `Multiply` mapping.
- Component validation tests (`Components_ValidateInputsAndDefaults`,
  `PolygonOccluder2D_EditsPointsAndValidates`).
- `Polygon2DTests` (copy/area/edges/concave/validation) and
  `Render_CastsPolygonOccluderShadow_AndCullsPolygonOccluders`.
- Review hardening tests: `Render_OffscreenLightCastsShadowFromOccluderOutsideCameraBounds`,
  `Render_ClampsOverexposedLightToWhite`, `Render_RecoversAfterLightmapTextureCreationFailure`.

## 5. Verification (macOS, .NET SDK 10.0.405)

- `dotnet build`: 0 warnings; `dotnet test`: **366 passed** (Mathematics 7 incl. 3 `Polygon2D` tests;
  Rendering 66 incl. 9 lighting tests; architecture dependency rules pass).
- Review pass fixes: occluders outside camera bounds are retained when they intersect a visible
  shadow-casting light's AABB (preserves shadows from offscreen lights overlapping the view);
  `ToByte` clamps overexposed lights before integer conversion; lightmap reallocation creates the
  new texture before disposing the old one (failure-safe); Multiply composite restores Alpha via
  `try/finally`; `Polygon2D` rejects non-finite area from extreme coordinates; `Lighting2DStats` /
  renderer docs cover polygon occluders. New tests: offscreen-light/offscreen-occluder shadow,
  overexposed clamp, reallocation failure recovery.
- `dotnet format` whitespace/style/analyzers: pass.
- All 9 Sandbox demos smoke (`--exit-after-frames=60`/`90`) exit 0.
- `--demo=lighting --exit-after-frames=90` log:
  `lights=4 (culled=0), occluders=13 (culled=0), shadowRayTests≈60k–125k, lightmap=256x154,
  avgFrame≈12–20 ms` (AABB slab prefilter keeps edge tests low).
- macOS screenshot verified: colored warm/cyan/magenta light pools, hard shadow wedges cast behind
  crates/pillars/orbs and the rotating concave arrow/pentagon polygon occluders, dark-blue ambient
  unlit areas, cursor light, HUD text; deterministic unit tests verify offscreen light/occluder
  culling counts, box and polygon shadow on/off pixels, and polygon point editing.
- Interactive mouse verification: cursor light pool and its shadow wedge follow mouse movement,
  wheel zoom changes camera scale, red window close button exits cleanly (code 0); `--demo=ui`
  button clicks update `Clicks` and toggle the world label; `--demo=physics` left clicks spawn a
  ball and box at the cursor.

## 6. Limitations / Future Work

- CPU bake at low resolution: soft/blocky edges mitigated by bilinear filter; no normal maps,
  specular highlights, colored shadows or soft penumbra; hard shadows only; pixel accumulation cost
  scales with light screen coverage (acceptable at 256 lightmap and small light count).
- Occluders support transformed convex boxes and convex/concave simple polygons (any number of
  edges); self-intersecting polygons are not rejected/validated (simple polygon assumed).
- `BlendMode.Multiply` multiplies into the main framebuffer; a future `RenderTarget2D` FBO + shader
  lighting pass can replace this while keeping `PointLight2D`/`BoxOccluder2D`/stats API stable.
