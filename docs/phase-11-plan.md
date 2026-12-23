# Phase 11 Plan — 3D Rendering Foundation

**Status: Accepted** — automated tests, all five demo smoke runs and visual 3D/dice screenshots
verified; owner confirmed acceptance.

Phase 11 follows Phase 10 (text + UI, accepted) and opens the engine's 3D extension path while keeping
the 2D pipeline intact. It adds a minimal, depth-tested 3D renderer (perspective camera, meshes,
materials/lit shader, model transforms) and a Sandbox 3D demo.

Rules from [`AGENTS.md`](../AGENTS.md) and ADRs 001–015 apply unchanged. Decisions are recorded in
[ADR-016](architecture/decisions/ADR-016-3d-rendering-foundation.md) (Accepted — owner approved,
implemented).

## 1. Scope

In scope:

- **Graphics contracts/backend additions** (additive, backend-agnostic):
  - `IGraphicsDevice.EnableDepthTest(bool enabled)` (or equivalent) enabling/disabling depth testing
    and depth writes for the current pass; OpenGL backend implements `glEnable/glDisable(GL_DEPTH_TEST)`
    with `glDepthFunc(Lequal)`.
  - `Clear(Color)` also clears the depth buffer (`glClearDepth(1)`, `glClear(Color|Depth)`), so every
    frame starts with a clean depth buffer; 2D rendering is unaffected when depth testing is disabled.
  - Window creation explicitly requests a 24-bit depth buffer (`PreferredDepthBufferBits = 24`) via
    `SilkPlatformWindow`.
  - `IShader` gains `SetUniform(string, float)` and `SetUniform(string, Vector3)` (OpenGL
    `glUniform1f`/`glUniform3f`); existing int/matrix uniforms remain. Test fakes updated.
  - `Renderer2D.Begin` / `Renderer2D.BeginScreen` defensively disable depth testing for 2D passes so
    2D/UI drawing is unaffected by prior 3D passes.
- **`Engine.Rendering` 3D additions** (no new project or package):
  - `Camera3D`: `Position` (`Vector3`, default `(0,0,5)`), `Target` (default origin), `Up` (default +Y),
    `FieldOfView` (vertical degrees, default 60), `NearPlane`/`FarPlane` (default 0.1/100), validated;
    `GetViewMatrix()` via `Matrix4x4.CreateLookAt` and `GetProjectionMatrix(aspectRatio)` via
    `Matrix4x4.CreatePerspectiveFieldOfView` (right-handed, System.Numerics row-vector convention);
    `GetViewProjectionMatrix(aspectRatio) = View * Projection`; rejects degenerate look-at, invalid
    FOV/planes/aspect.
  - `MeshVertex` (position/normal/color/texcoord interleaved; e.g., 48 bytes) and `Mesh : IDisposable`:
    owns vertex/index `IBuffer`s and an `IVertexArray` created through `IGraphicsDevice`; 16-bit indices
    (≤ 65535 vertices, matching existing `VertexArrayDescription`/`DrawIndexed`); `VertexCount`,
    `IndexCount`; static factory `Mesh.Create(IGraphicsDevice, ReadOnlySpan<MeshVertex>,
    ReadOnlySpan<ushort>)`; convenience primitives `Mesh.CreateCube(device, size)` and
    `Mesh.CreatePlane(device, width, depth)` (Y-up ground plane, correct outward normals).
  - `MeshRenderer : Component` (Engine.Rendering → Scene edge already exists): `Mesh? Mesh`,
    `ITexture? Texture` (optional; default unlit white fallback), `Color Color` (tint), `Visible`
    (default true). Transform (world matrix) positions/rotates/scales the mesh.
  - `Renderer3D : IDisposable`: creates a default GLSL 330 core lit shader and a shared 1×1 white
    texture; configurable directional light (`DirectionalLightDirection` default normalized downward/
    sideways, `DirectionalLightColor`, `AmbientColor`); `Begin(Camera3D)` enables depth test, binds
    shader and sets view-projection + light uniforms; `DrawMesh(in Matrix4x4 worldTransform, Mesh mesh,
    ITexture? texture, Color color)` sets model/texture uniforms, binds mesh VAO and draws indexed
    triangles; `End()` disables depth test; `DrawScene(Scene scene, Camera3D camera)` convenience
    iterates `MeshRenderer` components; `Renderer3DStats(DrawCalls, TriangleCount)` exposed like
    `Renderer2D.Stats`; deterministic disposal (context-current).
  - Default shader: transforms positions by `uViewProjection * uModel`, passes color/UV/world normal;
    fragment samples optional texture (white fallback), applies simple Lambert directional lighting +
    ambient (`baseColor * (ambient + lightColor * max(dot(normal, -lightDir), 0))`); no PBR/shadows/
    specular/fog.
