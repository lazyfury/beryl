# Architecture Overview

Beryl is a modular, layered, 2D-first desktop game engine targeting .NET 10 with an OpenGL 3.3 Core Profile backend provided by Silk.NET.

This document is a map. Detailed rules live in:

- [`module-dependencies.md`](module-dependencies.md) — project reference graph and dependency constraints.
- [`lifecycle.md`](lifecycle.md) — startup/shutdown order, ownership and game loop phases.
- [`rendering.md`](rendering.md) — graphics abstraction, backend and rendering layers.
- [`decisions/`](decisions/) — ADRs recording why decisions were made.

## 1. Architectural Principles

1. **Silk.NET is an implementation detail.** It must never appear in the public engine API, in `Engine.Core`, `Engine.Scene` or `Engine.Rendering`.
2. **Game code never calls OpenGL.** Only `Engine.Graphics.OpenGL` contains OpenGL calls.
3. **Separate what is drawn from how it is drawn.** `Engine.Rendering` decides *what* to render through `Engine.Graphics` contracts; `Engine.Graphics.OpenGL` decides *how*.
4. **Explicit ownership.** Every resource has exactly one owner with a deterministic disposal order. GPU resources are always released while their context is still alive.
5. **Single rendering thread initially.** All context-dependent calls happen on the thread that owns the graphics context.
6. **Modular and acyclic.** Project references form a DAG verified at every integration.
7. **No premature abstraction.** Interfaces exist only at real module boundaries or where substitution/testing requires them.
8. **Working and verifiable beats speculative.** Each phase must be runnable and tested before the next begins.

## 2. Layered Model

```
┌──────────────────────────────────────────────────────────────┐
│ Game / Samples                                                │
│   Sandbox.Game  (composition root: wires abstractions to     │
│                   concrete backends, hosts the app)           │
└───────────────────────────┬──────────────────────────────────┘
                            │
┌───────────────────────────▼──────────────────────────────────┐
│ Orchestration                                                 │
│   Engine.Runtime  (init/shutdown sequence, system coordination)│
│   Engine.Rendering (render orchestration, cameras, queues)     │
└───────────────┬───────────────────────────┬──────────────────┘
                │                           │
┌───────────────▼────────────┐  ┌───────────▼──────────────────┐
│ Abstractions               │  │ Scene / content / simulation │
│   Engine.Core              │  │   Engine.Scene                │
│   Engine.Graphics          │  │   Engine.Assets              │
│   Engine.Platform          │  │   Engine.Physics             │
│   Engine.Mathematics       │  │   Engine.Audio               │
│                            │  │   Engine.Animation           │
│                            │  │   Engine.Text / Engine.UI    │
│                            │  │   Engine.Procedural / Models │
└───────────────┬────────────┘  └──────────────────────────────┘
                │ implemented by
┌───────────────▼──────────────────────────────────────────────┐
│ Backends                                                      │
│   Engine.Platform            (Silk.NET window + input)        │
│   Engine.Graphics.OpenGL     (OpenGL 3.3 Core implementation) │
└──────────────────────────────────────────────────────────────┘
```

Dependency direction is always downward (or sideways within the same layer when explicitly allowed); see [`module-dependencies.md`](module-dependencies.md).

## 3. Module Responsibilities

