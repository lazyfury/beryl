# Phase 2 Plan — Component-Based Scene and 2D Rendering

Phase 2 follows Milestone 1 (Engine Core + OpenGL window, accepted). It is split into two milestones:

- **Milestone 2A — Scene foundation** (`Engine.Scene`): Entity, Component, Transform, Scene.
- **Milestone 2B — 2D rendering** (`Engine.Graphics` resources, OpenGL resource implementations,
  `Engine.Rendering` Camera2D / Renderer2D / SpriteBatch, runtime/scene integration, sandbox demo).

Rules from [`AGENTS.md`](../AGENTS.md) and ADRs 001–006 apply unchanged.

## 1. Scope

In scope:

- Component-based entities with required `Transform` and parent-child hierarchy.
- Backend-independent GPU resource contracts (shader, buffer, texture, vertex layout) and OpenGL 3.3
  Core implementations.
- Orthographic 2D camera and batched quad rendering (`Renderer2D` / `SpriteBatch`).
- Scene/runtime integration for update + render phases (details finalized in the 2B contract wave).
- Unit tests for deterministic scene, math, batching and state bookkeeping logic.

Out of scope (unchanged from roadmap):

- 3D renderer, lighting, materials, animation, editor, physics, audio, full ECS storage, asset hot
  reload, asynchronous uploads, multiple rendering threads, Vulkan.

## 2. Milestone 2A — Scene Foundation (Done)

Delivered in `Engine/Engine.Scene` (namespace `Engine.Scene`, no project references yet, uses
`System.Numerics` directly):

| File | Contents |
| --- | --- |
| `Component.cs` | `Component` base class: `Entity? Entity`, `IsAttached`, `protected internal virtual OnAttach/OnDetach`, internal attach/detach coordinated by Entity/Scene |
| `Transform.cs` | `Transform : Component`: local position/rotation/scale, `LocalMatrix = S * R * T`, `WorldMatrix = Local * Parent.World`, single-parent hierarchy, `SetParent` with cycle/self/cross-scene/destroyed validation |
| `Entity.cs` | `Entity`: scene-local monotonic `Id`, `Name`, owning `Scene`, required `Transform`, component CRUD (`AddComponent`, `GetComponent`, `TryGetComponent`, `HasComponent`, `RemoveComponent`), destroyed guards |
| `Scene.cs` | `Scene`: plain container (`Entities`, `EntityCount`, `CreateEntity`, recursive `DestroyEntity`, `Clear`) |

Rules and invariants (see [ADR-005](architecture/decisions/ADR-005-scene-object-model.md)):

- Entity ids start at 1, never reused within a scene (including after `Clear()`).
- Multiple components of the same type are allowed; `GetComponent<T>()` returns the first match.
- `Transform` is created with the entity and cannot be added/removed; it is included in `Components`.
- Component hooks are invoked centrally on attach/detach; components never drive the game loop.
- `DestroyEntity` destroys descendants bottom-up, detaches components in reverse attachment order,
  detaches the root transform, marks the entity destroyed, and is idempotent.
- Misuse (destroyed entity mutation, foreign entity, cycles, cross-scene parenting, removing Transform)
  throws `InvalidOperationException`.
- `SetParent` preserves local transform values (no world-position-stays).

Tests: `Tests/Engine.Scene.Tests` — 24 tests covering defaults, matrix composition, world transforms,
hierarchy links, cycle/cross-scene/destroyed rejection, component lifecycle/counts, default names,
recursive destruction, reverse detach order, `Clear()` id/ownership behavior.

Verification (macOS, SDK 10.0.405): `dotnet build` 0 warnings/0 errors; `dotnet test` 39 passed
(Scene 24, Core 11, Mathematics 4).

## 3. Milestone 2B — 2D Rendering (Done)

Owner approved introducing a texture decoder and the ADR-006 recommendations; implementation complete
and committed. Final design is recorded in [ADR-006](architecture/decisions/ADR-006-rendering-2d-pipeline.md).

### 3.1 Waves

| Wave | Work package | Key deliverables |
| --- | --- | --- |
| 1 | Architecture contracts | Finalize ADR-006; define `Engine.Graphics` resource contracts (`IShader`, `IBuffer`, `ITexture`, vertex layout), `IGraphicsDevice` creation methods, `Engine.Rendering` API (`Camera2D`, `Renderer2D`, `SpriteBatch`, draw-item data), runtime/scene integration contract; update docs |
| 2 | OpenGL resources | `OpenGLShader`, `OpenGLBuffer`, `OpenGLTexture`, vertex array/layout, compile/link diagnostics via `GraphicsException`, GL 3.3 Core / GLSL 330 Core only |
| 3 | Rendering | `Renderer2D` + `SpriteBatch` batched quad pipeline, orthographic camera, default sprite shader; deterministic batch/flush logic testable with a fake `IGraphicsDevice` |
| 4 | Runtime + Sandbox | Scene/runtime update + render coordination, sandbox demo (colored quads, optional raw-pixel texture), smoke mode (`--exit-after-frames`) |
| 5 | QA | Build 0 warnings, unit tests, reference audit (no GL/Silk leakage; Scene backend-neutral), visual check, docs update |

