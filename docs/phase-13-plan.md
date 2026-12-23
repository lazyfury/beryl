# Phase 13 Plan — 3D Rendering Polish and OBJ Model Import

**Status: Implemented** — automated tests, all seven demo smoke runs and visual model-demo
screenshot verified; owner acceptance pending.

Phase 13 follows Phase 12 (procedural prototype/graybox assets). It closes the concrete 3D rendering
gaps left by Phase 11/12 and adds the first imported-model path. Decisions are recorded in
[ADR-018](architecture/decisions/ADR-018-3d-polish-and-model-import.md).

## 1. Goals

### 13A — 3D rendering quality and materials

- Window MSAA option (`WindowOptions.SampleCount`, default 4; 1/2/4/8) + OpenGL `GL_MULTISAMPLE`.
- Face culling: backend state (`EnableCulling`/`SetCullFace`), `CullMode` on `MeshRenderer` and
  `Renderer3D.DrawMesh`; 2D passes keep culling off.
- Alpha cutout: `MeshRenderer.AlphaCutoff` (0 disables) + shader `discard` on texture alpha below
  cutoff, so transparent PNGs/marker textures do not blend as full quads.
- Texture UV tiling/offset: `MeshRenderer.TextureTiling`/`TextureOffset` + shader uniforms;
  `TextureLoader` optional wrap mode; existing 4-arg `DrawMesh` stays compatible.
- Keep existing 2D demos unchanged; update `--demo=3d` implicitly via shared Renderer3D defaults.

### 13B — OBJ model import (`Engine.Models`)

- New `Engine.Models` module: `MeshAsset` (owns `Mesh` + bounds), `ObjMeshLoader`
  (`IAssetLoader<MeshAsset>`; OBJ `v`/`vt`/`vn`/`f`, fan triangulation, negative relative indices,
  generated flat normals, source/line diagnostics, 16-bit limit checks).
- Register loader in Sandbox composition root; sample asset `Assets/Models/crate.obj` with UVs and
  outward normals.
- `--demo=model`: OBJ crate via `AssetManager`, Repeat-wrapped tiled procedural ground
  (`TextureTiling`), alpha-cutout marker plane (`AlphaCutoff=0.5`, `CullMode=None`), UI HUD.
- No new NuGet packages. `Engine.Assets` stays Rendering-free; `Engine.Rendering` stays asset-free.

## 2. Waves

| Wave | Content | Status |
| --- | --- | --- |
| 1 | Graphics/Platform contracts: `CullFaceMode`, culling + `SetUniform(Vector2)`, MSAA window option/GL enable, `TextureLoader` wrap | Done |
| 2 | Rendering 3D: `CullMode`, `MeshRenderer` material properties, `Renderer3D` overload/shader/culling state, `Renderer2D` culling off | Done |
| 3 | `Engine.Models`: `MeshAsset`, `ObjMeshLoader`, sample `Assets/Models/crate.obj`, tests | Done |
| 4 | Sandbox `--demo=model`, loader registration, asset copy | Done |
| 5 | QA/docs: build 0 warnings, full tests, seven smoke runs, screenshot, ADR-018/README/AGENTS/deps/demos | Done |

## 3. Verification

Automated (macOS, .NET SDK 10.0.405):

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 289 passed, 0 failed (Core 11, Mathematics 4, Scene 24, Rendering 42, Assets 39,
  Input 12, Animation 33, Physics 28, Audio 20, Text 19, UI 18, Procedural 21, Models 18).
- Sandbox smoke runs `--exit-after-frames=60` for all seven demos (`showcase`, `physics`, `stress`,
  `ui`, `3d`, `graybox`, `model`): all exit 0; window log shows `msaa=4x`; model demo logs
  `crate asset '24 verts / 36 indices'` and ordered teardown.
- Visual check (macOS window screenshot of `--demo=model`): tiled UvGrid ground (Repeat + 2×2
  tiling), textured OBJ crate (24 verts/36 indices, spinning), circular alpha-cutout marker with
  discarded transparent corners, smooth MSAA edges, UI HUD; no whole-quad transparency artifact.
- Dependency audit: `Engine.Models` references only Assets/Graphics/Mathematics/Rendering; no
  packages/backends; `Engine.Assets` still has no Rendering reference.

Manual checks pending: owner acceptance of `--demo=model` / Phase 13; Windows/Linux runtime remains
unverified.

## 4. Known Limitations

- No depth-sorted transparency or blend-mode toggle; only alpha cutout.
- OBJ geometry only: ignores materials/MTL/groups/smoothing; missing normals become flat face
  normals; UVs passed through unchanged; 16-bit vertex limit (≤65535).
- No glTF/Assimp import yet; future model formats should prefer a mature wrapped library.
- MSAA requested via window creation only (driver may clamp); no runtime toggle/post-process AA.
