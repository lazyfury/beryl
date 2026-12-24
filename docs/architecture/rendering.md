# Rendering Architecture

This document describes how graphics are layered, how the current 2D/3D/lighting/UI renderers use the
graphics contracts, and what remains future work. Exact signatures are documented in the XML docs on
the public types and in the phase plans / ADRs.

## 1. Layer Responsibilities

```
┌───────────────────────────────────────────────────────────┐
│ Engine.Rendering (+ Engine.Text / Engine.UI / Engine.Procedural) │
│  • Render orchestration: Camera2D/Camera3D, Renderer2D/3D │
│  • 2D batching/culling/sorting/atlas regions/stats        │
│  • 3D meshes, depth pass, default lit shader              │
│  • 2D lighting: PointLight2D/occluders/Lighting2DRenderer │
│  • TextRenderer/TextLabel (Engine.Text), UISystem (Engine.UI) │
│  Depends on Engine.Graphics contracts + Engine.Scene /    │
│  Engine.Mathematics (see module-dependencies.md).         │
└───────────────────────────┬───────────────────────────────┘
                            │ Engine.Graphics contracts
┌───────────────────────────▼───────────────────────────────┐
│ Engine.Graphics (abstractions, backend-agnostic)          │
│  • Graphics device / context abstraction                  │
│  • GPU resource contracts: IShader, IBuffer, ITexture,    │
│    IVertexArray (no render-target/framebuffer contract yet)│
│  • CPU-side descriptions: TextureDescription, Buffer-     │
│    Description, VertexLayout, TextureRegion, blend/cull,  │
│    depth/scissor state                                    │
└───────────────────────────┬───────────────────────────────┘
                            │ implemented by
┌───────────────────────────▼───────────────────────────────┐
│ Engine.Graphics.OpenGL (backend)                          │
│  • OpenGL 3.3 Core implementation of the contracts        │
│  • Context-dependent resource creation/destruction        │
│  • GL state: blend modes, culling, depth test, scissor    │
│  • Shader compile/link diagnostics                        │
└───────────────────────────────────────────────────────────┘
```

Supporting pieces:

- **Engine.Platform** owns the window, creates/owns the OpenGL context, and implements the Silk.NET
  input source (`SilkInputSource`). `Engine.Graphics.OpenGL` consumes `IGraphicsContext`.
- **Engine.Runtime** drives the frame phases through `IApplication.OnRender(GameTime)`; it has no
  project reference to `Engine.Rendering`. The Sandbox application (composition root side) owns the
  renderers and submits draws.
- **Sandbox.Game** (composition root/composition side) wires the OpenGL backend into the runtime and
  demos (`showcase`, `physics`, `stress`, `ui`, `3d`, `graybox`, `model`, `atlas`, `lighting`, `snake`,
  `tetris`, `sensor`, `architecture`). `snake` and `tetris` render screen-space grid boards plus HUD
  text through `Renderer2D.BeginScreen` and `TextRenderer.DrawScreenLayout` (no new engine APIs).
  `architecture` renders an infinite-canvas module/dependency graph in world space with
  `Renderer2D`/`TextRenderer` world layouts plus screen-space HUD/detail/minimap overlays.

## 2. Rendering Rules

1. Only `Engine.Graphics.OpenGL` may call OpenGL.
2. No OpenGL handle or Silk.NET type appears in `Engine.Graphics`, `Engine.Rendering`, `Engine.Scene`
   or game code.
3. `Engine.Graphics` must not depend on a concrete backend.
4. Request OpenGL 3.3 Core Profile explicitly; write GLSL 330 Core shaders; avoid 4.x-only APIs.
5. All GPU resource operations happen on the context-owning (rendering) thread, while the context is current.
6. GPU resources are disposed before the context is destroyed.
7. Shader compile/link errors and invalid resource/state arguments must produce clear diagnostics, not
   silent failures.
8. Avoid redundant OpenGL state changes; keep CPU-side descriptions separate from GPU-side ownership.
9. 2D and 3D renderers share GPU resource infrastructure but have separate rendering paths. 2D/UI
   passes disable depth testing and culling; 3D passes enable them and restore state when ending.

## 3. Coordinate System and Conventions

