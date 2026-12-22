# ADR-006: 2D Rendering Pipeline and Graphics Resource Contracts

- **Status:** Accepted (implemented in Phase 2B; owner approved StbImageSharp and the recommendations in this ADR)
- **Date:** 2026-12-23

## Context

Milestone 1 delivered the graphics device abstraction (`IGraphicsDevice`: initialize, clear, present)
with an OpenGL 3.3 Core backend. Phase 2B adds actual drawing: GPU resources (shaders, buffers,
textures) behind `Engine.Graphics` contracts, a 2D renderer (`Renderer2D`) in `Engine.Rendering`,
and a minimal texture loader in `Engine.Assets`. OpenGL and Silk.NET types must never leak into
public engine APIs, and the clean path to 3D must be preserved.

## Problem

What resource contracts, ownership rules, rendering pipeline and mathematical conventions should
Phase 2B use so that the 2D renderer is simple, testable and does not block a future 3D path?

## Considered alternatives

1. **Per-sprite immediate draw calls vs batched quads** — batched quads in a dynamic vertex buffer with
   a static 16-bit index buffer and one flush per texture change/capacity boundary (chosen).
2. **Resources created by a separate factory vs by `IGraphicsDevice`** — creation methods on
   `IGraphicsDevice` (chosen) keep the public surface small; a later split into a resource factory is
   possible without changing game-facing concepts.
3. **Rendering reads Scene directly (chosen, one-way) vs pure render data contracts** —
   `Engine.Rendering` references `Engine.Scene` to read `Transform` and `SpriteRenderer` components;
   `Engine.Scene` never references Rendering/Graphics.
4. **Texture loading dependency** — owner approved introducing **StbImageSharp 2.30.16** (pinned in
   `Directory.Packages.props`), used only by `Engine.Assets`.

## Decision

### 1. Graphics resource contracts (`Engine.Graphics`)

CPU-side descriptions + disposable, backend-agnostic interfaces; no GL handles or Silk.NET types:

- `ShaderDescription(VertexSource, FragmentSource)` / `IShader`: `Bind()`, `SetUniform(string, int)`,
  `SetUniform(string, Matrix4x4)`.
- `BufferDescription(SizeInBytes, BufferUsage)` with `BufferUsage.{Static, Dynamic}` / `IBuffer`:
  `SizeInBytes`, `UpdateData(ReadOnlySpan<byte>)`.
- `VertexAttributeDescription(Location, ComponentCount, OffsetBytes)`,
  `VertexLayoutDescription(StrideBytes, Attributes)`, `VertexArrayDescription(VertexBuffer, Layout, IndexBuffer?)`
  / `IVertexArray`: `Bind()`.
- `TextureDescription { Width, Height, Pixels, Format=Rgba8, Filter=Linear, Wrap=ClampToEdge }`
  with `TextureFormat.Rgba8`, `TextureFilter.{Nearest, Linear}`, `TextureWrap.{ClampToEdge, Repeat}`
  / `ITexture`: `Width`, `Height`, `Bind(int slot)`.
- `IGraphicsDevice` additions (in addition to Phase 1 members):
  `FramebufferWidth`, `FramebufferHeight`, `CreateShader`, `CreateBuffer`, `CreateTexture`,
  `CreateVertexArray`, `DrawIndexed(int indexCount)`.
- Resources are `IDisposable`, owned by the caller (renderer/game), must be created/updated/drawn/disposed
  on the context-owning thread while the context is current, and disposed before `IGraphicsDevice.Dispose()`.
- Failures (invalid descriptions, shader compile/link errors) throw `GraphicsException` / `ArgumentException`
  with diagnostics.

### 2. OpenGL backend (`Engine.Graphics.OpenGL`)

- Only this project calls OpenGL; GLSL 330 core; no OpenGL 4.x APIs.
- `OpenGLShader`: compiles/links stages, includes info logs in `GraphicsException`, caches uniform
  locations, deletes program on dispose.
- `OpenGLBuffer`: `BufferUsage` mapped to Static/Dynamic draw; updates via `BufferSubData` through
  `GL_ARRAY_BUFFER` (not VAO state); buffers are target-agnostic until bound in a vertex array.
- `OpenGLVertexArray`: binds the vertex buffer, configures float attributes, captures the optional
  element buffer binding while the VAO is bound.
- `OpenGLTexture`: RGBA8 upload, filter/wrap parameters, `Bind(slot)` via `ActiveTexture(Texture0 + slot)`.
- `OpenGLGraphicsDevice.Initialize` enables standard alpha blending once:
  `Blend` with `SrcAlpha / OneMinusSrcAlpha` (2D-first baseline; 3D/custom blend state is future work).