| Module | Responsibility | Status |
| --- | --- | --- |
| `Engine.Mathematics` | Shared math helpers built on `System.Numerics`; no engine dependencies. | Implemented (`Color`, `Polygon2D`) |
| `Engine.Core` | Application lifecycle contracts, game loop, time management, logging. | Implemented |
| `Engine.Platform` | Window/context abstractions; Silk.NET window + OpenGL context + input source (`SilkInputSource`). | Implemented (Phase 3 input source) |
| `Engine.Graphics` | Backend-independent graphics contracts: device, shaders, buffers, textures, vertex arrays, blend/cull/depth/scissor state. | Implemented (no render-target/framebuffer contract yet) |
| `Engine.Graphics.OpenGL` | OpenGL 3.3 Core implementation of graphics contracts, context-dependent resources, state. | Implemented (device + shader/buffer/texture/vertex array) |
| `Engine.Rendering` | Render orchestration, 2D/3D cameras and renderers, 2D lighting, CPU gameplay visibility sensors, stats. | Implemented (`Camera2D`/`Renderer2D`, Phase 11 `Camera3D`/`Mesh`/`Renderer3D`, Phase 16 `Lighting2DRenderer`, `Visibility2D`/`VisibilitySensorSystem`) |
| `Engine.Runtime` | Coordinates engine systems, owns runtime initialization/shutdown sequence, drives frame phases through `IApplication`. | Implemented (`EngineRuntime`; no Scene/Rendering ref) |
| `Sandbox.Game` | Composition root and 13 capability demos (including `snake`/`tetris` arcade, `sensor` stealth-visibility and `architecture` node-graph demos). | Implemented |
| `Engine.Scene` | Scene, Entity, Component, Transform hierarchy, component lifecycle events, `IsPaused`, ordered `SceneSystemScheduler`. | Implemented (Milestone 2A; scheduler/lifecycle Phase 17 Step 0) |
| `Engine.Assets` | Asset loading, paths, handles, cache, texture assets, sprite atlases, limits; lifetime. | Implemented (Phase 4 + hardening/atlas) |
| `Engine.Input` | Backend-agnostic input contracts and deterministic frame-state logic (`InputSystem`). | Implemented (Phase 3) |
| `Engine.Animation` | Sprite animation clips, animator component, animation system. | Implemented (Phase 5) |
| `Engine.Physics` | 2D rigidbodies/colliders and `PhysicsSystem` wrapping Aether.Physics2D. | Implemented (Phase 6) |
| `Engine.Audio` / `Engine.Audio.OpenAL` | Audio clips, WAV loader, device/source contracts, OpenAL backend wrapper. | Implemented (Phase 7) |
| `Engine.Text` | Font assets, text layout, glyph atlas/rendering, world-space `TextLabel`. | Implemented (Phase 10) |
| `Engine.UI` | Retained UI tree, screen-relative viewports, panels/labels/buttons, images/9-slice, input, stats. | Implemented (Phase 10 + Phase 15) |
| `Engine.Procedural` | Deterministic procedural textures, prototype/graybox meshes, 2D quad helpers. | Implemented (Phase 12) |
| `Engine.Models` | OBJ model import, `MeshAsset` GPU mesh ownership/bounds, `ObjMeshLoader`. | Implemented (Phase 13) |
| `Editor/Engine.Editor` | Scene editor. | Future |

Planned Phase 17 modules (not created yet; see [`docs/phase-17-plan.md`](../phase-17-plan.md)):
`Engine.Tilemaps` (tilemaps + Tiled JSON), `Engine.Navigation` (grid A*/BFS), `Engine.Spatial`
(candidate 2D overlap/raycast + spatial hash), `Engine.Serialization` (scene save/load + prefabs),
`Engine.Particles` (CPU particles). Render targets, tweening/scheduler, Camera2D feel, audio/input
depth and debug tooling extend existing modules first.

## 4. Key Boundaries

### 4.1 Core vs Rendering
`Engine.Core` describes application lifecycle, timing and logging. It knows nothing about graphics or rendering. `Engine.Runtime` coordinates both.

### 4.2 Graphics vs Graphics.OpenGL
`Engine.Graphics` contains only backend-agnostic contracts and CPU-side descriptions. `Engine.Graphics.OpenGL` contains the only code that calls OpenGL. No OpenGL handle (`uint` names, Silk.NET GL types) may leak into `Engine.Graphics`, `Engine.Rendering`, `Engine.Scene` or game code.

### 4.3 Rendering vs Scene
`Engine.Rendering` consumes render data (components/transforms) from `Engine.Scene` and draws through
backend-agnostic `Engine.Graphics` contracts; `Engine.Scene` stays independent of rendering/backends.
The composition root/application coordinates updates and render passes — `Engine.Runtime` has no
project reference to `Engine.Scene` or `Engine.Rendering`.

### 4.4 Platform vs Graphics
`Engine.Platform` owns the window and creates/owns the OpenGL context through the window integration. `Engine.Graphics.OpenGL` consumes the context handle exposed by Platform (via an abstraction owned by Platform/Graphics) and performs all GL work on the owning thread.

### 4.5 Composition Root
`Sandbox.Game` (and later `Engine.Editor`) is the only place allowed to reference concrete backends and wire them to abstractions. `Engine.Runtime` itself depends only on `Engine.Graphics`, not on `Engine.Graphics.OpenGL`.

## 5. Coordinate System and Math Conventions

Right-handed coordinate system:

- **Up:** +Y
- **Forward:** −Z
- **Right:** +X
- **2D plane:** XY
- **Transform:** `Vector3` position, `Quaternion` rotation, `Vector3` scale (3D mathematics from the start)
- **Matrices:** `System.Numerics.Matrix4x4` (row-vector convention; projection/view conventions must be documented before any renderer is written)