- **Sandbox integration**:
  - `IDemo` gains `OnRender3D()` called before the 2D world pass; existing demos implement no-op.
  - New `--demo=3d`: 3D scene with perspective `Camera3D`, ground plane, spinning cubes (one colored,
    one textured using `Assets/sandbox-sprite.png` via `AssetManager`), animated rotation from elapsed
    time, optional `UISystem` HUD label overlay (`3D Rendering Demo`) to exercise 3D + UI coexistence;
    smoke mode and existing `showcase`/`physics`/`stress`/`ui` demos remain unchanged.
- **Tests**:
  - `Engine.Rendering.Tests` 3D additions: `Camera3D` defaults/validation/matrices (target→clip center,
    perspective aspect/near/far, degenerate throws); `Mesh` creation/buffers/layout/counts/dispose and
    cube/plane primitive geometry/normals; `Renderer3D` Begin/End depth-state calls, uniform setup
    (view-projection/model/light/direction/ambient/texture), draw calls/counts/stats, white fallback
    texture, scene drawing and disposal; depth-test disable in `Renderer2D` Begin/BeginScreen;
    `IShader` new uniform overloads in fakes.
  - Existing fake devices updated for `EnableDepthTest`; dependency audit confirms no new projects,
    packages or edges.
- **Documentation**: ADR-016, phase-11 plan, module-dependencies note (no new edges/packages; additive
  Graphics/Rendering APIs), lifecycle note (depth clear + 3D pass order), README/AGENTS/demos status.

Out of scope (unchanged from roadmap):

- Model asset loading (OBJ/glTF), material assets, PBR, textures per material slots, normal/specular
  maps, shadows, transparency sorting, skyboxes, multiple lights, fog, post-processing.
- Frustum culling, face culling/winding configuration, 32-bit indices (>65535 vertices), instancing,
  skeletal/skinned meshes, 3D animation, 3D physics/colliders, camera controllers/raycasting, editor
  gizmos, render targets/offscreen passes.
- New packages, new projects or reference edges; existing 2D/UI/text/audio/physics behavior changes.

## 2. Architecture (owner approved)

See [ADR-016](architecture/decisions/ADR-016-3d-rendering-foundation.md). Summary of the decisions:

1. **Renderer placement:** add `Camera3D`, `Mesh`, `MeshVertex`, `MeshRenderer`, `Renderer3D`,
   `Renderer3DStats` to the existing `Engine.Rendering` module (no new project/package), matching the
   roadmap's shared rendering infrastructure and avoiding premature module splits.
2. **Depth buffer & state:** extend `IGraphicsDevice` with `EnableDepthTest(bool)`; `Clear` clears both
   color and depth; window explicitly requests 24-bit depth. `Renderer3D` enables depth in `Begin` and
   disables it in `End`; `Renderer2D`/UI passes disable depth defensively. No per-material depth state
   or culling yet.
3. **Shader uniforms:** extend `IShader` with `SetUniform(string, float)` and `SetUniform(string,
   Vector3)` for lighting uniforms; OpenGL implementation adds `Uniform1`/`Uniform3`; existing uniforms
   unchanged.
4. **Mesh scope:** CPU-side `MeshVertex` + GPU `Mesh` using existing 16-bit indexed draw contract
   (≤ 65535 vertices); built-in cube/plane primitives for the demo/tests; no model import in Phase 11.
5. **World transforms/lighting:** `MeshRenderer` uses `Transform.WorldMatrix`; normals transformed by
   the model matrix (uniform scale/rotation; documented non-uniform scale caveat); single directional
   light + ambient + optional tinted texture in a default GLSL 330 core shader.
6. **Demo integration:** `IDemo.OnRender3D()` runs before the 2D world pass in `SandboxApplication`;
   `--demo=3d` renders spinning cubes + plane, optional UI HUD overlay; all existing demos/smoke tests
   remain.

## 3. Milestone 11 Waves

