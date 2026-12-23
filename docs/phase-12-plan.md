# Phase 12 Plan — Procedural Prototype & Graybox Asset Library

**Status: Implemented** — automated tests, all six demo smoke runs and visual graybox screenshot
verified; owner acceptance pending.

Phase 12 follows Phase 11 (3D rendering foundation, accepted). It adds a reusable procedural asset
library for rapid prototyping and grayboxing: generated 2D texture patterns, generated 3D meshes
(primitives/modular graybox pieces), and 2D quad-based prototype material helpers using them.

Rules from [`AGENTS.md`](../AGENTS.md) and ADRs 001–016 apply unchanged. Decisions are recorded in
[ADR-017](architecture/decisions/ADR-017-procedural-assets.md) (Accepted — owner approved, implemented).

## 1. Goals & Scope

In scope:

- **New engine module `Engine.Procedural`** (runtime library, deterministic, no new packages) that
  generates assets directly on CPU/GPU without requiring authored files:
  - **CPU texture patterns** producing `ImageData` (RGBA8):
    - `SolidColor` (white/gray/tint placeholder)
    - `Checker` (configurable cell size, two colors)
    - `Grid`/`UVGrid` (graybox grid with major/minor lines, optional axis colors)
    - `Noise` (deterministic value/fractal noise with seed, grayscale or color)
    - `Gradient` (linear/radial)
    - `PrototypeSprites` 2D markers (crosshair/pivot, arrow, circle, box outline, start/end pads)
  - **GPU texture helper**: `CreateTexture(IGraphicsDevice, ...)` → `TextureAsset`/`ITexture` via
    existing `IGraphicsDevice.CreateTexture` (caller owns/disposes; context thread).
  - **3D prototype/graybox meshes** (`Mesh` via `IGraphicsDevice`):
    - `PrototypeMeshKind`: `Cube`, `Plane`, `Ramp` (wedge), `Stairs`, `Pillar` (box/column),
      `Wall`/`WallSegment`, `Frame`/`Doorway`, `Sphere` (UV sphere), `Cylinder` (capped).
    - `PrototypeMeshOptions`: size/dimensions, segment counts, color/vertex color; validated, 16-bit
      index limits enforced; deterministic geometry with outward normals/UVs.
    - Reuses `Engine.Rendering.Mesh`/`MeshVertex` (existing `CreateCube`/`CreatePlane`/`CreateDice`
      remain; new factory adds modular graybox shapes; no breaking moves).
  - **Palette/material presets**: standard graybox colors + suggested texture/mesh combinations
    (e.g., floor grid, wall checker, ramp/stair neutral gray, prototype markers).
  - **2D prototype quad helpers**: convenience factory to create `SpriteRenderer` quads/entities
    using generated textures (grid/checker/solid/marker) and `TextureRegion`s, so both 2D prototype
    scenes and 3D graybox scenes share the same generated textures/palette.
- **Sandbox demo `--demo=graybox`**:
  - 2D prototype scene (grid/checker/solid quads, markers, UI HUD labels) on the left or full scene;
  - 3D graybox scene with perspective camera, generated ground grid texture, modular ramp/stairs/
    pillars/walls/sphere/cylinder blocks placed on a small level, lit with `Renderer3D`;
  - UI HUD showing the library/controls; existing `showcase/physics/stress/ui/3d` demos unchanged.
- **Tests** (`Tests/Engine.Procedural.Tests`):
  - CPU patterns: dimensions/pixel validation, determinism with same parameters/seed, differences
    with different seeds/colors, exact colors for solid/checker/grid cells, gradient endpoints,
    invalid parameter rejection;
  - GPU texture helper with fake device: creates correct `TextureDescription` (RGBA8/filter/wrap),
    ownership/disposal, invalid device/params;
  - Mesh generators with fake device: vertex/index counts formulas, valid indices, normals unit and
    outward, UVs/bounds for each `PrototypeMeshKind`, options validation, disposal; 16-bit limit
    errors for excessive segments;
  - Prototype 2D helper: creates entities with expected `SpriteRenderer` texture/size/region/color;
  - dependency audit (Engine.Procedural refs only approved modules; no backend/package leaks).
