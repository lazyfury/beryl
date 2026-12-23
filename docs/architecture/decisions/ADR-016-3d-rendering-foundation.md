# ADR-016: 3D Rendering Foundation — Camera, Meshes, Depth Buffer, and Lit Material

- **Status:** Accepted (implemented in Phase 11; owner accepted with procedural dice enhancement)
- **Date:** 2026-12-23
- **Owner approval:** Approved

## Context

The engine is 2D-first but explicitly preserves an extension path to 3D (right-handed coordinates,
+Y up, −Z forward, `System.Numerics` 3D Transform math, shared `Engine.Graphics` resource contracts).
Phases 1–10 delivered 2D rendering/UI/text/animation/physics/audio and capability demos. The next
roadmap step is a minimal 3D rendering foundation that proves the graphics contracts generalize
beyond 2D without disturbing the existing 2D/UI pipeline.

Current constraints: `IGraphicsDevice` has no depth-state control and `Clear` clears only color;
`IShader` supports only int/Matrix4x4 uniforms; `VertexArrayDescription`/`DrawIndexed` use 16-bit
indices; `Engine.Rendering` has no 3D camera/mesh/renderer; `Sandbox` demos render 2D world + UI passes.
`SilkPlatformWindow` currently uses `WindowOptions.Default` without an explicit depth-bit request.

## Problem

How should a minimal 3D renderer be added so that:
- 3D depth occlusion works alongside the existing 2D/UI renderers without state leakage,
- the public contracts remain backend-agnostic and add few APIs,
- meshes/materials/cameras are simple, testable with fake devices, and sufficient for a convincing demo,
- no new projects/packages or breaking changes are introduced?

## Considered alternatives

**A. Separate `Engine.Rendering3D` project.** Cleaner name separation, but adds a project/edges for a
small API surface; the roadmap places future Renderer3D inside `Engine.Rendering` sharing GPU
resource infrastructure. Rejected for now.

**B. Use a 3D library/framework (MonoGame/Silk.NET.Assimp/glTF loader).** Model loading is not needed
for the foundation; adding packages/native deps conflicts with minimal scope. Deferred to a future
model-import phase.

**C. Immediate/manual direct GL in Sandbox.** Violates backend isolation (only `Engine.Graphics.OpenGL`
may call GL) and bypasses engine contracts. Rejected.

**D. Minimal `Engine.Rendering` 3D additions + additive graphics state/uniform methods (chosen).**
`Camera3D`, `Mesh`/`MeshVertex`, `MeshRenderer`, `Renderer3D` with a default GLSL 330 core lit shader;
depth state via `IGraphicsDevice.EnableDepthTest(bool)`, depth clear in `Clear`, float/Vector3 uniform
setters on `IShader`; no new packages/projects; 16-bit indices and built-in cube/plane primitives.

## Decision

1. **Graphics contracts/backend (additive):**
   - `IGraphicsDevice.EnableDepthTest(bool enabled)` enables/disables depth testing/writes for the
     current pass; OpenGL implements `glEnable/glDisable(GL_DEPTH_TEST)`, `glDepthFunc(Lequal)`.
   - `IGraphicsDevice.Clear(Color)` also clears depth (`glClearDepth(1)`, `glClear(Color|Depth)`), so
     each frame starts with a clean depth buffer. `SilkPlatformWindow` explicitly requests a 24-bit
     depth buffer via `PreferredDepthBufferBits = 24`.
   - `IShader` gains `SetUniform(string, float)` and `SetUniform(string, Vector3)`; OpenGL implements
     `glUniform1f`/`glUniform3f`. Existing int/Matrix4x4 uniforms unchanged.
   - `Renderer2D.Begin` and `Renderer2D.BeginScreen` defensively disable depth testing so 2D/UI passes
     are unaffected by prior 3D passes.
2. **`Camera3D` (in `Engine.Rendering`):** `Position` (default `(0,0,5)`), `Target` (origin), `Up`
   (+Y), vertical `FieldOfView` degrees (default 60, `(0,180)`), `NearPlane` (default 0.1) and
   `FarPlane` (default 100, > near); all validated. `GetViewMatrix` uses
   `Matrix4x4.CreateLookAt`; `GetProjectionMatrix(aspect)` uses `CreatePerspectiveFieldOfView`
   (right-handed, System.Numerics row-vector convention); `GetViewProjectionMatrix(aspect) =
   View * Projection`. Degenerate look-at (position == target, collinear up) and invalid inputs throw.
