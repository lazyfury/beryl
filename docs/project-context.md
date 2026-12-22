# MyGameEngine — Project Context Handoff

This document is the authoritative project background for contributors and agents.
It complements [`AGENTS.md`](../AGENTS.md), which describes *how* to work in the repository.

## 1. Project Overview

MyGameEngine is a custom C# game engine built on Silk.NET.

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
| Future rendering | 3D |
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
MyGameEngine/
├── MyGameEngine.sln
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
│   ├── Engine.Scene/            (future)
│   ├── Engine.Assets/           (future)
│   ├── Engine.Input/            (future)
│   ├── Engine.Audio/            (future)
│   ├── Engine.Physics/          (future)
│   └── Engine.Animation/        (future)
│
├── Sandbox/
│   └── Sandbox.Game/
│
├── Editor/
│   └── Engine.Editor/           (future)
│
├── Tests/
│   ├── Engine.Core.Tests/
│   └── Engine.Mathematics.Tests/
│
├── docs/
│   ├── project-context.md
│   └── architecture/
│       ├── overview.md
│       ├── module-dependencies.md
│       ├── lifecycle.md
│       ├── rendering.md
│       └── decisions/
│
└── Assets/
    ├── Textures/
    ├── Shaders/
    ├── Fonts/
    └── Audio/
```

Projects are created incrementally. Empty future modules are not created until their milestone begins.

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

- Window abstraction
- Platform services
- File system abstraction
- Silk.NET Windowing implementation
- Silk.NET Input integration (until a dedicated `Engine.Input` is introduced)

### Engine.Input (future)

- Keyboard
- Mouse
- Gamepad
- Input state abstraction

### Engine.Graphics

- Graphics interfaces
- GPU resource contracts
- Shader and buffer abstractions
- Render targets
- Graphics device abstraction

### Engine.Graphics.OpenGL

- OpenGL 3.3 implementation
- Context-dependent resource management
- Buffer, texture, shader and framebuffer implementations
- OpenGL state management

### Engine.Rendering

- Render orchestration
- Camera abstractions
- Render queue
- Renderer2D
- Future Renderer3D

### Engine.Scene (future)

- Scene
- Entity
- Component
- Transform
- Component lifecycle

### Engine.Runtime

- Coordinates application and engine systems
- Owns runtime initialization and shutdown sequence
- Coordinates scene update and rendering

### Engine.Assets (future)

- Asset loading
- Asset handles
- Resource cache
- Asset lifetime management

## 7. Approved Initial Implementation Choices

- Windowing: `Silk.NET.Windowing`.
- Input: `Silk.NET.Input`.
- Component lifecycle: centrally coordinated by Engine Runtime.
- Rendering: begin with a simple renderer, then evolve into SpriteBatch.
- OpenGL context: created and owned by the platform/window integration.
- Graphics resources: created and destroyed on the context-owning thread.
- Game loop: variable Update + fixed timestep Update + Render + Present.

## 8. Initial Milestone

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

- Phase 0: Architecture definition — **done** (repository bootstrap + documentation).
- Phase 1: Engine Core — **next**.

First deliverable:

A runnable .NET 10 solution with a desktop window, OpenGL 3.3 context, basic game loop, framebuffer clearing, and orderly shutdown.

Do not begin advanced rendering or gameplay features before Phase 1 passes acceptance tests.
