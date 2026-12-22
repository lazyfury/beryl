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

## 3. Milestone 2B — 2D Rendering (Next)

Design baseline: [ADR-006](architecture/decisions/ADR-006-rendering-2d-pipeline.md) (**Proposed** —
owner approval requested before implementation).

### 3.1 Waves

| Wave | Work package | Key deliverables |
| --- | --- | --- |
| 1 | Architecture contracts | Finalize ADR-006; define `Engine.Graphics` resource contracts (`IShader`, `IBuffer`, `ITexture`, vertex layout), `IGraphicsDevice` creation methods, `Engine.Rendering` API (`Camera2D`, `Renderer2D`, `SpriteBatch`, draw-item data), runtime/scene integration contract; update docs |
| 2 | OpenGL resources | `OpenGLShader`, `OpenGLBuffer`, `OpenGLTexture`, vertex array/layout, compile/link diagnostics via `GraphicsException`, GL 3.3 Core / GLSL 330 Core only |
| 3 | Rendering | `Renderer2D` + `SpriteBatch` batched quad pipeline, orthographic camera, default sprite shader; deterministic batch/flush logic testable with a fake `IGraphicsDevice` |
| 4 | Runtime + Sandbox | Scene/runtime update + render coordination, sandbox demo (colored quads, optional raw-pixel texture), smoke mode (`--exit-after-frames`) |
| 5 | QA | Build 0 warnings, unit tests, reference audit (no GL/Silk leakage; Scene backend-neutral), visual check, docs update |

### 3.2 Open decisions requiring owner approval

1. **Texture decoding dependency** — PNG/JPEG file loading needs a decoder. Options: approve a
   third-party package (e.g. StbImageSharp), write a minimal decoder later, or defer file textures
   (solid-color quads + raw pixel upload first). No new package is added until approved.
2. **Runtime/scene ownership** — does `EngineRuntime` host a `Scene` (runtime-owned, exposed as a
   property) or accept an application-provided scene? This determines the `Engine.Runtime → Engine.Scene`
   edge and teardown order.
3. **Sprite component placement** — a `SpriteRenderer : Component` in `Engine.Rendering` (so
   `Engine.Rendering → Engine.Scene` is added) vs renderer draw calls supplied by game code. Proposal
   in ADR-006: rendering-layer sprite component referencing `Engine.Scene`.
4. **Batch policy** — maximum sprites per batch / flush triggers / draw order (insertion order, layer,
   or depth). Proposal: flush on texture change or capacity; deterministic insertion order in 2B.
5. **Render hook** — whether `IApplication` gains `OnRender`-style access or the runtime owns scene
   rendering fully. Must be documented before changing `IApplication`.

## 4. Change Control

- `Engine.Scene` public API is the Milestone 2A baseline; changes require coordination and doc updates.
- Phase 2B contract changes to `Engine.Graphics` / `IGraphicsDevice` / `Engine.Runtime` /
  `IApplication` must be recorded in ADRs and approved before implementation.
- Project references stay acyclic; any new edge updates `docs/architecture/module-dependencies.md`.
- Texture/sprite work must not leak OpenGL handles or Silk.NET types into public APIs.
