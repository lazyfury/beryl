# Beryl

A modular, desktop, 2D-first custom game engine written in C# on .NET 10, built on Silk.NET with an OpenGL 3.3 Core Profile backend.

> **Status — Phase 17 Step 0 implemented; Phase 16 + arcade/sensor demos awaiting owner acceptance.** Milestone 1 and Phases 2–11 and 14 are accepted; Phases 12, 13, 15 and 16 are implemented and awaiting owner acceptance; Phase 8 (asset database) remains deferred. Phase 17 Step 0 (scene system scheduler + scene lifecycle events, ADR-026) is implemented and awaiting owner acceptance; Steps 1–11 (render target/material contract + post-processing, tilemaps, pathfinding, collision queries, scene serialization/prefabs, particles, tween/scheduler, Camera2D feel, audio/input depth, optional debug tooling) remain planned — see [`docs/phase-17-plan.md`](docs/phase-17-plan.md). Recent additions include Phase 16 2D lighting (`--demo=lighting`, ADR-024: CPU-baked lightmap, colored `PointLight2D`s, hard box/polygon shadows, camera/light-AABB culling, `BlendMode.Multiply` composite, review hardening), screen-space arcade demos (`--demo=snake`, `--demo=tetris`) and CPU gameplay visibility sensors (`Visibility2D`, `VisibilityQuery` with visibility polygon generation, `VisibilityTarget2D`, `VisibilitySensor2D`, `VisibilitySensorSystem`, ADR-025; `--demo=sensor` polygon visible-area/shadow overlay + `Renderer2D.DrawTriangle`), plus the interactive infinite-canvas `--demo=architecture` node graph describing all 19 modules and 60 dependency edges. Hardening passes ADR-021 (asset limits, path containment, GL state restore, exception safety) and ADR-022 (physics/text caches, indexed hot paths, read-only views, dependency tests + CI) are implemented. **393 tests pass**, build 0 warnings, format checks pass, all 13 demo smokes exit 0; cursor-light/zoom/window-close, UI button clicks, physics click-spawn, arcade keyboard input, sensor detection and architecture-graph pan/zoom/fit/selection verified via automation/screenshots. See [`docs/phase-16-plan.md`](docs/phase-16-plan.md), [`docs/sensor-visibility.md`](docs/sensor-visibility.md), [`docs/phase-15-plan.md`](docs/phase-15-plan.md), [`docs/phase-14-plan.md`](docs/phase-14-plan.md), [`docs/demos.md`](docs/demos.md).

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
├── Sandbox/
│   └── Sandbox.Game/              # composition root / sample application (13 demos)
├── Tests/                         # 14 xUnit test projects (Engine.*.Tests)
└── Assets/                        # Textures, Models, Fonts, Audio
```

A future `Editor/Engine.Editor` module is planned; all other modules above exist.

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
# interactive: opens the selected demo window (default showcase); close it to exit cleanly
dotnet run --project Sandbox/Sandbox.Game -- --demo=showcase
dotnet run --project Sandbox/Sandbox.Game -- --demo=lighting

# smoke mode: stop after N frames and exit with code 0
# (useful for automated lifecycle verification; does not test the window close button)
dotnet run --project Sandbox/Sandbox.Game -- --demo=physics --exit-after-frames=60
```

Available demos: `showcase`, `physics`, `stress`, `ui`, `3d`, `graybox`, `model`, `atlas`, `lighting`,
`snake`, `tetris`, `sensor`, `architecture` (see [`docs/demos.md`](docs/demos.md)).

## Documentation