| Wave | Work package | Key deliverables | Status |
| --- | --- | --- | --- |
| 1 | Architecture/contracts | Finalize/approve ADR-016; add `EnableDepthTest`, shader float/Vector3 uniforms, depth clear/window depth options; update docs/tests fakes | Done |
| 2 | Camera3D + Mesh | Implement `Camera3D` matrices/validation, `MeshVertex`/`Mesh` (buffers/VAO/16-bit indices, cube/plane primitives), tests | Done |
| 3 | Renderer3D + shader | Implement default lit shader, `Renderer3D` begin/draw/end/draw-scene/lighting/stats/disposal, `MeshRenderer`, tests | Done |
| 4 | Sandbox 3D demo | Add `IDemo.OnRender3D`, `--demo=3d` with camera/plane/cubes/texture/rotation + optional UI overlay; keep other demos | Done |
| 5 | QA/docs | Build 0 warnings, full tests, dependency audit, smoke runs, visual 3D screenshot, docs status | Done (owner accepted) |

## 4. Acceptance Criteria

Automated:

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: existing 236 tests plus new 3D tests covering at least:
  - `Camera3D` defaults/validation and matrices: target maps to clip center, perspective aspect ratio,
    near/far depth range, invalid FOV/planes/aspect/degenerate look-at throw;
  - `Mesh` creation validates vertices/indices/device, uploads buffers/VAO/disposes resources, cube and
    plane primitive vertex/triangle counts, bounds and outward normals; dispose idempotent;
  - `Renderer3D` Begin enables depth and sets view-projection/light/ambient uniforms; DrawMesh sets
    model/texture uniforms, binds mesh VAO, issues indexed draw for index count, updates
    `Renderer3DStats`; End disables depth; DrawScene draws all visible `MeshRenderer` entities; null
    mesh skipped; white fallback texture used when texture is null; disposal releases shader/texture;
    BeginEnd/multiple-pass misuse throws like Renderer2D;
  - `Renderer2D.Begin`/`BeginScreen` disable depth test (fake device state calls), and
    `IGraphicsDevice.Clear` depth-clear contract documented/verified through fakes or backend smoke;
  - `IShader` float/Vector3 uniform fakes record values.
- Dependency/API audit: no new packages/projects/edges; public APIs expose only engine/System.Numerics
  types; OpenGL is the only backend change; existing tests/fakes updated for additive interfaces.
- Sandbox smoke runs `--exit-after-frames=60` for `showcase`, `physics`, `stress`, `ui`, `3d` all exit 0
  with ordered teardown.

Manual (macOS first, Windows/Linux when available):

- `--demo=3d` shows a ground plane and spinning cube(s) with correct perspective, depth occlusion
  (near faces hide far faces), lighting shading and texture on the textured cube; camera/orientation
  stable; UI HUD text overlays cleanly; existing demos render unchanged.

## 5. Planned Module Edges and Packages

| Edge / package | Reason | Status |
| --- | --- | --- |
| No new projects/packages/edges | `Engine.Rendering` already references `Engine.Graphics`/`Mathematics`/`Scene` | Implemented (Phase 11) |
| Additive `Engine.Graphics` APIs | `IGraphicsDevice.EnableDepthTest(bool)`, `IShader.SetUniform(string, float/Vector3)` (+ OpenGL impls); `Clear` also clears depth; window depth bits | Added (Phase 11) |
| Additive `Engine.Rendering` APIs | `Camera3D`, `Mesh`, `MeshVertex`, `MeshRenderer`, `Renderer3D`, `Renderer3DStats`; depth disabled in `Renderer2D` passes | Added (Phase 11) |
| `Sandbox.Game` demo additions | `IDemo.OnRender3D`, `--demo=3d` | Added (Phase 11) |

## 6. Delivered (Phase 11)

- `Engine.Graphics`: additive `IGraphicsDevice.EnableDepthTest(bool)`, `IShader.SetUniform(string,
  float)` / `SetUniform(string, Vector3)`; OpenGL implementations (`GL_DEPTH_TEST` + `DepthFunc(Lequal)`,
  `Uniform1`/`Uniform3`), `Clear` now clears depth (`glClearDepth(1)`), `SilkPlatformWindow` requests 24-bit
  depth buffer; test fakes updated.
- `Engine.Rendering`: `Camera3D`, `MeshVertex`/`Mesh` (16-bit indexed meshes; `CreateCube`/`CreatePlane`),
  `MeshRenderer : Component`, `Renderer3D` (default GLSL 330 core lit shader, directional light +
  ambient + tint/texture, white fallback, `DrawScene`, depth enable/disable, `Renderer3DStats`);
  `Renderer2D.Begin`/`BeginScreen` defensively disable depth testing.
- `Sandbox.Game`: `IDemo.OnRender3D`, `--demo=3d` (perspective camera, depth-tested ground plane,
  procedural rotating dice, two colored spinning cubes, UI HUD text overlay using the Phase 10 pipeline).
  Owner feedback: the original sprite texture on a 3D cube showed transparent corners (alpha blending
  without alpha cutoff); replaced by `Mesh.CreateDice` geometric pips on an opaque body.