3. **Meshes:** `MeshVertex` interleaved struct (position/normal/color/texcoord = 48 bytes; attribute
   locations 0–3 matching default shader) and `Mesh : IDisposable` owning vertex/index `IBuffer`s and
   `IVertexArray` created through `IGraphicsDevice`; 16-bit unsigned indices (≤65535 vertices, matching
   existing contracts). `Mesh.Create(IGraphicsDevice, ReadOnlySpan<MeshVertex>, ReadOnlySpan<ushort>)`
   plus `CreateCube(device, size)` and `CreatePlane(device, width, depth)` (Y-up, outward normals).
   `Mesh.Dispose` releases GPU resources (context-current, idempotent). A procedural
   `CreateDice(device, size, faceColor?, pipColor?, pipSegments, edgeBevel, bevelSegments)` generates
   one mesh with rounded/chamfered cube geometry (rounded-box mapping of non-uniform per-face grids:
   dense samples across rounded bands plus flat interior, producing cylindrical rounded edges and
   spherical rounded corners with smooth bevel normals; default edgeBevel 0.14, bevelSegments 4; pip
   layout/radius scale to the flat face region), opposite pips summing to 7 (+Z=1/-Z=6, +X=2/-X=5,
   +Y=3/-Y=4) and 21 geometric pip discs (small polygon fans slightly lifted from the flat faces,
   vertex-colored separately from the body) — fully opaque, no texture/alpha transparency involved.
   The `--demo=3d` dice uses a red body with white pips to match the reference rounded-dice look.
4. **`MeshRenderer : Component`:** `Mesh` (`Mesh?`), optional `Texture` (`ITexture?`, null uses shared
   white texture), `Color` tint (default white), `Visible` (default true). Transform world matrix
   positions/rotates/scales the mesh.
5. **`Renderer3D : IDisposable`:** owns default GLSL 330 core lit shader and shared 1×1 white texture;
   configurable directional light (`DirectionalLightDirection` default normalized `(-0.5,-1,-0.3)`,
   `DirectionalLightColor` default white, `AmbientColor` default `(0.25,0.25,0.30)`). `Begin(Camera3D)`
   validates/passes, enables depth test, binds shader and sets view-projection and lighting/tint
   uniforms; `DrawMesh(in Matrix4x4 worldTransform, Mesh mesh, ITexture? texture, Color color)` sets
   `uModel`, binds mesh VAO, binds texture or white fallback, issues indexed draw; `End()` disables depth
   test and ends the pass; `DrawScene(Scene, Camera3D)` draws visible `MeshRenderer` entities in scene
   order; `Renderer3DStats(DrawCalls, TriangleCount)` finalized in `End()` (like Renderer2D.Stats).
   Vertex shader maps `uViewProjection * uModel * position`, transforms normal by model matrix and
   normalizes; fragment shader computes `baseColor * (ambient + lightColor * max(dot(normal,
   -lightDir), 0))` with optional texture. Doubles as reference for texture/color/lighting.
6. **Demo integration:** `IDemo.OnRender3D()` runs before the 2D world pass; `--demo=3d` renders a
   perspective scene (ground plane + spinning cubes, one textured) and optionally an existing UI HUD
   label overlay. Existing demos and smoke runs remain unchanged.
7. **Scope boundaries:** no model import/OBJ/glTF, PBR/shadows/specular, culling/winding config,
   32-bit indices, frustum culling, 3D physics/animation/audio, camera controllers, render targets, or
   editor gizmos; no new packages/projects/edges. Non-uniform scale normal distortion is documented.

## Consequences

- The engine gains a working, testable 3D rendering path (perspective camera, depth occlusion, simple
  lighting/texturing) using existing GPU resource infrastructure; 2D/UI/text pipelines remain intact.
- Public additions are small and backend-agnostic; `Engine.Graphics.OpenGL` remains the only GL caller;
  test fakes need the new interface members (updated in this phase).
- Depth state introduces ordering responsibilities: 3D enables depth in `Begin`/disables in `End`,
  Renderer2D disables defensively, and `Clear` always clears depth; missed resets could affect 2D/UI
  (covered by tests and demo smoke/visual checks).
- Limitations: 16-bit indices, single directional light, no culling/shadows/model loading; future 3D
  phases can extend materials/meshes/import without changing the foundation's contracts. Textures with
  transparent pixels (e.g., sprite PNGs) are alpha-blended in 3D (no alpha cutoff/discard yet) and can
  appear see-through on faces; the dice primitive avoids this by using opaque geometry/vertex colors.
- Window depth buffer availability must be verified on macOS at least; Windows/Linux runtime remains
  unverified.
