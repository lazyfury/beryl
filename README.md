# Beryl

A modular, desktop, 2D-first custom game engine written in C# on .NET 10, built on Silk.NET with an OpenGL 3.3 Core Profile backend.

> **Status — Phase 15 implemented (Steps 1–4 complete, awaiting owner acceptance).** Milestone 1 and Phases 2–12 are accepted; Phase 13 (3D polish + OBJ import) implemented/pending acceptance; Phase 14 (2D rendering optimization) accepted. Phase 15 adds UI imagery and optimization: Step 1 `UIImage` + textured `UIButton` states; Step 2 `UINineSliceImage` 9-slice widget + validated borders/regions; Step 3 UI layout dirty caching, allocation-free traversal, `UIStats` and text layout cache; Step 4 `--demo=ui` 9-slice/UIStats showcase, live/per-frame stats, screenshot and smoke QA; plus ADR-021 hardening (asset resource limits, path containment, GL state restore/validation, exception safety) and ADR-022 P1 follow-up (physics/text caches, indexed hot paths, read-only view collections, dependency tests + CI workflow) (363 tests pass, build 0 warnings, all 9 demo smokes exit 0). `--demo=lighting` now uses Phase 16 2D lighting (ADR-024: CPU lightmap, hard box/polygon shadows, culling; Multiply composite). See [`docs/phase-15-plan.md`](docs/phase-15-plan.md), [`docs/phase-14-plan.md`](docs/phase-14-plan.md), [`docs/demos.md`](docs/demos.md).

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
Beryl/
├── Beryl.sln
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
- [`docs/architecture/decisions/`](docs/architecture/decisions/) — Architecture Decision Records (ADR-001…008).
- [`docs/phase-1-plan.md`](docs/phase-1-plan.md) — Phase 1 contract baseline, wave plan, and acceptance record.
- [`docs/phase-2-plan.md`](docs/phase-2-plan.md) — Phase 2 plan: Scene foundation and 2D rendering (implemented).
- [`docs/phase-3-plan.md`](docs/phase-3-plan.md) — Phase 3 plan: input system and interactive camera (accepted).
- [`docs/phase-4-plan.md`](docs/phase-4-plan.md) — Phase 4 plan: asset system — paths, cache, handles, texture assets (accepted).
- [`docs/phase-5-plan.md`](docs/phase-5-plan.md) — Phase 5 plan: sprite animation system and texture regions (accepted).
- [`docs/phase-6-plan.md`](docs/phase-6-plan.md) — Phase 6 plan: 2D physics via wrapped Aether.Physics2D (accepted).
- [`docs/phase-7-plan.md`](docs/phase-7-plan.md) — Phase 7 plan: audio via wrapped Silk.NET.OpenAL (accepted).
- [`docs/phase-8-plan.md`](docs/phase-8-plan.md) — Phase 8 plan: asset database and stable asset UUID `.meta` sidecars (paused/backlog).
- [`docs/demos.md`](docs/demos.md) — Sandbox capability demos (`--demo=showcase|physics|stress`) and capability evaluation results/gaps.
- [`docs/phase-9-plan.md`](docs/phase-9-plan.md) — Phase 9 plan: demo feedback iteration (contact events, screen-space helpers, render stats) (accepted).
- [`docs/phase-10-plan.md`](docs/phase-10-plan.md) — Phase 10 plan: text rendering, world-space labels, and UI system with screen-relative viewports (accepted).
- [`docs/phase-11-plan.md`](docs/phase-11-plan.md) — Phase 11 plan: 3D rendering foundation (accepted).
- [`docs/phase-12-plan.md`](docs/phase-12-plan.md) — Phase 12 plan: procedural prototype/graybox asset library (implemented; owner acceptance pending).
- [`docs/phase-13-plan.md`](docs/phase-13-plan.md) — Phase 13 plan: 3D rendering polish (MSAA/culling/alpha cutoff/tiling) and OBJ model import (implemented; owner acceptance pending).
- [`docs/phase-14-plan.md`](docs/phase-14-plan.md) — Phase 14 plan: 2D rendering optimization (accepted).
- [`docs/phase-15-plan.md`](docs/phase-15-plan.md) — Phase 15 plan: UI images, textured buttons, 9-slice and UI system optimization (Steps 1–4 implemented; awaiting acceptance).
- [`docs/procedural-assets.md`](docs/procedural-assets.md) — procedural texture/mesh/2D helper catalog and usage.
- [`docs/learning/phase-1-concepts.md`](docs/learning/phase-1-concepts.md) — knowledge/concepts needed for Phase 1.
- [`AGENTS.md`](AGENTS.md) — rules for contributors and AI agents.

