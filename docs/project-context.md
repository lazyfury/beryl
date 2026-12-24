# Beryl — Project Context Handoff

This document is the authoritative project background for contributors and agents.
It complements [`AGENTS.md`](../AGENTS.md), which describes *how* to work in the repository.

## 1. Project Overview

Beryl is a custom C# game engine built on Silk.NET.

Primary goal:

- 2D-first game engine.
- Preserve a clean architectural path toward 3D.
- Desktop support: Windows, Linux, macOS.
- Learn and implement engine internals rather than merely integrating an existing engine.

This is an educational and extensible engine project. Correct abstractions, explicit ownership, maintainability, and understanding of low-level graphics concepts are more important than implementing many features quickly.

## 2. Confirmed Technology Decisions

| Item | Decision |
| --- | --- |
| Language | C# |
| Runtime | .NET 10 |
| Target framework | `net10.0` |
| Graphics API | OpenGL 3.3 Core Profile |
| Graphics bindings | Silk.NET |
| Platform | Desktop |
| Object architecture | Component-Based |
| Math library | `System.Numerics` |
| Initial rendering | 2D |
| 3D support | 3D rendering foundation implemented (`Camera3D`, `Mesh`, `Renderer3D`, `Engine.Models`) |
| Render threading | Single-threaded initially |
| Architecture | Modular, layered |
| Learning approach | Deep technical understanding |

Silk.NET package versions must be pinned and verified for .NET 10 and all target platforms. Prefer stable releases. Do not blindly upgrade or mix major versions.

See [`ADR-001`](architecture/decisions/ADR-001-graphics-api.md) for the graphics API and binding decision.

## 3. Architecture Principles

1. Silk.NET is an implementation dependency, not the public engine API.
2. Game code must not directly call OpenGL.
3. Scene and Entity systems must not depend on OpenGL.
4. Rendering and Graphics Backend must be separate.
5. 2D and 3D renderers share GPU resource infrastructure but have separate rendering paths.
6. Transform uses 3D mathematics from the beginning.
7. Use Component-Based architecture initially, with a future migration path toward data-oriented ECS.
8. All OpenGL resource operations must respect the owning Graphics Context and thread.
9. Keep project references acyclic.
10. Prefer working, testable implementations over speculative abstractions.

## 4. Coordinate System

Use a right-handed coordinate system.

- Up: +Y
- Forward: -Z
- Right: +X
- 2D plane: XY
- Transform position: `Vector3`
- Rotation: `Quaternion`
- Scale: `Vector3`
- Matrix representation: `System.Numerics.Matrix4x4`

## 5. Project Structure

```
Beryl/
├── Beryl.sln
├── Directory.Build.props
├── Directory.Packages.props
├── global.json
├── README.md
├── AGENTS.md
│
├── Engine/
│   ├── Engine.Core/
│   ├── Engine.Mathematics/
│   ├── Engine.Platform/
│   ├── Engine.Graphics/
│   ├── Engine.Graphics.OpenGL/
│   ├── Engine.Rendering/
│   ├── Engine.Runtime/
│   ├── Engine.Scene/
│   ├── Engine.Assets/
│   ├── Engine.Input/
│   ├── Engine.Animation/
│   ├── Engine.Physics/
│   ├── Engine.Audio/
│   ├── Engine.Audio.OpenAL/
│   ├── Engine.Text/
│   ├── Engine.UI/
│   ├── Engine.Procedural/
│   └── Engine.Models/
│
├── Sandbox/
│   └── Sandbox.Game/            (composition root + 13 capability demos)
│
├── Editor/
│   └── Engine.Editor/           (future)
│
├── Tests/
│   ├── Engine.Core.Tests/
│   ├── Engine.Mathematics.Tests/
│   ├── Engine.Scene.Tests/
│   ├── Engine.Rendering.Tests/
│   ├── Engine.Assets.Tests/
│   ├── Engine.Input.Tests/
│   ├── Engine.Animation.Tests/
│   ├── Engine.Physics.Tests/
│   ├── Engine.Audio.Tests/
│   ├── Engine.Text.Tests/
│   ├── Engine.UI.Tests/
│   ├── Engine.Procedural.Tests/
│   ├── Engine.Models.Tests/
│   └── Engine.Architecture.Tests/
│
├── docs/
│   ├── project-context.md
│   ├── phase-1-plan.md … phase-16-plan.md
│   ├── demos.md
│   ├── procedural-assets.md
│   ├── sensor-visibility.md
│   └── architecture/
│       ├── overview.md
│       ├── module-dependencies.md
│       ├── lifecycle.md
│       ├── rendering.md
│       └── decisions/
│
└── Assets/
    ├── Textures/                (sandbox-sprite.png, sandbox-spritesheet.png)
    ├── Models/                  (crate.obj)
    ├── Fonts/                   (Lato-Regular.ttf, OFL.txt)
    ├── Audio/                   (sandbox-tone.wav)
    └── Shaders/
```

