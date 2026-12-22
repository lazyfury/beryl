# Rendering Architecture

This document describes how graphics are layered and what Milestone 1 must deliver. Exact interface signatures are defined by the Architecture Agent before parallel implementation begins.

## 1. Layer Responsibilities

```
┌───────────────────────────────────────────────────────────┐
│ Engine.Rendering                                          │
│  • Render orchestration (what to draw, this frame)        │
│  • Camera abstractions                                    │
│  • Render queue / draw items                              │
│  • Renderer2D → SpriteBatch (after Milestone 1)           │
│  • Future Renderer3D                                      │
│  Depends only on Engine.Graphics contracts.               │
└───────────────────────────┬───────────────────────────────┘
                            │ Engine.Graphics contracts
┌───────────────────────────▼───────────────────────────────┐
│ Engine.Graphics (abstractions, backend-agnostic)         │
│  • Graphics device / context abstraction                  │
│  • GPU resource contracts (buffers, shaders, textures,    │
│    framebuffers, VAOs)                                    │
│  • Resource descriptions and handles (no raw GL types)    │
└───────────────────────────┬───────────────────────────────┘
                            │ implemented by
┌───────────────────────────▼───────────────────────────────┐
│ Engine.Graphics.OpenGL (backend)                          │
│  • OpenGL 3.3 Core implementation of the contracts        │
│  • Context-dependent resource creation/destruction        │
│  • GL state management                                    │
│  • Shader compile/link diagnostics, framebuffer checks    │
└───────────────────────────────────────────────────────────┘
```

Supporting pieces:

- **Engine.Platform** owns the window and creates/owns the OpenGL context; `Engine.Graphics.OpenGL` obtains the active context through the platform integration.
- **Engine.Runtime** coordinates when rendering happens in the frame (see `lifecycle.md`).
- **Sandbox.Game** (composition root) wires the OpenGL backend into the runtime.

## 2. Rendering Rules

1. Only `Engine.Graphics.OpenGL` may call OpenGL.
2. No OpenGL handle or Silk.NET type appears in `Engine.Graphics`, `Engine.Rendering`, `Engine.Scene` or game code.
3. `Engine.Graphics` must not depend on a concrete backend.
4. Request OpenGL 3.3 Core Profile explicitly; write GLSL 330 Core shaders; avoid 4.x-only APIs.
5. All GPU resource operations happen on the context-owning (rendering) thread, while the context is current.
6. GPU resources are disposed before the context is destroyed.
7. Shader compile/link errors and framebuffer incompleteness must produce clear diagnostics, not silent failures.
8. Avoid redundant OpenGL state changes; keep CPU-side descriptions separate from GPU-side ownership.
9. 2D and 3D renderers share GPU resource infrastructure but have separate rendering paths.

## 3. Coordinate System and Conventions

- Right-handed world space: +X right, +Y up, −Z forward.
- 2D plane is XY with +Y up.
- Transform math is 3D from the beginning (`Vector3` position/scale, `Quaternion` rotation).
- Matrices use `System.Numerics.Matrix4x4` (row-vector convention).
- Projection/view conventions (clip space mapping, depth range, winding/cull-face defaults) must be confirmed and documented before renderer implementations.

## 4. Milestone 1 Rendering Scope

In scope:

- Create the OpenGL 3.3 Core context through the platform/window integration.
- Initialize the graphics backend against the active context and expose a minimal graphics device abstraction.
- Clear the framebuffer to a configurable color each frame.
- Present (swap buffers).
- Deterministic disposal before context destruction.

Out of scope for Milestone 1:

- SpriteBatch and any textured/shader-based drawing.
- Scene integration and cameras.
- Render targets / framebuffers beyond the default backbuffer.
- 3D renderer, lighting, materials, asset loading, audio, physics, editor.

## 5. Post-Milestone-1 Roadmap

1. **2D renderer**: `Renderer2D`/`SpriteBatch` with shaders and buffers built on `Engine.Graphics` contracts.
2. **Scene integration**: `Engine.Scene` entities, components and `Transform`; rendering consumes render data through stable contracts.
3. **Backend features**: textures, framebuffers/render targets, state caching, diagnostics.
4. **3D renderer**: separate render path sharing GPU resource infrastructure.

## 6. Threading Model

- Single-threaded rendering initially.
- All GPU resource creation/destruction and all GL calls occur on the thread that owns the current context.
- Asynchronous uploads and multiple contexts are explicitly out of scope; any change requires an ADR and owner approval.

## 7. Resolved Decisions and Remaining Questions

Resolved and recorded in [`../phase-1-plan.md`](../phase-1-plan.md),
[`../phase-2-plan.md`](../phase-2-plan.md), [ADR-004](decisions/ADR-004-runtime-composition-and-loop.md)
and [ADR-006](decisions/ADR-006-rendering-2d-pipeline.md):

- **Graphics contracts** now cover the device (`Initialize`, `Clear`, `Present`, framebuffer size,
  resource creation, `DrawIndexed`) plus `IShader`, `IBuffer`, `ITexture`, `IVertexArray` with CPU-side
  descriptions and no backend types.
- **OpenGL backend** uses GLSL 330 core, compile/link diagnostics via `GraphicsException`, standard alpha
  blending enabled once at init, and 16-bit indexed triangle draws.
- **2D pipeline**: `Camera2D` (orthographic, +Z camera looking down −Z, depth in [0,1]),
  `SpriteRenderer` component in `Engine.Rendering`, `Renderer2D` batching up to 4096 quads per batch in
  deterministic insertion order (flush on texture change/capacity/End), shared 1×1 white fallback texture,
  top-left UV origin matching decoded image rows.
- **Matrix upload convention:** CPU matrices use System.Numerics row-vector composition
  (`v * View * Projection`); the combined view-projection is uploaded without transpose and the shader
  multiplies column-vector style (`uViewProjection * vec4(pos, 1.0)`), which is mathematically equivalent.
- **Hook/ownership:** `IApplication.OnRender(GameTime)` runs after clear and before present; composition
  root owns the `Scene`; renderer/app GPU resources are disposed before `IGraphicsDevice.Dispose()`.
- **Texture decoding:** StbImageSharp 2.30.16 in `Engine.Assets` (`ImageLoader` → RGBA8 `ImageData`).

Still open (future phases):

- Depth buffer handling, per-material blend state, culling/winding conventions for 3D rendering.
- Shader uniform beyond int/matrix, texture formats beyond RGBA8, render targets/framebuffers.
- Asset handles/caching/packs in `Engine.Assets`.