- [`docs/project-context.md`](docs/project-context.md) — project background and confirmed decisions.
- [`docs/architecture/overview.md`](docs/architecture/overview.md) — layers, principles and module responsibilities.
- [`docs/architecture/module-dependencies.md`](docs/architecture/module-dependencies.md) — project reference graph and rules.
- [`docs/architecture/lifecycle.md`](docs/architecture/lifecycle.md) — initialization/shutdown order, ownership and game loop phases.
- [`docs/architecture/rendering.md`](docs/architecture/rendering.md) — rendering layers, graphics contracts and current 2D/3D/lighting/UI features.
- [`docs/architecture/decisions/`](docs/architecture/decisions/) — Architecture Decision Records (ADR-001…024).
- [`docs/phase-1-plan.md`](docs/phase-1-plan.md) — Phase 1 contract baseline, wave plan, and acceptance record.
- [`docs/phase-2-plan.md`](docs/phase-2-plan.md) — Phase 2 plan: Scene foundation and 2D rendering (implemented).
- [`docs/phase-3-plan.md`](docs/phase-3-plan.md) — Phase 3 plan: input system and interactive camera (accepted).
- [`docs/phase-4-plan.md`](docs/phase-4-plan.md) — Phase 4 plan: asset system — paths, cache, handles, texture assets (accepted).
- [`docs/phase-5-plan.md`](docs/phase-5-plan.md) — Phase 5 plan: sprite animation system and texture regions (accepted).
- [`docs/phase-6-plan.md`](docs/phase-6-plan.md) — Phase 6 plan: 2D physics via wrapped Aether.Physics2D (accepted).
- [`docs/phase-7-plan.md`](docs/phase-7-plan.md) — Phase 7 plan: audio via wrapped Silk.NET.OpenAL (accepted).
- [`docs/phase-8-plan.md`](docs/phase-8-plan.md) — Phase 8 plan: asset database and stable asset UUID `.meta` sidecars (paused/backlog).
- [`docs/demos.md`](docs/demos.md) — Sandbox capability demos and evaluation/verification notes.
- [`docs/visual-design-guide.md`](docs/visual-design-guide.md) — Sandbox "Field Instrument" visual style guide (machined-grey field, paper cards, 2 px ink outlines/hard shadows, rationed signal colors), references, tokens, components and themed demo rollout.
- [`docs/phase-9-plan.md`](docs/phase-9-plan.md) — Phase 9 plan: demo feedback iteration (contact events, screen-space helpers, render stats) (accepted).
- [`docs/phase-10-plan.md`](docs/phase-10-plan.md) — Phase 10 plan: text rendering, world-space labels, and UI system with screen-relative viewports (accepted).
- [`docs/phase-11-plan.md`](docs/phase-11-plan.md) — Phase 11 plan: 3D rendering foundation (accepted).
- [`docs/phase-12-plan.md`](docs/phase-12-plan.md) — Phase 12 plan: procedural prototype/graybox asset library (implemented; owner acceptance pending).
- [`docs/phase-13-plan.md`](docs/phase-13-plan.md) — Phase 13 plan: 3D rendering polish (MSAA/culling/alpha cutoff/tiling) and OBJ model import (implemented; owner acceptance pending).
- [`docs/phase-14-plan.md`](docs/phase-14-plan.md) — Phase 14 plan: 2D rendering optimization (accepted).
- [`docs/phase-15-plan.md`](docs/phase-15-plan.md) — Phase 15 plan: UI images, textured buttons, 9-slice and UI system optimization (Steps 1–4 implemented; awaiting acceptance).
- [`docs/phase-16-plan.md`](docs/phase-16-plan.md) — Phase 16 plan: 2D lighting via CPU lightmap, hard box/polygon shadows and culling (implemented; awaiting acceptance).
- [`docs/phase-17-plan.md`](docs/phase-17-plan.md) — Phase 17 plan: 2D feature completeness benchmarked against Nez + Godot-review prerequisites (Step 0 implemented; Steps 1–11 planned).
- [`docs/architecture/godot-architecture-review.md`](docs/architecture/godot-architecture-review.md) — Architecture review of Beryl against Godot engine design (findings integrated into the Phase 17 plan; no code changes).
- [`docs/sensor-visibility.md`](docs/sensor-visibility.md) — CPU 2D visibility queries and stealth/light gameplay sensor API (`Visibility2D`, `VisibilitySensor2D`, `VisibilitySensorSystem`).
- [`docs/procedural-assets.md`](docs/procedural-assets.md) — procedural texture/mesh/2D helper catalog and usage.
- [`docs/learning/phase-1-concepts.md`](docs/learning/phase-1-concepts.md) — knowledge/concepts needed for Phase 1.
- [`AGENTS.md`](AGENTS.md) — rules for contributors and AI agents.