### 3.2 Resolved decisions (owner-approved)

1. **Texture decoding dependency:** introduced **StbImageSharp 2.30.16** (pinned in `Directory.Packages.props`),
   used only by the new `Engine.Assets` project (`ImageLoader`, `ImageData`, `AssetLoadException`).
2. **Runtime/scene ownership:** the composition root owns the `Scene` and passes it to the application;
   `Engine.Runtime` does not reference `Engine.Scene` in 2B.
3. **Sprite component placement:** `SpriteRenderer : Component` lives in `Engine.Rendering`; the
   `Engine.Rendering → Engine.Scene` edge was added (acyclic, one-way).
4. **Batch policy:** max 4096 quads per batch (16-bit indices); flush on texture change, capacity, or `End()`;
   deterministic insertion-order drawing.
5. **Render hook:** `IApplication.OnRender(GameTime)` added; the runtime clears the framebuffer then
   invokes the application render hook, then presents.

### 3.3 Delivered (2B)

- `Engine.Graphics`: `IShader`, `IBuffer`, `ITexture`, `IVertexArray` + descriptions; `IGraphicsDevice`
  gained `FramebufferWidth/Height`, `CreateShader`, `CreateBuffer`, `CreateTexture`, `CreateVertexArray`,
  `DrawIndexed(int)`.
- `Engine.Graphics.OpenGL`: `OpenGLShader` (compile/link diagnostics, uniform cache),
  `OpenGLBuffer`, `OpenGLTexture`, `OpenGLVertexArray`; standard alpha blending enabled at device init;
  indexed triangle draws.
- `Engine.Rendering`: `Camera2D`, `SpriteRenderer`, `Renderer2D` (internal batching, default GLSL 330 core
  sprite shader, shared white 1×1 fallback texture), 12 rendering tests + 3 camera tests.
- `Engine.Assets`: `ImageLoader` / `ImageData` / `AssetLoadException`, 5 tests.
- `Engine.Core` / `Engine.Runtime`: `IApplication.OnRender(GameTime)`; runtime render phase clears then
  calls `OnRender` before present.
- `Sandbox.Game`: scene with rotating textured sprite, hierarchy-orbiting colored quad, static colored
  quads; assets copied to output; strict teardown order (runtime → application GPU resources → device → window).

### 3.4 Verification (macOS, SDK 10.0.405)

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 59 passed, 0 failed (Core 11, Mathematics 4, Scene 24, Rendering 15, Assets 5).
- Sandbox smoke run `--exit-after-frames=60`: exit code 0, texture loaded (64×64), scene populated with
  7 entities, ordered teardown logs.
- Dependency audit: no Silk/OpenGL types in public contracts; only `Engine.Graphics.OpenGL` calls GL;
  no forbidden reference edges.
- Visual confirmation: initially failed (only the clear color was visible). Root cause: `DrawIndexed`
  called Silk.NET's generic `DrawElements(..., ref zeroOffset)` overload, which takes the address of the
  argument and therefore passed a stack pointer as the element-buffer byte offset; every draw fetched
  out-of-bounds indices and produced no pixels. Fixed by passing a null pointer (`(void*)0`) as the
  offset and enabling `AllowUnsafeBlocks` in `Engine.Graphics.OpenGL`. Re-verified on macOS: rotating
  textured sprite, orbiting child quad and four static colored quads all render correctly.
- Not verified: Windows/Linux runtime execution.
- Note: on this dev machine `dotnet restore` could not reach the NuGet HTTPS endpoint transiently; the pinned
  StbImageSharp 2.30.16 package was populated into the local NuGet global cache from the downloaded nupkg.
  On other machines a normal `dotnet restore` fetches it.

## 4. Change Control

- `Engine.Scene` public API is the Milestone 2A baseline; changes require coordination and doc updates.
- Phase 2B contract changes to `Engine.Graphics` / `IGraphicsDevice` / `Engine.Runtime` /
  `IApplication` must be recorded in ADRs and approved before implementation.
- Project references stay acyclic; any new edge updates `docs/architecture/module-dependencies.md`.
- Texture/sprite work must not leak OpenGL handles or Silk.NET types into public APIs.