- **Documentation**: ADR-017, phase-12 plan, module dependency updates (new module/edges/tests),
  lifecycle ownership note (generated textures/meshes owned/disposed by callers), README/AGENTS/
  overview/demos status, procedural asset catalog in `docs/procedural-assets.md` (patterns, meshes,
  palette, usage snippets).

Out of scope:

- Authored/model file formats and importers/exporters: no OBJ/glTF/FBX/PNG writer, no offline asset
  pipeline in this phase (runtime-generated assets only; optional `Tools/ProceduralAssetGen` export
  tool can be added later if committed generated files are desired — see §6);
- PBR materials, texture compression/mipmaps, normal/roughness map authoring beyond placeholders,
  UV unwrapping, LODs, collision meshes/shapes (physics colliders for graybox meshes are future);
- Rich texture synthesis (Perlin/Worley evolution beyond basic deterministic value noise), editor
  placement tools, asset database/UUID integration, animation, audio, new packages.

## 2. Proposed Architecture & Folder Structure (owner approval)

See [ADR-017](architecture/decisions/ADR-017-procedural-assets.md). Summary:

1. **Runtime library project: `Engine/Engine.Procedural/`** (new module; no new packages):
   ```
   Engine/Engine.Procedural/
     Engine.Procedural.csproj
     Textures/
       ProceduralTextureKind.cs      # SolidColor, Checker, Grid, Noise, Gradient, markers...
       ProceduralTextureOptions.cs   # size, cell size, colors, seed, line width, axis flags...
       ProceduralTextures.cs         # CreateImage(...) -> ImageData; CreateTexture(device,...) -> TextureAsset
     Meshes/
       PrototypeMeshKind.cs          # Cube, Plane, Ramp, Stairs, Pillar, Wall, Doorway, Sphere, Cylinder
       PrototypeMeshOptions.cs       # dimensions/segments/colors
       PrototypeMeshes.cs            # Create(device, kind, options) -> Mesh (+ internal MeshBuilder)
     Prototypes/
       PrototypePalette.cs           # graybox colors, standard sizes/defaults
       Prototype2D.cs                # CreateQuadEntity/configure SpriteRenderer with generated texture/region
   ```
   - `Engine.Procedural` references `Engine.Assets` (ImageData/TextureAsset), `Engine.Graphics`
     (`IGraphicsDevice`, textures), `Engine.Mathematics` (Color), `Engine.Rendering` (Mesh/MeshVertex,
     SpriteRenderer), `Engine.Scene` only if `Prototype2D` creates Entity/SpriteRenderer components
     (recommended: `Engine.Procedural → Scene` for 2D quad helpers; UI-free, backend-free).
   - Factories are stateless/deterministic; CPU image generation requires no GPU; GPU creation uses
     `IGraphicsDevice` on the context thread; returned `TextureAsset`/`Mesh` are owned by callers and
     disposed before the device. No global caches/static mutable state; same pattern/options produce
     identical pixels/vertices (seeded noise uses a fixed integer algorithm).
2. **Scene/demo placement**: generated assets are runtime content, not committed files. Sandbox adds
   `Sandbox/Sandbox.Game/Demos/GrayboxDemo.cs` (selected via `--demo=graybox`) using the library with
   `AssetManager`-free runtime creation (and optionally displays generated textures in UI/2D/3D).
   Existing `Sandbox/Sandbox.Game/Demos` structure stays.
3. **Tests**: new `Tests/Engine.Procedural.Tests/` (project references Procedural + Assets + Graphics
   + Mathematics + Rendering + Scene as needed; fake `IGraphicsDevice`/texture/mesh capture).
4. **Optional offline batch export (deferred decision)**: if committed generated files are wanted, add
   `Tools/ProceduralAssetGen/` (console) writing e.g. `Assets/Generated/Textures/*.png` and
   `Assets/Generated/Models/*.obj/json`; requires a PNG writer package or custom encoder and a model
   file/import contract. Recommendation: start runtime-only (no file formats/packages), add the export
   tool only if the owner wants generated files in `Assets/` or a content pipeline later.