- `Mesh.CreateDice(device, size, faceColor?, pipColor?, pipSegments, edgeBevel, bevelSegments)`:
  procedural rounded/chamfered die model (rounded-box mapping of non-uniform per-face grids: dense
  samples across rounded bands plus flat interior, producing smooth cylindrical edges/spherical
  corners with smooth bevel normals; `edgeBevel` default 0.14 (max 0.25), `bevelSegments` default 4
  rounded-band subdivisions, zero bevel gives a sharp cube; pip layout/radius scale with the flat
  face region) with opposite faces summing to 7 and 21 pip discs (polygon fans lifted slightly from
  faces, vertex-colored separately); no texture/alpha involved; tests verify
  vertex/index counts, colors, per-face pip counts, rounded bevel normals, bounds and validation.
- Tests: 12 new `Engine.Rendering.Tests` 3D/dice tests (Camera3D, Mesh primitives/dice, Renderer3D
  state/uniforms/stats/draw-scene/zero-framebuffer/disposal) plus fakes updated.

## 7. Verification

Automated (macOS, .NET SDK 10.0.405):

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 248 passed, 0 failed (Core 11, Mathematics 4, Scene 24, Rendering 40, Assets 39,
  Input 12, Animation 33, Physics 28, Audio 20, Text 19, UI 18).
- Sandbox smoke runs `--exit-after-frames=60` (`showcase`, `physics`, `stress`, `ui`, `3d`): all exit 0,
  ordered teardown; `3d` logs 4 entities ready and draws successfully.
- Visual check (macOS window screenshots of `--demo=3d`): perspective ground plane, depth-occluded
  rounded procedural red die with white opaque pips (large smooth rounded edges/corners matching the
  reference image), colored cubes shaded by Lambert directional light, and crisp UI HUD overlay text;
  earlier textured cube transparency issue confirmed fixed by geometric dice, and owner-requested
  rounded bevels are visible.
- Dependency audit: no new projects/packages/edges; OpenGL-only GL calls; public APIs expose engine/
  System.Numerics types.

Manual checks: owner confirmed acceptance of Phase 11 including the procedural dice demo; Windows/Linux
runtime remains unverified.

## 8. Risks and Notes

- **Depth buffer availability:** GLFW/Silk default context may or may not provide depth bits; explicitly
  request `PreferredDepthBufferBits = 24`. If a context has no depth buffer, 3D faces will draw in order
  and depth occlusion will fail — verify via `--demo=3d` screenshot and document.
- **Matrix/coordinate conventions:** stay right-handed, +Y up, −Z forward, `System.Numerics`
  row-vector matrices; upload matrix uniforms without transpose and use column-vector style in GLSL as
  in `Renderer2D`/ADR-006. Projection depth range [0,1] maps to OpenGL clip [-1,1] with `z=0..1` still
  inside clip; test with camera matrices and visual depth.
- **Normal transforms:** default shader uses `mat3(uModel)` for normals; non-uniform scaling can distort
  normals (documented limitation; inverse-transpose normal matrix is future work).
- **State ordering:** `Renderer3D.End` must disable depth test (and `Renderer2D`/UI defensively disable
  it) so 2D/UI passes and subsequent frames are unaffected; scissor is reset by UI passes. Missed state
  resets would cause 2D/UI artifacts — cover with fake-device state tests and smoke runs.
- **16-bit index limit:** `Mesh` is limited to ≤65535 vertices; no 32-bit index support yet (documented).
- **No culling/winding:** back faces are drawn but hidden by depth test; performance is acceptable for
  demo scale; face culling/state config is future work.
- **Lighting simplicity:** single directional light + ambient Lambert; no shadows/specular/PBR/multiple
  lights; non-lit/emissive materials are future work.
- **Interface additions:** `IGraphicsDevice.EnableDepthTest(bool)`, `IShader.SetUniform(string, float)`
  and `SetUniform(string, Vector3)` are additive but require updating external/test fakes (existing
  fakes updated); no public API breaks for game code.
- **Platform verification:** only macOS runtime is verified; Windows/Linux 3D rendering remains
  unverified.

## 9. Change Control

- Additive `Engine.Graphics` interface methods (`EnableDepthTest`, `IShader` float/Vector3 uniforms),
  depth clearing, window depth bits, and new `Engine.Rendering` 3D types require owner approval of
  ADR-016 before implementation.
- No new projects, packages or reference edges; existing 2D/UI/text/audio/physics APIs and behavior
  remain backward compatible (Renderers gain defensive depth-disable calls only).