Projects are created incrementally. All engine modules above exist; only `Editor/Engine.Editor` is still
future. The authoritative reference graph is [`module-dependencies.md`](architecture/module-dependencies.md).

## 6. Module Responsibilities

### Engine.Core

- Application lifecycle
- Game loop
- Time management
- Logging
- Engine lifecycle contracts

### Engine.Mathematics

- Shared mathematical types and helpers
- Use `System.Numerics` initially
- Avoid unnecessary custom math implementations

### Engine.Platform

- Window abstraction (`IPlatformWindow`) and graphics context abstraction (`IGraphicsContext`)
- Silk.NET Windowing window/context implementation (`SilkPlatformWindow`)
- Implements `SilkInputSource` behind `Engine.Input.IInputSource`

### Engine.Input

- Keyboard/mouse contracts (`IInputState`, `IInputSource`, `IInputSystem`)
- Frame-snapshot `InputSystem` (pressed/down/released, mouse position, scroll)
- No project references; `Engine.Platform` implements the Silk.NET input source

### Engine.Graphics

- Graphics device and GPU resource contracts (shaders, buffers, textures, vertex arrays)
- CPU-side descriptions, blend/cull state, depth-test/scissor controls
- No render-target/framebuffer contract yet (deferred to future GPU lighting/3D work)

### Engine.Graphics.OpenGL

- OpenGL 3.3 Core Profile implementation
- Context-dependent shader/buffer/texture/VAO creation and disposal
- OpenGL state management, diagnostics and validation

### Engine.Rendering

- 2D/3D cameras (`Camera2D`, `Camera3D`), sprite/text mesh rendering
- `SpriteRenderer`, `Renderer2D` (batching, culling, sorting, atlas regions, blend modes, stats)
- 3D `Mesh`/`MeshRenderer`/`Renderer3D`, 2D lighting (`PointLight2D`, occluders, `Lighting2DRenderer`)
- CPU gameplay visibility (`Visibility2D`, `VisibilitySensor2D`, `VisibilitySensorSystem`)

### Engine.Scene

- Scene
- Entity
- Component
- Transform hierarchy with cached local/world matrices
- Component lifecycle

### Engine.Runtime

- Coordinates application lifecycle and the game loop phases
- Initializes/stops the application via `IApplication`, advances input, clears/presents frames
- Does not own the window, graphics device or scene

### Engine.Assets

- Asset paths, loading/limits, handles, reference-counted cache, deterministic disposal
- Texture assets and `SpriteAtlas`/`SpriteAtlasBuilder`

### Engine.Animation

- `SpriteAnimationFrame`/`SpriteAnimationClip`, `SpriteAnimator` component, `SpriteAnimationSystem`

### Engine.Physics

- `Rigidbody2D`, `BoxCollider2D`/`CircleCollider2D`, `PhysicsSystem` wrapping Aether.Physics2D
- Contacts/triggers exposed as engine `PhysicsContact` events (no Aether types in public APIs)

### Engine.Audio / Engine.Audio.OpenAL

- Backend-agnostic `AudioClip`, WAV loader, device/source contracts
- OpenAL implementation (`OpenALAudioDevice`/`OpenALAudioSource`) via Silk.NET.OpenAL

### Engine.Text / Engine.UI

- TrueType font assets, layout, glyph-atlas `TextRenderer`, world-space `TextLabel`
- Retained UI tree, screen-relative `UIViewport`, panels/labels/buttons/images/9-slice, pointer input
- `UISystem` stats and layout caching; no `Engine.Scene` dependency

### Engine.Procedural

- Procedural 2D textures/markers, prototype 3D meshes, palette and 2D quad helpers

### Engine.Models

- `MeshAsset` and `ObjMeshLoader` (OBJ geometry import over `Assets`/`Graphics`/`Rendering`)

## 7. Approved Initial Implementation Choices

- Windowing: `Silk.NET.Windowing`.
- Input: `Silk.NET.Input` behind `Engine.Input` contracts.
- Component lifecycle: components live in `Engine.Scene`; systems/demos coordinate updates.
- Rendering: `Renderer2D` batching (with culling/sorting/atlas regions/blend modes), `Renderer3D` and
  CPU-baked `Lighting2DRenderer` share `Engine.Graphics` contracts.
- OpenGL context: created and owned by the platform/window integration.
- Graphics resources: created and destroyed on the context-owning thread.
- Game loop: event processing + fixed timestep Update + variable Update + Render + Present.

## 8. Initial Milestone (Historical Baseline)

Milestone 1: Engine Core and OpenGL Window.

Acceptance criteria:

1. Solution builds under .NET 10.
2. Sandbox application starts.
3. A desktop window is created.
4. OpenGL 3.3 Core Profile is initialized.
5. The application runs a controlled game loop.
6. Window events are processed.
7. The framebuffer can be cleared to a configurable color.
8. The window presents frames correctly.
9. Window closing triggers orderly shutdown.
10. Resources are released before the graphics context is destroyed.

