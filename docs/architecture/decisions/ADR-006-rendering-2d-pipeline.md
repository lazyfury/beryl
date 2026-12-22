# ADR-006: 2D Rendering Pipeline and Graphics Resource Contracts

- **Status:** Proposed (Phase 2B design baseline — owner approval requested before implementation)
- **Date:** 2026-12-23

## Context

Milestone 1 delivered the graphics device abstraction (`IGraphicsDevice`: initialize, clear, present)
with an OpenGL 3.3 Core backend. Phase 2B must add actual drawing: GPU resources (shaders, buffers,
textures) behind `Engine.Graphics` contracts and a 2D renderer (`Renderer2D` / `SpriteBatch`) in
`Engine.Rendering`, while preserving the clean path to 3D and never leaking OpenGL or Silk.NET types.

## Problem

What resource contracts, ownership rules, rendering pipeline and mathematical conventions should
Phase 2B use so that the 2D renderer is simple, testable and does not block a future 3D path?

## Considered alternatives

1. **Per-sprite immediate draw calls vs batched quads** — per-sprite calls are simple but slow and
   teach poor GPU usage; a `SpriteBatch` that batches textured quads into one dynamic vertex/index
   buffer is the standard incremental step and still readable.
2. **Resources created by a separate factory vs by `IGraphicsDevice`** — a separate factory adds an
   abstraction with only one backend today; extending the device/backend with creation methods keeps
   the API small. A later split is possible without changing game-facing code.
3. **Rendering reads Scene directly vs render data contracts** — `Engine.Rendering` referencing
   `Engine.Scene` and reading transforms/components allows a simple `RenderSystem`; keeping draw
   items/cameras as rendering-layer data contracts keeps Scene backend- and rendering-agnostic.
4. **Texture loading dependency** — decoding PNG/JPEG requires either a third-party decoder (e.g.
   StbImageSharp), a custom decoder, or deferring file textures (raw pixel upload / solid-color
   quads first). AGENTS §1 forbids new third-party packages without justification and approval.

## Decision (proposed)

1. **Graphics resource contracts in `Engine.Graphics`** (no GL/Silk types, no raw handles):
   - `IShader`, `IBuffer` (vertex/index), `ITexture`, and a vertex-layout/VAO concept as needed;
   - CPU-side description structs/records (`ShaderDescription`, `BufferDescription`,
     `TextureDescription`, …) carry source/stage/size/format data;
   - resources are created by `IGraphicsDevice` (e.g. `CreateShader`, `CreateBuffer`, `CreateTexture`)
     and are `IDisposable`; the caller/renderer owns them, operations must run on the context-owning
     thread, and they are disposed before `IGraphicsDevice.Dispose()`;
   - OpenGL implementations live only in `Engine.Graphics.OpenGL`; shader compile/link failures and
     framebuffer/state errors throw `GraphicsException` with diagnostics.
2. **2D rendering path in `Engine.Rendering`**:
   - `Camera2D` (position, orthographic half-extents/zoom) exposes view/projection matrices;
   - `Renderer2D` owns a `SpriteBatch` that accumulates quad vertices (position, color, UV) and flushes
     them in as few draw calls as possible with a default GLSL 330 Core sprite shader;
   - `Engine.Rendering` may reference `Engine.Scene` (new edge, no cycle) to extract transforms and
     sprite components; `Engine.Scene` never references Rendering/Graphics; render data contracts
     (draw items, camera) live in `Engine.Rendering` and contain no backend types;
   - `Engine.Rendering` stays independent of `Engine.Graphics.OpenGL`; it only uses
     `Engine.Graphics` contracts.
3. **Mathematical conventions for 2D**:
   - right-handed world space, +X right, +Y up, -Z forward; 2D content in the XY plane at z = 0;
   - `System.Numerics` row-vector convention: `LocalMatrix = S * R * T`,
     `WorldMatrix = Local * Parent.World`, screen-space transform is `World * View * Projection`;
   - orthographic projection via `Matrix4x4.CreateOrthographic` (depth mapped to [0, 1] per
     System.Numerics); the 2D camera sits at +Z looking down -Z toward the XY plane;
   - 2D culling is disabled (or CCW winding documented) so both face directions render predictably.
4. **Runtime/scene integration:** `Engine.Runtime` coordinates scene update and rendering phases;
   the exact ownership (runtime-hosted scene vs application-provided scene), the render hook, and the
   `Engine.Runtime → Engine.Scene` / `Engine.Rendering → Engine.Scene` edges must be finalized in the
   Phase 2B contract wave before coding. `Engine.Runtime` never references `Engine.Graphics.OpenGL`.
5. **Texture decoding is deferred and requires owner approval:** until a decoder is approved (third-party
   package such as StbImageSharp, custom loader, or deferring file textures), Milestone 2B can render
   solid-color quads and upload raw pixel data; file-based texture loading is gated on that decision.

## Consequences

- 2D renderer can be implemented incrementally (clear color → solid-color quads → textured batch)
  while keeping backend isolation and deterministic GPU resource ownership.
- `IGraphicsDevice` grows creation methods; if it becomes too broad, a resource-factory split can be
  introduced later without changing game-facing concepts.
- `Engine.Rendering → Engine.Scene` is a one-way edge; Scene remains independent and testable.
- Shader/VAO/buffer debugging remains entirely in the OpenGL backend with clear diagnostics.
- Open decisions to settle before Wave 2B implementation: texture decoder package approval, sprite
  component placement (`Engine.Rendering` vs game code), batch size/ordering policy, and runtime scene
  ownership.