- Right-handed world space: +X right, +Y up, −Z forward.
- 2D plane is XY with +Y up; `Camera2D` is orthographic (`OrthographicSize` = half visible height) and
  supports `GetVisibleWorldBounds`, `ScreenToWorld` and `WorldToScreen` in logical client pixels
  (top-left origin, +Y down).
- `Camera3D` is perspective (`FieldOfView`, `NearPlane`, `FarPlane`, position/target/up).
- Transform math is 3D from the beginning (`Vector3` position/scale, `Quaternion` rotation).
- Matrices use `System.Numerics.Matrix4x4` (row-vector convention on the CPU).
- **Matrix upload convention:** `IShader.SetUniform(string, Matrix4x4)` uploads the matrix as stored;
  shaders multiply it column-vector style (`uViewProjection * vec4(pos, 1.0)`), equivalent to CPU
  row-vector composition `v * View * Projection` (ADR-006).
- Depth range is [0, 1]; 3D passes use 16-bit indices (`DrawIndexed`) and CCW front-facing triangles
  with back-face culling by default. 2D passes draw on the XY plane with depth testing disabled.

## 4. Milestone 1 Rendering Scope (Completed Baseline)

In scope (all implemented and accepted):

- Create the OpenGL 3.3 Core context through the platform/window integration.
- Initialize the graphics backend against the active context and expose the graphics device.
- Clear the framebuffer to a configurable color each frame and present (swap buffers).
- Deterministic disposal before context destruction.

Out of scope for Milestone 1 (now implemented in later phases where noted):

- `Renderer2D` batched/shader-based drawing (Phase 2B/14), scene integration and cameras (Phase 2/11),
  text/UI (Phase 10/15), 3D (Phase 11/13), 2D lighting (Phase 16).
- Render targets / offscreen framebuffers remain future work (frame rendering currently targets the
  default backbuffer; `BlendMode.Multiply` composites the 2D lightmap directly into it).

## 5. Current Rendering Features

- **Engine.Graphics contracts:** `IGraphicsDevice` (`Initialize`, `Clear`, `Present`,
  `FramebufferWidth/Height`, `CreateShader/Buffer/Texture/VertexArray`, `DrawIndexed`, `EnableDepthTest`,
  `EnableCulling`, `SetCullFace`, `SetBlendMode`, `SetScissor`, `ResetScissor`, `Info`, `Dispose`),
  `IShader` (int/float/Vector2/Vector3/Matrix4x4 uniforms), `IBuffer`, `ITexture` (`Bind`,
  `UpdateRegion`), `IVertexArray`. `BlendMode`: `Alpha`, `Additive`, `Multiply`. `TextureFormat`:
  `Rgba8`; `TextureFilter`: `Nearest`/`Linear`; `TextureWrap`: `ClampToEdge`/`Repeat`.
- **OpenGL backend:** GLSL 330 core shaders with compile/link diagnostics via `GraphicsException`,
  16-bit indexed triangle draws, blend-mode mapping (`Alpha`, `Additive` `SrcAlpha/One`, `Multiply`
  `DstColor/Zero`), face culling/depth toggle, scissor with top-left pixel origin, texture filtering/
  wrapping and region updates, optional MSAA backbuffer (`WindowOptions.SampleCount`, default 4).
- **Renderer2D:** dynamic vertex/static index batching (up to 4096 quads per batch), flush on texture
  change/capacity/`SetBlendMode`/`End`, shared 1×1 white fallback texture, region UVs (`TextureRegion`)
  with `FlipX`/`FlipY`, world-space culling by camera bounds, `DrawSprites(Scene)` stable
  `SpriteRenderer.SortingOrder` ordering, `BeginScreen` for UI/screen-space logical-pixel passes,
  `SetBlendMode` (flushes and resets to `Alpha` on `Begin`/`End`), `DrawTriangle` solid-color
  world/screen triangles (batched as degenerate-quad slots), `Renderer2DStats` (quad/slot count, draw
  calls, largest batch, culled quad count, texture switch count).
- **Renderer3D:** depth-tested 3D pass with a default GLSL 330 core lit shader (directional light +
  ambient, textured/colored meshes), CPU-computed inverse-transpose normal matrix, per-material
  `AlphaCutoff`, `TextureTiling`/`TextureOffset`, `CullMode` and cached material/texture state;
  `Mesh` (16-bit indices, `MeshVertex` position/normal/color/UV, primitives cube/plane/dice),
  `MeshRenderer`, `Renderer3DStats` (draw calls, triangles).
