# ADR-017: Procedural Prototype and Graybox Asset Library

- **Status:** Accepted (implemented in Phase 12)
- **Date:** 2026-12-23
- **Owner approval:** Approved

## Context

The engine now supports 2D rendering/UI/text/physics/audio and a 3D rendering foundation
(`Camera3D`, `Mesh`/`MeshRenderer`, `Renderer3D`, procedural `CreateCube`/`CreatePlane`/`CreateDice`).
Prototyping 2D/3D scenes still requires assets (checker/grid/placeholder textures, simple graybox
meshes). Authoring those externally and building an import pipeline is premature; generating them
deterministically at runtime gives immediate graybox content for demos and game prototypes without
new packages or file formats. The owner requested a reusable batch of procedurally generated
textures/3D models plus 2D quad-based prototype/graybox materials, with a clear project/folder plan.

## Problem

Where should procedural prototype/graybox asset generation live, what should it generate, and how
should ownership/module boundaries work so it stays reusable without coupling to backends, files or
the editor?

## Considered alternatives

**A. Put generators in `Sandbox.Game`/demos only.** No engine module/dependency changes, but
prototypes/games cannot reuse the library and it remains demo-specific glue. Rejected.

**B. Add to `Engine.Assets` or `Engine.Rendering` directly.** Fewer projects, but mixes procedural
content generation with asset contracts/rendering core and enlarges already-central modules; a
dedicated `Engine.Procedural` keeps generator APIs discoverable and optional. Rejected for this scope.

**C. New `Engine.Procedural` runtime module (chosen)** referencing existing `Assets`, `Graphics`,
`Mathematics`, `Rendering` (and `Scene` for 2D quad helpers). Stateless deterministic CPU texture
generators + GPU texture helper + mesh builders using existing `Mesh`/`MeshVertex`; no new packages,
no file pipeline. Optional offline exporter (`Tools/ProceduralAssetGen` + `Assets/Generated/`) can be
added later if committed files are required.

**D. Offline asset generator tool + file import pipeline now.** Produces PNG/OBJ files, but requires
a PNG encoder package/custom writer, model format/importer design, and asset database/UUID
integration — much larger than the graybox need and conflicts with the paused asset-database
proposal. Deferred.

**E. Third-party texture/mesh procedural library.** Adds dependencies and backend types for what is
simple deterministic geometry/pixel math; user asked for a project plan and we prefer no new
packages for graybox primitives. Rejected for Phase 12.

## Decision

1. **Module placement/edges.** Create `Engine/Procedural` (`Engine/Engine.Procedural/`) referencing
   `Engine.Assets`, `Engine.Graphics`, `Engine.Mathematics`, `Engine.Rendering`, and `Engine.Scene`
   (for the 2D quad/SpriteRenderer helper; if the owner prefers a Scene-free core, that helper can
   move to Sandbox). `Sandbox.Game → Engine.Procedural`; new `Tests/Engine.Procedural.Tests`. No
   Platform/OpenGL/Silk/Runtime/UI dependencies and no new packages.
2. **Folder structure (proposed):**
   ```
   Engine/Engine.Procedural/
     Textures/  ProceduralTextureKind.cs, ProceduralTextureOptions.cs, ProceduralTextures.cs
     Meshes/    PrototypeMeshKind.cs, PrototypeMeshOptions.cs, PrototypeMeshes.cs (+ internal MeshBuilder)
     Prototypes/PrototypePalette.cs, Prototype2D.cs
   Tests/Engine.Procedural.Tests/
   Sandbox/Sandbox.Game/Demos/GrayboxDemo.cs          (--demo=graybox)
   docs/procedural-assets.md                          (catalog + usage)
   ```
3. **Procedural textures (`Engine.Procedural.Textures`).**
   - `ProceduralTextures.CreateImage(kind, options)` returns deterministic RGBA8 `ImageData` (solid,
     checker, grid/UV grid with axis colors, seeded value/fractal noise, linear/radial gradient, 2D
     prototype markers such as crosshair/pivot/arrow/circle/box outline).
   - `ProceduralTextures.CreateTexture(IGraphicsDevice, kind, options)` creates a GPU `TextureAsset`
     (RGBA8, linear/nearest filter option) via `IGraphicsDevice.CreateTexture`; caller owns/disposes;
     runs on the context-owning thread.
   - Dimensions/cell sizes/line widths/seeds/colors are validated; same inputs produce identical
     pixels (no `Random`/time/global state).
4. **Procedural/graybox meshes (`Engine.Procedural.Meshes`).**
   - `PrototypeMeshKind`: Cube, Plane (thin 2D/3D quad), Ramp (wedge), Stairs, Pillar (box/column),
     Wall/WallSegment, Doorway/Frame, Sphere (UV), Cylinder (capped).
   - `PrototypeMeshOptions`: dimensions/segments/colors; validated; 16-bit index limit errors clear;
     deterministic geometry built through an internal builder and `Mesh.Create` (existing
     `Mesh.CreateCube/CreatePlane/CreateDice` remain unchanged; no breaking moves).
   - All generated meshes have outward normals, UVs and optional vertex colors, usable with
     `MeshRenderer`/`Renderer3D` (single directional light + vertex colors).
5. **Prototype helpers/palette (`Engine.Procedural.Prototypes`).**
   - `PrototypePalette`: neutral graybox colors and standard sizes/defaults shared by 2D/3D demos.
   - `Prototype2D`: helpers creating `SpriteRenderer` quads/entities with generated textures/regions
     for 2D prototype/graybox scenes (e.g., grid platforms, checker blockers, solid placeholders,
     markers). Uses existing `Entity`/`Scene`/`SpriteRenderer`/`TextureRegion`.
6. **Ownership.** No global cache/static mutable state; caller owns generated `TextureAsset`/`Mesh`
   and disposes them on the context thread before device disposal (same rules as SPR/audio/fonts).
   Demo owns/disposes its generated assets in `Dispose`.
7. **Demo & tests.** `--demo=graybox` combines a 2D prototype quad scene and a 3D graybox modular
   level (textured ground grid, ramp, stairs, pillars, wall/doorway, sphere/cylinder) with `Renderer3D`
   + UI HUD. Unit tests use fake graphics devices for GPU/mesh helpers and pure CPU checks for image
   patterns/palette/2D helpers; determinism, validation, counts/normals/bounds, disposal, dependency
   audit, smoke/visual checks.
8. **Deferred/optional.** Offline export tool + `Assets/Generated/` (PNG/model files) and model
   importer are not part of Phase 12; they can be planned separately if committed generated files or
   file-based content are required.

## Consequences

- Prototypes and graybox demos get a reusable, deterministic, dependency-free content source usable
  from both 2D (`SpriteRenderer`/UI) and 3D (`MeshRenderer`/`Renderer3D`) code paths without external
  tools or packages.
- New module/edges and API surface are additive; existing engine behavior stays unchanged; tests can
  cover geometry/pixels without a window/GPU.
- Limitations: memory-only assets, placeholder patterns/geometry only, no persistence/import/export,
  no PBR/collision mesh generation; Scene dependency for `Prototype2D` is optional and can be moved if
  the owner prefers a pure generator module.
- Keeps Phase 8 asset database/UUID and file-based asset pipeline deferred until a real editor/
  serializer requires them.
