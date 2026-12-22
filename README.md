# MyGameEngine

A modular, desktop, 2D-first custom game engine written in C# on .NET 10, built on Silk.NET with an OpenGL 3.3 Core Profile backend.

> **Status — Phase 2 implemented (visual acceptance pending).** Milestone 1 is accepted. Phase 2A added the component-based `Engine.Scene` module; Phase 2B added backend-agnostic graphics resources + OpenGL implementations, `Camera2D` / `SpriteRenderer` / `Renderer2D` (batched 2D quads with textured and colored sprites), the `Engine.Assets` image loader (StbImageSharp), and `IApplication.OnRender`. Build, 59 unit tests and the macOS smoke run pass. Run the Sandbox to visual-check the 2D demo. See [`docs/phase-2-plan.md`](docs/phase-2-plan.md) and [`docs/phase-1-plan.md`](docs/phase-1-plan.md).

## Goals

- 2D-first rendering that preserves a clean architectural path to 3D.
- Desktop support on Windows, Linux and macOS.
- Explicit module boundaries, ownership and deterministic resource lifetime.
- Learn and implement engine internals instead of wrapping an existing engine.
- Prefer working, testable implementations over speculative abstractions.

## Technology baseline

| Area | Decision |
| --- | --- |
| Language | C# (latest) |
| Runtime / TFM | .NET 10 / `net10.0` (SDK pinned in `global.json`) |
| Graphics API | OpenGL 3.3 Core Profile, GLSL 330 Core |
| Bindings | Silk.NET 2.23.0 (`Windowing`, `Input`, `OpenGL`) |
| Math | `System.Numerics` (right-handed, +Y up, -Z forward) |
| Architecture | Component-Based, future path to data-oriented ECS |
| Rendering | Single-threaded; 2D first, 3D later |
| Packaging | NuGet Central Package Management (`Directory.Packages.props`) |

## Repository layout

```
MyGameEngine/
├── MyGameEngine.sln
├── Directory.Build.props          # shared compiler settings (net10.0, nullable, ...)
├── Directory.Packages.props       # central pinned package versions
├── global.json                    # .NET SDK pin
├── AGENTS.md                      # working rules for contributors / agents
├── README.md
├── docs/
│   ├── project-context.md         # authoritative project background
│   └── architecture/
│       ├── overview.md
│       ├── module-dependencies.md
│       ├── lifecycle.md
│       ├── rendering.md
│       └── decisions/             # ADRs
├── Engine/
│   ├── Engine.Core/
│   ├── Engine.Mathematics/
│   ├── Engine.Platform/
│   ├── Engine.Graphics/
│   ├── Engine.Graphics.OpenGL/
│   ├── Engine.Rendering/
│   ├── Engine.Runtime/
│   ├── Engine.Scene/
│   └── Engine.Assets/
├── Sandbox/
│   └── Sandbox.Game/              # composition root / sample game
├── Tests/
│   ├── Engine.Core.Tests/
│   ├── Engine.Mathematics.Tests/
│   ├── Engine.Scene.Tests/
│   ├── Engine.Rendering.Tests/
│   └── Engine.Assets.Tests/
└── Assets/                        # Textures, Shaders, Fonts, Audio
```

Future modules (`Engine.Input`, `Engine.Audio`, `Engine.Physics`, `Engine.Animation`, `Editor/Engine.Editor`) are created incrementally when their milestone begins.

## Prerequisites

- .NET SDK `10.0.405` (or a compatible 10.0 feature band; see `global.json`)
- Git
- An OpenGL 3.3 capable driver (only needed to run the Sandbox in Phase 1)

Verify:

```bash
dotnet --info
dotnet --list-sdks
```

## Build and test

```bash
dotnet restore
dotnet build
dotnet test
```

## Run the Sandbox

```bash
# interactive: opens the Milestone 1 window; close it to exit cleanly
dotnet run --project Sandbox/Sandbox.Game

# smoke mode: stop after N frames and exit with code 0
# (useful for automated lifecycle verification; does not test the window close button)
dotnet run --project Sandbox/Sandbox.Game -- --exit-after-frames=30
```

## Documentation

- [`docs/project-context.md`](docs/project-context.md) — project background and confirmed decisions.
- [`docs/architecture/overview.md`](docs/architecture/overview.md) — layers, principles and module responsibilities.
- [`docs/architecture/module-dependencies.md`](docs/architecture/module-dependencies.md) — project reference graph and rules.
- [`docs/architecture/lifecycle.md`](docs/architecture/lifecycle.md) — initialization/shutdown order, ownership and game loop phases.
- [`docs/architecture/rendering.md`](docs/architecture/rendering.md) — rendering layer responsibilities and Milestone 1 scope.
- [`docs/architecture/decisions/`](docs/architecture/decisions/) — Architecture Decision Records (ADR-001…006).
- [`docs/phase-1-plan.md`](docs/phase-1-plan.md) — Phase 1 contract baseline, wave plan, and acceptance record.
- [`docs/phase-2-plan.md`](docs/phase-2-plan.md) — Phase 2 plan: Scene foundation and 2D rendering (implemented).
- [`docs/phase-3-plan.md`](docs/phase-3-plan.md) — Phase 3 plan: input system and interactive camera (implemented; manual interactive checks pending).
- [`docs/learning/phase-1-concepts.md`](docs/learning/phase-1-concepts.md) — knowledge/concepts needed for Phase 1.
- [`AGENTS.md`](AGENTS.md) — rules for contributors and AI agents.

## Roadmap

| Phase | Content | Status |
| --- | --- | --- |
| 0 | Architecture definition, repository bootstrap, documentation | Done |
| 1 | Engine Core + Platform window + OpenGL context + game loop + clear/present | Accepted on macOS |
| 2 | Component-based Scene, Transform hierarchy, SpriteBatch 2D renderer | Implemented (2A Scene, 2B 2D renderer); 2B visual acceptance fixed and verified on macOS |
| 3 | Input system and interactive camera | Implemented (`docs/phase-3-plan.md`, ADR-007); automated checks pass, manual interactive checks pending |
| 4+ | Asset handles/caching, animation, audio, physics, editor, 3D renderer | Planned |

Milestone 1 is accepted only when the Sandbox builds, opens a window with an OpenGL 3.3 Core context, renders a configurable clear color through a controlled game loop, and shuts down deterministically.