## Roadmap

| Phase | Content | Status |
| --- | --- | --- |
| 0 | Architecture definition, repository bootstrap, documentation | Done |
| 1 | Engine Core + Platform window + OpenGL context + game loop + clear/present | Accepted on macOS |
| 2 | Component-based Scene, Transform hierarchy, `Renderer2D` batched 2D renderer | Accepted / 2B visual acceptance verified on macOS (`docs/phase-2-plan.md`) |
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
| 14 | 2D rendering optimization: camera culling, sorting/flip, texture atlas, texture-switch stats and `--demo=atlas` | Accepted (`docs/phase-14-plan.md`, ADR-019); at acceptance: 307 tests, all 8 demo smokes exit 0, atlas visual check verified |
| 15 | UI images/textured button states (Step 1), 9-slice (Step 2), UI performance (Step 3), demo/docs (Step 4) | Implemented (`docs/phase-15-plan.md`, ADR-020); Steps 1–4 complete, owner acceptance pending; ADR-021 hardening and ADR-022 P1 follow-up implemented; ADR-023 lighting preview |
| 16 | 2D lighting: CPU lightmap composite, colored `PointLight2D`s, hard shadows (`BoxOccluder2D` + editable `PolygonOccluder2D`/`Polygon2D`), camera/AABB light+occluder culling, `--demo=lighting` | Implemented (`docs/phase-16-plan.md`, ADR-024); owner acceptance pending; 366 tests at completion, all 9 demo smokes exit 0, lighting screenshot + mouse verification |
| Sensor | CPU gameplay visibility triggers: `Visibility2D`/`VisibilityQuery` raycast, line-of-sight and `ComputeVisibilityPolygon` visibility polygons, `VisibilityTarget2D` circle/box/polygon sampling, `VisibilitySensor2D` cone/full-circle sensors with `VisibilitySensorSystem` enter/exit events, `Renderer2D.DrawTriangle`, `--demo=sensor` smooth polygon visible/shadow overlay | Implemented (`docs/sensor-visibility.md`, ADR-025); 11 new Rendering tests (total 377 at the time), all 13 demo smokes exit 0, keyboard/screenshot verification |
| Architecture | Infinite-canvas node graph demo (`--demo=architecture`): 19 module nodes (18 Engine.* + Sandbox.Game) with key parts, 60 dependency edges matching `module-dependencies.md`, pan/zoom/drag/select, details inspector, minimap and F-fit | Implemented (Sandbox-only; no engine API/dependency changes); all 13 demo smokes exit 0, mouse/keyboard/screenshot verified |
| 17 | 2D feature completeness benchmarked against Nez + Godot-review architecture prerequisites | Step 0 implemented (`docs/phase-17-plan.md`, ADR-026; owner acceptance pending); Steps 1–11 planned (render target/material + post-processing, tilemaps + Tiled JSON, pathfinding, collision/spatial queries, scene serialization/prefabs, particles, tween/timer, Camera2D feel, audio/input depth, optional debug tooling); each step requires owner confirmation + ADR |
| 18+ | Remaining gaps: GPU 2D lighting/normal maps, scene transitions, line/trail rendering, glTF/skeletal 3D, editor | Backlog |

Milestone 1 is accepted only when the Sandbox builds, opens a window with an OpenGL 3.3 Core context, renders a configurable clear color through a controlled game loop, and shuts down deterministically.