## 9. Out of Scope for Milestone 1

- SpriteBatch
- Scene editor
- Physics engine
- Audio engine
- Full ECS
- Vulkan
- Full 3D renderer
- Scripting system
- Asset hot reload

## 10. Engineering Standards

- Enable nullable reference types.
- Enable implicit usings where appropriate.
- Use explicit namespaces.
- Use async only when it has a clear purpose.
- Avoid static global service locators.
- Avoid unnecessary dependency injection frameworks.
- Keep OpenGL calls inside the OpenGL backend.
- Use XML documentation for public APIs.
- Dispose unmanaged and GPU resources deterministically.
- Add tests for deterministic logic.
- Add a README for each major subsystem when its public API becomes stable.
- Pin dependency versions.
- Ensure cross-platform assumptions are documented.

## 11. Agent Working Rules

Summarized here; the full rules live in [`AGENTS.md`](../AGENTS.md).

Before implementation:

1. Read `AGENTS.md`.
2. Read this project context.
3. Inspect existing code.
4. Identify module dependencies.
5. Confirm the task scope.

During implementation:

1. Do not silently change architectural decisions.
2. Do not introduce new third-party dependencies without justification.
3. Do not modify unrelated modules.
4. Do not duplicate existing abstractions.
5. Do not expose backend-specific types in public engine APIs.
6. Keep changes small and buildable.

After implementation:

1. Build the affected projects.
2. Run relevant tests.
3. Report modified files.
4. Report architectural decisions.
5. Report known limitations.
6. Report exact build and test results.

If an architectural decision needs to change, document the reason and request approval before making a breaking change.

## 12. Current Development Phase

Current status (macOS dev machine, .NET SDK 10.0.405): **393 tests pass**, build 0 warnings, format
checks pass, all 13 Sandbox demos smoke-exit 0.

- Phase 0: Architecture definition — **done**.
- Milestone 1 / Phase 1 (Engine Core + OpenGL window + game loop) — **accepted**.
- Phases 2–7, 9–11 and 14 — **accepted** (Scene/2D rendering, input, assets, sprite animation,
  2D physics, demo feedback, text/UI, 3D foundation, 2D rendering optimization).
- Phase 8 (asset database/UUIDs) — **paused/deferred** (proposal in `docs/phase-8-plan.md`, ADR-012).
- Phases 12 (procedural/graybox assets), 13 (3D polish + OBJ import), 15 (UI images/9-slice/
  optimization) and 16 (2D lighting lightmap/hard shadows/culling) — **implemented, awaiting owner
  acceptance**.
- Hardening/follow-up passes ADR-021 (limits/state/exception safety) and ADR-022 (performance
  caches, read-only views, dependency/architecture tests + CI) — **implemented**.
- Phase 17 Step 0 (scene system scheduler + scene lifecycle events, ADR-026) — **implemented,
  owner acceptance pending**; 16 new Scene tests (Scene 44, total 393); `ShowcaseDemo` migrated as
  the first scheduler user; remaining Steps 1–11 **planned, not started**
  (`docs/phase-17-plan.md`); Godot review findings are mapped in plan §2.1; each step requires
  owner confirmation and ADRs before implementation.

Latest milestone: Phase 16 `--demo=lighting` uses `PointLight2D`, `BoxOccluder2D`, editable
`PolygonOccluder2D`/`Polygon2D` and `Lighting2DRenderer` (CPU-baked lightmap, hard box/polygon
shadows, camera/light-AABB culling, `BlendMode.Multiply` composite). New screen-space arcade demos
`--demo=snake` and `--demo=tetris` use existing `Renderer2D.BeginScreen`/`TextRenderer` APIs.
Gameplay visibility sensors (`Visibility2D`, `VisibilityQuery`, `VisibilityTarget2D`, `VisibilitySensor2D`,
`VisibilitySensorSystem`, ADR-025) provide CPU stealth vision cones and light triggers with enter/exit
events, `ComputeVisibilityPolygon` for smooth visible-area polygons and the `--demo=sensor` showcase
(polygon fill/outline with dark occlusion shadows via `Renderer2D.DrawTriangle`); `--demo=architecture`
adds an interactive infinite-canvas node graph of all 19 modules and 60 dependency edges. The planned
next work is tracked in `docs/phase-17-plan.md` (Step 0 scheduler/lifecycle implemented; next:
render targets/post-processing, tilemaps + pathfinding, collision queries, scene serialization/
prefabs, particles, tween/timers, Camera2D feel, audio/input depth, optional debug tooling); GPU 2D
lighting/normal maps, scene transitions, line/trail rendering, glTF/advanced 3D and the editor
remain later backlog. See `README.md` and `AGENTS.md` for the full breakdown.