- `DrawIndexed` issues `DrawElements(Triangles, 16-bit unsigned indices)` using bound state.

### 3. 2D rendering (`Engine.Rendering`)

- **`Camera2D`**: `Position` (XY world units), `OrthographicSize` (half visible height, default 10).
  View matrix translates by `(-Position.X, -Position.Y, -10)`; camera looks down −Z from +Z.
  Projection: `Matrix4x4.CreateOrthographic(2*size*aspect, 2*size, 0.1f, 100f)`
  (right-handed, System.Numerics depth range [0, 1]). `GetViewProjectionMatrix(aspect) = View * Projection`.
- **`SpriteRenderer : Component`** (in `Engine.Rendering`, adds the `Rendering → Scene` edge):
  `ITexture? Texture`, `Color Color` (default white), `Vector2 Size` (default 1×1).
  The entity's `Transform.WorldMatrix` positions/rotates/scales the quad.
- **`Renderer2D`**: `Begin(Camera2D)`, `DrawSprite(in Matrix4x4 world, Vector2 size, ITexture? texture, Color color)`,
  `End()`, `Dispose()`. Internally batches quads:
  - max `4096` quads per batch (16-bit indices, 4 vertices/quad, 36-byte vertex:
    position float3 + color float4 + uv float2);
  - flush on texture change, capacity limit, and `End()`;
  - deterministic insertion-order draw order;
  - default sprite shader (GLSL 330 core) with `uViewProjection` and `uTexture`;
  - `null` texture binds a shared 1×1 white texture (solid-color quads via vertex color);
  - quad corners are centered on the local origin, top-left UV (0,0) matches top-left-first image rows,
    corners transformed on CPU by the world matrix; the view-projection matrix is uploaded raw
    (no transpose) and the shader multiplies column-vector style (`uViewProjection * vec4(pos, 1.0)`),
    which is equivalent to the CPU row-vector composition `v * View * Projection`;
  - zero-sized framebuffer (minimized window) skips drawing for that frame without throwing;
  - renderer owns its GPU resources and disposes them while the context is current.

### 4. Runtime, Scene, and render hook

- **Scene ownership:** the composition root (`Sandbox.Game`) creates the `Scene` and passes the same
  instance to the application. `Engine.Runtime` does not reference `Engine.Scene` in Phase 2B;
  the `Runtime → Scene` edge remains deferred until scene systems require it.
- **`IApplication.OnRender(GameTime time)`** is added: called in the render phase after
  `IGraphicsDevice.Clear(RuntimeOptions.ClearColor)` and before `Present()`. Game code draws through
  engine rendering APIs only; never OpenGL directly.
- **Teardown order:** `runtime.Dispose()` → `application.Dispose()` (GPU resources while the context
  is current) → `device.Dispose()` → `window.Dispose()`, preserving lifecycle steps 8–11.

### 5. Texture loading (`Engine.Assets`)

- `ImageLoader.Load(path)` / `LoadFromMemory(byte[])` decode encoded images to `ImageData`
  (`Width`, `Height`, `RgbaPixels` RGBA8 row-major top-left origin) using StbImageSharp 2.30.16.
- Invalid or unreadable images throw `AssetLoadException`.
- Package is pinned in `Directory.Packages.props`; no other third-party package is added.
- Asset handles/caching/packs remain future Engine.Assets work.

## Consequences

- Solid-color and textured quads render through one backend-agnostic pipeline with deterministic
  batching; Milestone 2B demo (rotating textured sprite, hierarchy-orbiting quad, static colored quads)
  runs in the Sandbox.
- `Engine.Graphics` now covers device state + shaders/buffers/textures/vertex arrays, still without any
  GL/Silk types; `Engine.Rendering` stays independent of `Engine.Graphics.OpenGL`.
- `Engine.Rendering → Engine.Scene` edge added (acyclic). `Engine.Runtime` still has no Scene dependency.
- Changing `IApplication` (added `OnRender`) affects existing implementers (only Sandbox today).
- Blend state is globally enabled with standard alpha blending; per-material blend state and depth
  handling must be designed before 3D rendering.
- Single-threaded rendering/upload remains mandatory; texture file loading is synchronous.
- StbImageSharp must be restorable on all machines (pinned version); on the current dev machine the
  package was populated into the NuGet global cache manually because the NuGet HTTPS endpoint failed
  transiently from `dotnet restore` while reachable via downloads.