See [`rendering.md`](rendering.md) for how the conventions map onto clip space and projection.

## 6. Runtime Flow (Summary)

High-level startup and shutdown order is defined in [`lifecycle.md`](lifecycle.md). Every frame is divided into distinct phases:

1. Event processing
2. Fixed-step simulation updates (accumulator with max catch-up)
3. Variable update (elapsed time)
4. Rendering
5. Presentation (buffer swap)

Simulation correctness must never depend on rendering frame rate.

## 7. Architecture Decision Records

| ADR | Decision |
| --- | --- |
| [ADR-001](decisions/ADR-001-graphics-api.md) | OpenGL 3.3 Core Profile via Silk.NET as the graphics API and bindings |
| [ADR-002](decisions/ADR-002-component-architecture.md) | Component-based object model with a migration path to data-oriented ECS |
| [ADR-003](decisions/ADR-003-resource-ownership.md) | Single-thread context ownership and deterministic GPU resource disposal |
| [ADR-004](decisions/ADR-004-runtime-composition-and-loop.md) | Runtime composition, explicit loop, and presentation ownership |
| [ADR-005](decisions/ADR-005-scene-object-model.md) | Scene object model and Transform hierarchy |
| [ADR-006](decisions/ADR-006-rendering-2d-pipeline.md) | 2D rendering pipeline and graphics resource contracts |
| [ADR-007](decisions/ADR-007-input-abstraction.md) | Input abstraction and frame-phase integration |
| [ADR-008](decisions/ADR-008-asset-system.md) | Asset paths, cache/handles, and texture assets |
| [ADR-009](decisions/ADR-009-sprite-animation.md) | Sprite animation, texture regions, and animation system placement |
| [ADR-010](decisions/ADR-010-physics-foundations.md) | 2D physics via wrapped Aether.Physics2D backend |
| [ADR-011](decisions/ADR-011-audio-foundations.md) | Audio foundation via wrapped Silk.NET.OpenAL backend |
| [ADR-012](decisions/ADR-012-asset-database.md) | Asset database and stable asset UUID `.meta` sidecars (deferred) |
| [ADR-013](decisions/ADR-013-demo-feedback-iteration.md) | Demo feedback: physics contact events, camera screen-space helpers, renderer stats |
| [ADR-014](decisions/ADR-014-text-rendering.md) | Text rendering pipeline and world-space labels |
| [ADR-015](decisions/ADR-015-ui-system.md) | UI system: retained tree, screen-relative viewports, input and clipping |
| [ADR-016](decisions/ADR-016-3d-rendering-foundation.md) | 3D rendering foundation: camera, meshes, depth buffer, lit material |
| [ADR-017](decisions/ADR-017-procedural-assets.md) | Procedural prototype and graybox asset library |
| [ADR-018](decisions/ADR-018-3d-polish-and-model-import.md) | 3D rendering polish and OBJ model import |
| [ADR-019](decisions/ADR-019-2d-render-optimization.md) | 2D rendering optimization (incremental: culling/sorting/atlas/stats) |
| [ADR-020](decisions/ADR-020-ui-images-and-optimization.md) | UI images, textured buttons, 9-slice and UI system optimization |
| [ADR-021](decisions/ADR-021-hardening-limits-and-state.md) | Asset limits, path containment, GL state restore and exception safety |
| [ADR-022](decisions/ADR-022-performance-caches-and-dependency-ci.md) | Physics/text caches, read-only views, dependency tests and CI |
| [ADR-023](decisions/ADR-023-additive-blend-and-lighting-demo.md) | Additive blend mode and 2D lighting preview demo |
| [ADR-024](decisions/ADR-024-2d-lighting-lightmap-shadows-culling.md) | 2D lighting via CPU lightmap, hard shadows and culling |
| [ADR-025](decisions/ADR-025-2d-visibility-and-gameplay-sensors.md) | 2D gameplay visibility queries and lightweight sensors |
| [ADR-026](decisions/ADR-026-scene-system-scheduler-and-lifecycle.md) | Scene system scheduler (`SceneSystemScheduler`) and scene/component lifecycle events |

New significant decisions require a new ADR under `docs/architecture/decisions/` and owner approval before implementation.

## 8. Current Phase

