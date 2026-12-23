# ADR-018: 3D Rendering Polish and OBJ Model Import

- **Status:** Accepted (implemented in Phase 13)
- **Date:** 2026-12-23
- **Owner approval:** Approved (start Phase 13)

## Context

Phase 11 delivered the 3D rendering foundation (`Camera3D`, `Mesh`, `MeshRenderer`, `Renderer3D`)
and Phase 12 added procedural graybox content. Known limitations remained:

- Window/back-buffer MSAA was not requested; 3D silhouettes showed polygon stair-steps.
- Face culling, alpha cutout (transparent PNGs blended across an entire quad) and texture
  tiling/offset were not supported by the 3D path.
- There was no way to import real 3D model files into the asset pipeline (`Engine.Assets` only
  handled textures, audio clips and fonts).
- `TextureLoader` had no wrap-mode option, so Repeat-wrapped textures could not be loaded from disk.

## Problem

Add practical 3D rendering quality controls and a minimal, testable model import path without
breaking existing APIs or introducing backend leaks/circular dependencies.

## Considered Alternatives

1. **MSAA in the window vs post-process FXAA.** Chose window MSAA (`WindowOptions.SampleCount`,
   default 4, allowed 1/2/4/8; GL `GL_MULTISAMPLE`) because it requires no extra render-target
   pipeline and fixes geometry/silhouette aliasing directly. Post-process AA deferred.
2. **Full `Material3D` abstraction vs additive `MeshRenderer` properties.** Chose additive
   properties (`AlphaCutoff`, `TextureTiling`, `TextureOffset`, `CullMode`) plus an extra
   `Renderer3D.DrawMesh` overload; keeps existing `DrawMesh` calls and component APIs intact while
   covering the concrete gaps. A richer material/shader system remains a later phase.
3. **Model import location: `Engine.Assets` vs `Engine.Rendering` vs new `Engine.Models`.**
   `Engine.Assets` must stay rendering-free (ADR-008); `Engine.Rendering` should stay asset-cache
   free. Chose a new `Engine.Models` module owning `MeshAsset` (GPU `Mesh` + bounds) and
   `ObjMeshLoader : IAssetLoader<MeshAsset>`, referencing `Assets`, `Graphics`, `Mathematics`,
   `Rendering`; the composition root registers the loader. No existing edges change.
4. **OBJ parser: third-party library vs in-house subset parser.** Chose a deterministic in-house
   Wavefront OBJ geometry parser (`v`/`vt`/`vn`/`f`, polygon fan triangulation, negative relative
   indices, generated flat normals, diagnostics with source/line, 16-bit limit checks). OBJ geometry
   is small and well-specified; this avoids an unvetted package for the first import path. A mature
   library will be preferred when glTF/material import is added.
5. **Transparent sorting vs alpha cutoff.** Chose alpha cutoff (`discard` below threshold) for
   cutout content; full depth-sorted transparency remains out of scope because blending is globally
   enabled and no sort/material queue exists yet.

## Decision

- `Engine.Graphics`: add `CullFaceMode`, `IGraphicsDevice.EnableCulling(bool)` /
  `SetCullFace(CullFaceMode)`, and `IShader.SetUniform(string, Vector2)`; OpenGL implements GL
  culling (`GL_CULL_FACE`, CCW front faces) and enables `GL_MULTISAMPLE` at initialization.
- `Engine.Platform`: `WindowOptions.SampleCount` (default 4; validated 1/2/4/8) forwarded to
  `Silk.NET.Windowing.WindowOptions.Samples`; window log includes `msaa=4x`.
- `Engine.Rendering`: add `CullMode` (`None`/`Back`/`Front`); `MeshRenderer` gains validated
  `AlphaCutoff` (0 disables, [0,1]), `TextureTiling` (positive finite), `TextureOffset` (finite),
  `CullMode` (default Back); `Renderer3D` default shader gains `uAlphaCutoff`,
  `uTextureTiling`, `uTextureOffset` (`discard` when cutoff > 0 and `tex.a < cutoff`); `Renderer3D`
  enables culling (`Back`) in `Begin`, switches per draw, and disables culling + depth in `End`;
  `Renderer2D.Begin/BeginScreen` defensively disable culling as well. Existing 4-argument
  `DrawMesh` remains, delegating to the new overload with defaults.
- `Engine.Assets`: `TextureLoader` constructor gains optional `TextureWrap wrap = ClampToEdge`.
- New project `Engine/Engine.Models`: `MeshAsset` (owns `Mesh`, exposes vertex/index counts,
  `BoundsMin`/`BoundsMax`/`BoundsSize`, deterministic dispose) and `ObjMeshLoader` (`Load` file,
  static `Parse` for text; requires initialized device; path-based `AssetManager` caching; no new
  packages).
- New tests `Tests/Engine.Models.Tests` (18 tests) and expanded `Engine.Rendering.Tests`; Sandbox
  `--demo=model` loads `Assets/Models/crate.obj` via `AssetManager`, shows tiled Repeat ground,
  alpha-cutout marker plane and MSAA; `docs/architecture/module-dependencies.md` records the new
  edges.

## Consequences

- 3D scenes can request MSAA, enable/disable/select face culling, use Repeat-wrapped textures with
  UV tiling/offset, and render alpha-cutout cutouts without whole-quad transparency artifacts.
- Real OBJ geometry can be loaded/cached/disposed through the existing asset system; `MeshAsset`
  follows the same ownership rules as `TextureAsset`.
- New edge set: `Engine.Models → Engine.Assets, Engine.Graphics, Engine.Mathematics,
  Engine.Rendering`; `Sandbox.Game → Engine.Models`; `Tests/Engine.Models.Tests →` those modules.
  `Engine.Assets` still has no Rendering dependency; Models has no backend/Silk/Platform/Scene refs.
- Limitations: no sorted transparency/alpha blend toggle; no material groups/`mtllib`/textures from
  MTL; OBJ UVs pass through (no automatic V flip); 16-bit vertex limit (≤65535); no glTF/Assimp yet;
  MSAA cannot be toggled at runtime and may be clamped by the driver; `DefaultLitShader` remains a
  single directional + ambient light shader.