5. **Module edges:** `Engine.Procedural → Engine.Assets, Engine.Graphics, Engine.Mathematics,
   Engine.Rendering, Engine.Scene`; `Sandbox.Game → Engine.Procedural`; new
   `Tests/Engine.Procedural.Tests → Engine.Procedural` (+ modules under test). No Runtime/Platform/
   OpenGL/Silk dependencies; no new packages.

## 3. Milestone 12 Waves

| Wave | Work package | Key deliverables | Status |
| --- | --- | --- | --- |
| 1 | Architecture/contracts | Finalize/approve ADR-017; create `Engine.Procedural` project/contracts; update dependency/docs | Done |
| 2 | CPU textures + palette | Implement `ProceduralTextureKind`/options/palette, deterministic `ImageData` generators (solid/checker/grid/UV grid/noise/gradient/markers) + tests | Done |
| 3 | GPU textures + meshes | `CreateTexture` helper; `PrototypeMeshKind`/options + `PrototypeMeshes.Create`/MeshBuilder (ramp/stairs/pillar/wall/doorway/sphere/cylinder), tests | Done |
| 4 | 2D prototype helpers | `Prototype2D` quad/SpriteRenderer helpers using generated textures/regions + tests | Done |
| 5 | Sandbox `--demo=graybox` + catalog | 2D prototype quads + 3D graybox modular level + HUD; `docs/procedural-assets.md` catalog/usage | Done |
| 6 | QA/docs | Build 0 warnings, full tests, dependency audit, smoke runs, visual screenshot, docs status | Done |

## 4. Acceptance Criteria

Automated:

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: all existing 248 tests plus new `Engine.Procedural.Tests` covering:
  - CPU texture patterns: dimensions/pixel length, deterministic same-input output, seed/color
    variation, exact cell/line/gradient pixels, validated invalid sizes/options; `ImageData` result
    accepted by existing `TextureDescription`;
  - GPU texture helper: fake device receives expected RGBA8/filter/wrap description; disposed caller
    ownership; invalid device throws;
  - prototype meshes: counts/indices valid/under 16-bit limit, bounds/normals/UVs per kind
    (ramp/steps/pillar/wall/doorway/sphere/cylinder), options validation, deterministic output,
    disposal releases buffers/VAO;
  - 2D prototype helper: creates SpriteRenderer entity with expected texture/region/color/size;
  - dependency/API audit: public APIs expose only engine/System.Numerics types; `Engine.Procedural`
    has only approved edges; no new packages.
- Sandbox smoke runs `--exit-after-frames=60` for all six demos (`showcase`, `physics`, `stress`,
  `ui`, `3d`, `graybox`) exit 0 with ordered teardown.

Manual (macOS first, Windows/Linux when available):

- `--demo=graybox` shows crisp generated 2D checker/grid/solid/marker quads and a 3D graybox level
  (textured ground, ramp/stairs/pillars/wall/doorway/sphere/cylinder) with lighting/depth occlusion;
  UI HUD readable; existing demos render unchanged.

## 5. Delivered (Phase 12)

- `Engine.Procedural` (`Engine/Engine.Procedural/Textures`, `Meshes`, `Prototypes`):
  - `ProceduralTextureKind`/`ProceduralTextureOptions`/`ProceduralTextures.CreateImage` and
    `CreateTexture`: SolidColor, Checker, Grid, UvGrid, seeded Noise, Gradient, MarkerCrosshair/Arrow/
    Circle/Box (RGBA8; deterministic; validated).
  - `PrototypeMeshKind`/`PrototypeMeshOptions`/`PrototypeMeshes.Create`: Cube, Plane, Ramp, Stairs,
    Pillar, Wall, Doorway, Sphere, Cylinder; internal MeshBuilder with 16-bit limits, outward normals,
    UVs, vertex colors; existing `Mesh.Create*` untouched.
  - `PrototypePalette` colors/defaults; `Prototype2D.CreateQuad`/`CreateGeneratedQuad` helpers for
    2D prototype quads via `SpriteRenderer`/`TextureRegion`.
- `Sandbox.Game`: `--demo=graybox` (2D prototype quads strip + 3D graybox modular level with generated
  UvGrid ground/checker sphere textures + UI HUD); existing demos unchanged. Marker textures are
  generated at 256×256 with 4×4 supersampled anti-aliased alpha edges (fixes jagged circle/triangle
  markers seen in the first graybox screenshot).