- **2D lighting (`Engine.Rendering` + `Engine.Mathematics`):** `PointLight2D`, `BoxOccluder2D`,
  editable `PolygonOccluder2D` over immutable `Polygon2D`, `Lighting2DStats`, and
  `Lighting2DRenderer` — CPU-baked aspect-preserving lightmap (default max 256px, cap 1024) with
  ambient + smooth radial lights, hard box/polygon shadows, camera bounds light culling,
  occluder relevance against camera bounds or visible shadow-casting light AABBs, per-light pixel
  AABB loops, `BlendMode.Multiply` composite and Alpha restore.
- **Gameplay visibility (`Engine.Rendering`, CPU-only):** `Visibility2D.TryRaycast`/`HasLineOfSight`,
  reusable `VisibilityQuery.Rebuild` snapshot for batched raycasts plus `ComputeVisibilityPolygon`
  (visibility polygon boundary points with occluder shadows), `VisibilityTarget2D`
  (circle/box/polygon sample points), `VisibilitySensor2D` (radius, direction, FOV up to 360°,
  optional line-of-sight) and `VisibilitySensorSystem` (deterministic scan + `TargetEntered`/
  `TargetExited`), sharing `BoxOccluder2D`/`PolygonOccluder2D` geometry without a graphics context;
  see `docs/sensor-visibility.md`. The `sensor` demo fills the visibility polygon via
  `Renderer2D.DrawTriangle` over a dark range base so occluded areas appear as crisp polygon shadow
  wedges and outlines the visible boundary.
- **Text / UI / procedural:** `Engine.Text` (TrueType `FontFace`/`TrueTypeFontLoader`, `TextLayoutEngine`,
  `TextRenderer` dynamic glyph atlas + `TextLabel`); `Engine.UI` (`UIViewport`, `UIPanel`, `UILabel`,
  `UIButton` with state textures/regions, `UIImage`, `UINineSliceImage`, `UISystem` input/scissor/draw
  and `UIStats`); `Engine.Procedural` (deterministic textures/markers, prototype meshes, palette, 2D
  quad helpers); `Engine.Models` (`MeshAsset`, `ObjMeshLoader`).

## 6. Threading Model

- Single-threaded rendering.
- All GPU resource creation/destruction and all GL calls occur on the thread that owns the current
  context.
- Asynchronous uploads and multiple contexts are explicitly out of scope; any change requires an ADR
  and owner approval.

## 7. Resolved Decisions and Remaining Work

Resolved and recorded in the phase plans / ADRs (ADR-004, ADR-006, ADR-007, ADR-011, ADR-013,
ADR-016, ADR-018, ADR-019, ADR-021, ADR-023, ADR-024):

- Graphics contracts cover the device and shader/buffer/texture/VAO resources with CPU-side
  descriptions and no backend types. Asset handles/caching and `SpriteAtlas` live in `Engine.Assets`;
  `Engine.Rendering` stays asset-free.
- Depth testing/clearing, face culling, shader Vector2/Vector3 uniforms, MSAA, alpha cutoff, UV
  tiling/offset and `CullMode` are implemented (ADR-016/ADR-018).
- Screen-space pass/scissor/glyph-region updates (`BeginScreen`, `SetScissor`/`ResetScissor`,
  `ITexture.UpdateRegion`) are implemented (Phase 10); UI image/9-slice/stats APIs follow ADR-020.
- `Renderer2D` culling/sorting/flip/atlas/statistics follow ADR-019; `BlendMode.Additive` and
  `BlendMode.Multiply` follow ADR-023/ADR-024.

Still open (future phases):

- Offscreen render targets / framebuffers (`IRenderTarget` contracts, FBO/shader lighting pipeline,
  stencil buffers, soft shadows/normal maps).
- Additional texture formats/sampling state, per-material blend state beyond pass-level `BlendMode`,
  configurable MSAA/depth formats beyond the current window defaults.
- Tilemap/particle/sprite-batch scale-out and GPU-side lighting.