Milestone 1 is **accepted**. Phase 2 is **implemented and visually accepted on macOS**:
Milestone 2A added `Engine.Scene` (Entity/Component/Transform/Scene, 24 tests); Milestone 2B added
backend-agnostic graphics resources + OpenGL implementations + `Camera2D`/`SpriteRenderer`/`Renderer2D`
+ `Engine.Assets` image loader (StbImageSharp) + `IApplication.OnRender` (see
`docs/phase-2-plan.md`, ADR-006). Build/unit tests/smoke run pass (59 tests, exit code 0 on macOS).
Phase 3 is **accepted** (input system + interactive camera; see `docs/phase-3-plan.md` and ADR-007):
`Engine.Input` contracts + `InputSystem`, `SilkInputSource` in `Engine.Platform`, runtime input advance
hook, Sandbox pan/zoom/Escape demo, 12 input tests (71 tests total). Automated checks pass (build 0
warnings, smoke run exit 0) and the owner confirmed manual interactive acceptance. Scene/Rendering/Core
were untouched. Phase 4 is **implemented** (asset paths, reference-counted cache/handles and texture
assets; see `docs/phase-4-plan.md` and ADR-008): `AssetPath`, `IAssetLoader<T>`, `AssetHandle<T>`,
`AssetManager`, `TextureAsset`, `TextureLoader`, `Engine.Assets → Engine.Graphics` edge, Sandbox
wired through the asset manager; 105 tests pass, build 0 warnings, smoke run and visual rendering
verified and owner-accepted. Asset identity remains path-based; editor-style UUIDs are deferred to the
serialization/editor phase. Phase 5 is **implemented** (sprite animation system + texture regions; see
`docs/phase-5-plan.md` and ADR-009): `TextureRegion`, `SpriteRenderer.SourceRegion`, region-aware
`Renderer2D.DrawSprite`, `Engine.Animation` (`SpriteAnimationFrame`, `SpriteAnimationClip`,
`SpriteAnimator`, `SpriteAnimationSystem`), Sandbox spritesheet demo; 143 tests pass, build 0 warnings,
run + visual animation verified and owner-accepted. Phase 6 is **implemented** (2D physics via wrapped
Aether.Physics2D 2.2.0; see `docs/phase-6-plan.md` and ADR-010): `Rigidbody2D`, `BoxCollider2D`,
`CircleCollider2D`, `PhysicsSystem`, Sandbox physics demo; 167 tests pass, build 0 warnings, smoke run
and visual physics verified and owner-accepted. Phase 7 is **implemented** (audio via wrapped
Silk.NET.OpenAL 2.23.0; see `docs/phase-7-plan.md` and ADR-011): `AudioClip`, `WavLoader`,
`IAudioDevice`/`IAudioSource`, `OpenALAudioDevice`/`OpenALAudioSource`, Sandbox Space-triggered tone;
187 tests pass, build 0 warnings, smoke run + programmatic OpenAL playback verified and owner-accepted.
Phase 8 asset-database/UUID proposal is **deferred**. Three Sandbox capability demos
(`--demo=showcase|physics|stress`) were added under `Sandbox/Sandbox.Game/Demos` and evaluated (see
`docs/demos.md`). Phase 9 (**demo feedback iteration**, see `docs/phase-9-plan.md` and ADR-013)
addressed the highest-friction gaps: `PhysicsSystem.ContactBegun`/`ContactEnded` (+`PhysicsContact`),
`Camera2D.ScreenToWorld`/`WorldToScreen`, and `Renderer2D.Stats` (`Renderer2DStats`); demos now support
cursor click-spawning, contact-driven impact tones and render-stat logging. 197 tests pass, build 0
warnings, all demo smoke runs exit 0. Phase 10 is **accepted** (text/font pipeline + world-space
`TextLabel` in `Engine.Text`; retained UI tree with screen-relative anchored `UIViewport`s, panels/
labels/buttons, scissor clipping and pointer input in `Engine.UI`; see `docs/phase-10-plan.md` and
ADR-014/015): 236 tests pass, build 0 warnings, all four demo smoke runs exit 0, visual UI check
verified and owner-accepted. Phase 11 is **accepted** (3D rendering foundation; see
`docs/phase-11-plan.md` and ADR-016): `Camera3D`, `Mesh`/`MeshVertex` (cube/plane/dice procedural
primitives), `MeshRenderer`, `Renderer3D`/`Renderer3DStats` with a default lit shader, depth
test/clear and shader float/Vector3 uniforms, `--demo=3d` (plane + spinning procedural dice + cubes +
UI HUD) — 248 tests, build 0 warnings, all five demo smokes exit 0, visual 3D/dice screenshot verified.
Phase 12 is **implemented** (procedural prototype/graybox asset library; see `docs/phase-12-plan.md`
and ADR-017): `Engine.Procedural` textures (including 4x4 supersampled anti-aliased markers),
prototype meshes, palette/2D quad helpers and `--demo=graybox` — 269 tests at the time, build 0
warnings, all six demo smokes exit 0, visual graybox screenshot verified; owner acceptance pending.
Phase 13 is **implemented** (3D rendering polish + OBJ model import; see `docs/phase-13-plan.md` and
ADR-018): MSAA window option, face culling, alpha cutoff, UV tiling/offset, `TextureLoader` wrap,
`Engine.Models` (`MeshAsset`/`ObjMeshLoader`), sample `Assets/Models/crate.obj` and `--demo=model` —
289 tests, build 0 warnings, all seven demo smokes exit 0, visual model screenshot verified. Owner
acceptance is pending. Phase 14 (**2D rendering optimization**, incremental per ADR-019) is
**accepted**: camera culling/`CulledQuadCount`;
`SortingOrder`/`FlipX`/`FlipY`/`DrawSprites(Scene)` stable sorted path; `SpriteAtlasBuilder`/
`SpriteAtlas` deterministic shelf-packing with edge-extrusion padding; `TextureSwitchCount` stats and
`--demo=atlas` comparison (307 tests, build 0 warnings, all 8 demo smokes exit 0, visual atlas check
verified). The recorded 2D backlog (Tilemap, UI image/9-slice, Camera2D feel, particles, 2D
post/lighting, scene serialization) remains planned. Phase 15 (**UI images/9-slice/optimization**,
incremental per ADR-020) is implemented and awaiting owner acceptance: Steps 1–4 (`UIImage`,
textured `UIButton` states, `UINineSliceImage` 9-slice widget, layout dirty caching, allocation-free
UI traversal, `UIStats`, per-widget text layout cache, `--demo=ui` image/9-slice/UIStats showcase with
periodic stats log; 354 tests, build 0 warnings, all 9 demo smokes exit 0, visual UI check verified).
Phase 16 (`--demo=lighting`, ADR-024) adds 2D lighting components (`PointLight2D`, `BoxOccluder2D`,
editable `PolygonOccluder2D` + `Engine.Mathematics.Polygon2D`) and `Lighting2DRenderer` (CPU-baked
lightmap default max 256px, smooth colored lights, hard box/polygon shadows with ray/AABB culling,
camera/light culling, `Lighting2DStats`, `BlendMode.Multiply` composite) and upgrades the lighting
demo with rotating concave/pentagon polygon occluders, shadows/culling HUD/stats; 366 tests, build
0 warnings, all 9 demo smokes exit 0, screenshot + mouse interaction verified. Review hardening fixed
offscreen-light/occluder culling, overexposure clamping, lightmap reallocation exception safety and
blend-mode restore. FBO/shader lighting/normal maps remain future GPU work. Two screen-space arcade
demos (`--demo=snake`, `--demo=tetris`) were added afterwards with no engine/API changes; all 11 demo
smokes exit 0. A CPU gameplay visibility layer (ADR-025, `docs/sensor-visibility.md`) followed:
`Visibility2D`/`VisibilityQuery` raycast/line-of-sight plus `ComputeVisibilityPolygon`, `VisibilityTarget2D`, `VisibilitySensor2D` and
`VisibilitySensorSystem` with enter/exit events, plus the `--demo=sensor` stealth vision/light-trigger
demo with smooth polygon fill/outlines and dark wall-shadow regions (`Renderer2D.DrawTriangle`;
11 new Rendering tests, total 377; all 12 demo smokes exit 0). The Sandbox-only `--demo=architecture`
infinite-canvas node graph (19 modules, 60 dependency edges, pan/zoom/drag/select/detail/minimap, no
engine API/dependency changes) followed; all 13 demo smokes exit 0.
Hardening pass ADR-021 adds shared asset resource limits, path/symlink containment, GL binding restore
and texture/scissor validation, component/pass exception safety and removal of the unused
`Engine.Runtime → Engine.Rendering` reference. P1 follow-up ADR-022 adds physics/body and world-text
layout caches, indexed hot-path traversal, read-only public collection views, architecture dependency
tests and a GitHub Actions CI workflow.
See `README.md` for the roadmap.

Note: `docs/phase-8-plan.md` (asset database/UUID `.meta` sidecars, ADR-012) remains paused/deferred.