- `docs/procedural-assets.md` catalog/usage; tests `Tests/Engine.Procedural.Tests` (21 tests).
- No new packages or file export pipeline; runtime-only generation per approved plan.

## 6. Verification

Automated (macOS, .NET SDK 10.0.405):

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 269 passed, 0 failed (Core 11, Mathematics 4, Scene 24, Rendering 40, Assets 39,
  Input 12, Animation 33, Physics 28, Audio 20, Text 19, UI 18, Procedural 21).
- Sandbox smoke runs `--exit-after-frames=60` for all six demos (`showcase`, `physics`, `stress`,
  `ui`, `3d`, `graybox`): all exit 0; `graybox` logs 14 entities, 7 procedural textures, 9 procedural
  meshes and ordered teardown.
- Visual check (macOS window screenshot of `--demo=graybox`): 2D grid/checker/solid/circle/arrow
  prototype quads, 3D UvGrid ground plane, ramp, stairs, pillars, wall, doorway, checker-textured
  sphere, cylinder, depth/lighting and UI HUD all render; demo quad strip positioned in lower-left.
- Dependency audit: `Engine.Procedural` references only Assets/Graphics/Mathematics/Rendering/Scene;
  no backends/packages in public APIs; graph acyclic.

Manual checks pending: owner acceptance of `--demo=graybox`; Windows/Linux runtime remains unverified.

## 7. Risks and Notes

- **Runtime vs file assets:** generated assets live only in memory; no persistence/import/export.
  If generated PNG/OBJ files are required, the optional `Tools/ProceduralAssetGen` needs a PNG encoder
  (package or custom) and model format/import decision — deferred for approval.
- **Determinism:** all generators use explicit parameters/seeded integer noise, no `Random`/time;
  tests assert byte/vertex equality across repeated calls.
- **Memory/ownership:** callers own generated `TextureAsset`/`Mesh` and must dispose on the context
  thread before the device; no global asset cache in this phase (demo disposes its generated assets).
- **16-bit index limit:** high segment counts on sphere/cylinder/stairs could exceed 65535 vertices;
  options validation throws clear errors; default resolutions are modest.
- **Texture content:** patterns are placeholders (value noise/basic gradients), not full PBR maps;
  UV grid/checker alignments and axis-line colors are deterministic and documented.
- **Module edge choice:** `Engine.Procedural → Engine.Scene` is needed only for 2D quad->SpriteRenderer
  helper; if owner prefers no Scene dependency in Procedural, the helper can live in Sandbox/demo
  instead (core texture/mesh generators stay Scene-free). Confirm preference in ADR-017 review.
- **Lighting/3D dependencies:** generated textures/meshes reuse Renderer3D/material conventions (UVs,
  vertex colors); no new rendering features or shader changes in this phase.

## 8. Open Decisions for Owner Confirmation

1. Approve new module **`Engine.Procedural`** at `Engine/Engine.Procedural/` (runtime library) with
   edges `Assets/Graphics/Mathematics/Rendering/Scene` (or drop `Scene` and put 2D quad helper in
   Sandbox — see §5).
2. Confirm **runtime-only generation** (no generated files/packages) for Phase 12; optional offline
   `Tools/ProceduralAssetGen` + `Assets/Generated/` can be planned separately if batch files are needed.
3. Confirm the generated asset list/kinds (textures: solid/checker/grid/UV grid/noise/gradient/2D
   markers; meshes: cube/plane/ramp/stairs/pillar/wall/doorway/sphere/cylinder; palette + 2D quad
   helpers) and demo `--demo=graybox`.
4. Confirm no changes to existing `Mesh.CreateCube/Plane/Dice` APIs (new generators live alongside).

## 9. Change Control

- New project `Engine.Procedural` and reference edges require owner approval of ADR-017 before
  implementation; no new third-party packages in this phase.
- Existing engine APIs remain unchanged; `Mesh`/`MeshVertex`/`TextureAsset`/`ImageData`/`SpriteRenderer`
  are consumed as-is.