## Roadmap

| Phase | Content | Status |
| --- | --- | --- |
| 0 | Architecture definition, repository bootstrap, documentation | Done |
| 1 | Engine Core + Platform window + OpenGL context + game loop + clear/present | Accepted on macOS |
| 2 | Component-based Scene, Transform hierarchy, SpriteBatch 2D renderer | Implemented (2A Scene, 2B 2D renderer); 2B visual acceptance fixed and verified on macOS |
| 3 | Input system and interactive camera | Accepted on macOS (`docs/phase-3-plan.md`, ADR-007) |
| 4 | Asset system: paths, reference-counted cache/handles, texture assets | Accepted (`docs/phase-4-plan.md`, ADR-008) |
| 5 | Sprite animation system and texture regions | Accepted (`docs/phase-5-plan.md`, ADR-009) |
| 6 | 2D physics via wrapped Aether.Physics2D: rigidbody, colliders, `PhysicsSystem` | Accepted (`docs/phase-6-plan.md`, ADR-010) |
| 7 | Audio via wrapped Silk.NET.OpenAL: device, sources, WAV clips | Accepted (`docs/phase-7-plan.md`, ADR-011) |
| 8 | Asset database + stable asset UUID `.meta` sidecars | Paused/deferred (proposal in `docs/phase-8-plan.md`, ADR-012) |
| 9 | Demo feedback iteration: physics contact events, camera screen-space helpers, renderer stats | Accepted (`docs/phase-9-plan.md`, ADR-013) |
| 10 | Text/font pipeline + world-space labels (`Engine.Text`) and UI system with screen-relative viewports (`Engine.UI`) | Accepted (`docs/phase-10-plan.md`, ADR-014/ADR-015) |
| 11 | 3D rendering foundation: perspective camera, meshes, depth buffer, lit material, `--demo=3d` + procedural dice | Accepted (`docs/phase-11-plan.md`, ADR-016) |
| 12 | Procedural prototype/graybox assets: generated 2D textures, 3D graybox meshes, 2D quad helpers, `--demo=graybox` | Implemented (`docs/phase-12-plan.md`, ADR-017); automated checks + visual graybox check verified, owner acceptance pending |
| 13 | 3D rendering polish (MSAA, culling, alpha cutoff, UV tiling, `TextureLoader` wrap) + `Engine.Models` OBJ import, `--demo=model` | Implemented (`docs/phase-13-plan.md`, ADR-018); automated checks + visual model check verified, owner acceptance pending |
| 14 | 2D rendering optimization: camera culling, sorting/flip, texture atlas, texture-switch stats and `--demo=atlas` | Accepted (`docs/phase-14-plan.md`, ADR-019); 307 tests, all 8 demo smokes exit 0, atlas visual check verified |
| 15 | UI images/textured button states (Step 1), 9-slice (Step 2), UI performance (Step 3), demo/docs (Step 4) | Implemented (`docs/phase-15-plan.md`, ADR-020); Steps 1–4 complete, owner acceptance pending; hardening ADR-021/022/023 implemented |
| 16 | 2D lighting: CPU lightmap composite, colored `PointLight2D`s, hard shadows (`BoxOccluder2D` + editable `PolygonOccluder2D`/`Polygon2D`), camera/AABB light+occluder culling, `--demo=lighting` | Implemented (`docs/phase-16-plan.md`, ADR-024); owner acceptance pending; 363 tests, all 9 demo smokes exit 0, lighting screenshot verified |
| 17+ | Remaining gaps: FBO GPU lighting, Tilemap, Camera2D feel, particles, scene serialization, audio, input/platform polish, glTF/editor | Backlog/planned |

Milestone 1 is accepted only when the Sandbox builds, opens a window with an OpenGL 3.3 Core context, renders a configurable clear color through a controlled game loop, and shuts down deterministically.
