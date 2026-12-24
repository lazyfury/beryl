# Module Dependencies

This document is the authoritative description of the project reference graph.
`AGENTS.md` states the rules; this file states the concrete edges.

## 1. Current Reference Graph

The authoritative edge list is the table in §1.1. A compact view of the current graph:

```
Sandbox.Game (composition root, Exe)
  → all Engine.* modules + both backends (OpenGL, Audio.OpenAL) — see §1.1

Layered engine edges:
  Engine.Runtime        → Core, Platform, Graphics, Input
  Engine.Rendering      → Graphics, Mathematics, Scene
  Engine.Text           → Assets, Core, Graphics, Mathematics, Rendering, Scene
  Engine.UI             → Core, Graphics, Input, Mathematics, Rendering, Text
  Engine.Animation      → Graphics, Rendering, Scene
  Engine.Procedural     → Assets, Graphics, Mathematics, Rendering, Scene
  Engine.Models         → Assets, Graphics, Mathematics, Rendering
  Engine.Physics        → Scene                                  (+ Aether.Physics2D)
  Engine.Audio          → Assets
  Engine.Audio.OpenAL   → Audio                                  (+ Silk.NET.OpenAL)
  Engine.Assets         → Graphics                               (+ StbImageSharp)
  Engine.Graphics.OpenGL→ Graphics, Platform                     (+ Silk.NET.OpenGL)
  Engine.Platform       → Core, Input, Mathematics               (+ Silk.NET.Windowing/Input)
  Engine.Graphics       → Core, Mathematics
  Engine.Core           → Mathematics

Leaf modules (no engine project refs): Engine.Mathematics, Engine.Scene, Engine.Input
```

### 1.1 Project references

| Project | References | Packages |
| --- | --- | --- |
| `Engine.Mathematics` | *(none)* | — |
| `Engine.Core` | `Engine.Mathematics` | — |
| `Engine.Platform` | `Engine.Core`, `Engine.Input`, `Engine.Mathematics` | `Silk.NET.Windowing`, `Silk.NET.Input` |
| `Engine.Graphics` | `Engine.Core`, `Engine.Mathematics` | — |
| `Engine.Graphics.OpenGL` | `Engine.Graphics`, `Engine.Platform` | `Silk.NET.OpenGL` |
| `Engine.Rendering` | `Engine.Graphics`, `Engine.Mathematics`, `Engine.Scene` | — |
| `Engine.Runtime` | `Engine.Core`, `Engine.Platform`, `Engine.Graphics`, `Engine.Input` | — |
| `Engine.Scene` | *(none)* | — |
| `Engine.Input` | *(none — uses `System.Numerics` directly)* | — |
| `Engine.Assets` | `Engine.Graphics` | `StbImageSharp` |
| `Engine.Animation` | `Engine.Graphics`, `Engine.Rendering`, `Engine.Scene` | — |
| `Engine.Physics` | `Engine.Scene` | `Aether.Physics2D` |
| `Engine.Audio` | `Engine.Assets` | — |
| `Engine.Audio.OpenAL` | `Engine.Audio` | `Silk.NET.OpenAL` |
| `Engine.Text` | `Engine.Assets`, `Engine.Core`, `Engine.Graphics`, `Engine.Mathematics`, `Engine.Rendering`, `Engine.Scene` | `StbTrueTypeSharp` |
| `Engine.UI` | `Engine.Core`, `Engine.Graphics`, `Engine.Input`, `Engine.Mathematics`, `Engine.Rendering`, `Engine.Text` | — |
| `Engine.Procedural` | `Engine.Assets`, `Engine.Graphics`, `Engine.Mathematics`, `Engine.Rendering`, `Engine.Scene` | — |
| `Engine.Models` | `Engine.Assets`, `Engine.Graphics`, `Engine.Mathematics`, `Engine.Rendering` | — |
| `Sandbox.Game` | `Engine.Animation`, `Engine.Assets`, `Engine.Audio`, `Engine.Audio.OpenAL`, `Engine.Core`, `Engine.Graphics`, `Engine.Graphics.OpenGL`, `Engine.Input`, `Engine.Physics`, `Engine.Models`, `Engine.Platform`, `Engine.Procedural`, `Engine.Rendering`, `Engine.Runtime`, `Engine.Scene`, `Engine.Text`, `Engine.UI` | — |
| `Tests/Engine.Core.Tests` | `Engine.Core` | xUnit test tooling |
| `Tests/Engine.Mathematics.Tests` | `Engine.Mathematics` | xUnit test tooling |
| `Tests/Engine.Scene.Tests` | `Engine.Scene` | xUnit test tooling |
| `Tests/Engine.Rendering.Tests` | `Engine.Core`, `Engine.Graphics`, `Engine.Mathematics`, `Engine.Rendering`, `Engine.Scene` | xUnit test tooling |
| `Tests/Engine.Assets.Tests` | `Engine.Assets`, `Engine.Graphics` | xUnit test tooling |
| `Tests/Engine.Input.Tests` | `Engine.Input` | xUnit test tooling |
| `Tests/Engine.Animation.Tests` | `Engine.Animation`, `Engine.Graphics`, `Engine.Mathematics`, `Engine.Rendering`, `Engine.Scene` | xUnit test tooling |
| `Tests/Engine.Physics.Tests` | `Engine.Physics`, `Engine.Scene` | xUnit test tooling |
| `Tests/Engine.Audio.Tests` | `Engine.Assets`, `Engine.Audio` | xUnit test tooling |
| `Tests/Engine.Text.Tests` | `Engine.Assets`, `Engine.Core`, `Engine.Graphics`, `Engine.Mathematics`, `Engine.Rendering`, `Engine.Scene`, `Engine.Text` | xUnit test tooling |
| `Tests/Engine.UI.Tests` | `Engine.Core`, `Engine.Graphics`, `Engine.Input`, `Engine.Mathematics`, `Engine.Rendering`, `Engine.Text`, `Engine.UI` | xUnit test tooling |
| `Tests/Engine.Procedural.Tests` | `Engine.Assets`, `Engine.Graphics`, `Engine.Mathematics`, `Engine.Procedural`, `Engine.Rendering`, `Engine.Scene` | xUnit test tooling |
| `Tests/Engine.Models.Tests` | `Engine.Assets`, `Engine.Graphics`, `Engine.Mathematics`, `Engine.Models`, `Engine.Rendering` | xUnit test tooling |
| `Tests/Engine.Architecture.Tests` | *(none — parses csproj files to enforce the dependency graph)* | xUnit test tooling |

### 1.2 Edges intentionally NOT present

| Forbidden edge | Reason |
| --- | --- |
| `Engine.Runtime` → `Engine.Graphics.OpenGL` | Runtime depends on abstractions only; the composition root injects the concrete backend. |
| `Engine.Graphics` → `Engine.Graphics.OpenGL` | Abstractions must not depend on an implementation. |
| `Engine.Core` → `Engine.Rendering` | Core knows nothing about rendering. |
| `Engine.Scene` → OpenGL / Platform | Scene state is backend-neutral. |
| `Engine.Core` / `Engine.Scene` / `Engine.Rendering` → `Engine.Input` | Lower/simulation/rendering layers stay input-free; the runtime coordinates input. |
| `Engine.Input` → backends / Silk.NET | Input contracts must stay backend-agnostic; only `Engine.Platform` references `Silk.NET.Input`. |
| `Engine.Rendering` → `Engine.Animation` | Rendering stays animation-free; animation systems write rendering data one-way. |
| `Engine.Physics` → Rendering / Core / Platform / OpenGL / Silk.NET | Physics is a CPU simulation module; Aether and all backend types stay internal to `Engine.Physics`. |
| `Engine.Rendering` / `Engine.Animation` / `Engine.Assets` / `Engine.Input` / `Engine.Core` / `Engine.Runtime` → `Engine.Physics` | Other modules stay physics-free; applications invoke `PhysicsSystem` directly. |
| `Engine.Audio` → Platform / Core / Rendering / Graphics / Scene / Silk.NET | Audio contracts stay backend-agnostic; only `Engine.Audio.OpenAL` references `Silk.NET.OpenAL`. |
| Other engine modules → `Engine.Audio` | Audio remains isolated; applications wire an `IAudioDevice` explicitly. |
| `Engine.UI` → `Engine.Scene` / OpenGL / Silk / Platform | UI is retained screen-space; world labels live in `Engine.Text` (Scene components). |
| `Engine.Text` / `Engine.UI` → OpenGL / Silk.NET / Platform | Text/UI contracts stay backend-agnostic; StbTrueTypeSharp stays internal to `Engine.Text`. |
| `Engine.Rendering` → `Engine.Text` / `Engine.UI` | Rendering stays text/UI-free; only additive `BeginScreen`/stats APIs are used by upper layers. |
| `Engine.Procedural` → backends / Silk / Platform / Core / Input | Procedural generators stay CPU/asset-contract only and use existing `Mesh`/`ImageData`/`SpriteRenderer` types. |
| `Engine.Models` → backends / Silk / Platform / Core / Scene / UI / Physics | Model import only owns `MeshAsset`/`ObjMeshLoader` over Assets/Graphics/Rendering contracts. |
| `Engine.Assets` → `Engine.Rendering` / `Engine.Models` | Assets stays contract/Gfx-only; `MeshAsset` lives in `Engine.Models`. |
| `Sandbox.Game` → `Silk.NET.OpenGL` *(directly)* | Game code must not call OpenGL; it only wires backend types. |
| any → `Sandbox.Game`, `Tests/*` | Leaves of the graph. |

## 2. Planned Edges (Future Modules)

Added only when the corresponding project is created in its milestone:

| Edge | Milestone | Note |
| --- | --- | --- |
| `Engine.Rendering` → `Engine.Scene` | Phase 2B — **added** | Reads Transform/`SpriteRenderer` data; Scene stays independent |
| `Engine.Runtime` → `Engine.Scene` | later | Only if/when the runtime integrates scene systems (not needed in 2B; Scene is composition-root owned) |
| `Engine.Scene` → `Engine.Core`, `Engine.Mathematics` | later | Only when the Scene API actually needs them (currently no refs) |
| `Engine.Assets` → `Engine.Graphics` | Phase 4 — **added** | `TextureAsset`/`TextureLoader` use `ITexture`/`IGraphicsDevice` contracts (ADR-008) |
| `Engine.Assets` → `Engine.Mathematics` | later | Only when asset APIs need shared math types |
| `Engine.Input` as separate project | Phase 3 — **added** | Backend-agnostic input contracts + `InputSystem`; no project refs (ADR-007) |
| `Engine.Platform` → `Engine.Input` | Phase 3 — **added** | Platform implements `SilkInputSource` exposed via `IPlatformWindow.CreateInputSource()` |
| `Engine.Runtime` → `Engine.Input` | Phase 3 — **added** | Runtime advances the injected input system after event processing |
| `Sandbox.Game` → `Engine.Input` | Phase 3 — **added** | Composition root owns the input source/system and shares `IInputState` with the app |
| `Engine.Animation` as separate project | Phase 5 — **added** | Sprite animation clips/animator/system (ADR-009) |
| `Engine.Animation` → `Engine.Scene`, `Engine.Rendering`, `Engine.Graphics` | Phase 5 — **added** | Component base + reads/writes `SpriteRenderer.SourceRegion`; uses `TextureRegion` |
| `Sandbox.Game` → `Engine.Animation` | Phase 5 — **added** | Demo drives `SpriteAnimationSystem` |
| `Engine.Physics` as separate project | Phase 6 — **added** | 2D physics components/system wrapping Aether.Physics2D 2.2.0 (ADR-010) |
| `Engine.Physics → Engine.Scene` | Phase 6 — **added** | Components derive from `Component`; system uses `Transform` |
| `Sandbox.Game → Engine.Physics` | Phase 6 — **added** | Demo creates bodies/colliders and steps physics in `OnFixedUpdate` |
| `Engine.Audio` as separate project | Phase 7 — **added** | Backend-agnostic clip/device/source contracts + WAV loader (ADR-011) |
| `Engine.Audio → Engine.Assets` | Phase 7 — **added** | `WavLoader : IAssetLoader<AudioClip>`; `AssetLoadException` |
| `Engine.Audio.OpenAL` as separate project | Phase 7 — **added** | OpenAL implementation wrapping `Silk.NET.OpenAL 2.23.0` |
| `Engine.Audio.OpenAL → Engine.Audio` | Phase 7 — **added** | Implements audio contracts; package only here |
| `Sandbox.Game` → `Engine.Audio`, `Engine.Audio.OpenAL` | Phase 7 — **added** | Composition root wires device/loader; demo plays tone on Space |
| `Engine.Models` as separate project | Phase 13 — **added** | `MeshAsset` + OBJ geometry parser/loader `ObjMeshLoader` (ADR-018) |
| `Engine.Models` → `Engine.Assets`, `Engine.Graphics`, `Engine.Mathematics`, `Engine.Rendering` | Phase 13 — **added** | Asset loader contract, graphics device, math, `Mesh`/`MeshVertex` |
| `Sandbox.Game` → `Engine.Models` | Phase 13 — **added** | `--demo=model` registers `ObjMeshLoader` and loads `Assets/Models/crate.obj` |
| `Engine.Procedural` as separate project | Phase 12 — **added** | Deterministic procedural textures/meshes/palette/2D quad helpers (ADR-017) |
| `Engine.Procedural` → `Engine.Assets`, `Engine.Graphics`, `Engine.Mathematics`, `Engine.Rendering`, `Engine.Scene` | Phase 12 — **added** | ImageData/TextureAsset, IGraphicsDevice, Color, Mesh/SpriteRenderer, Scene quad helper |
| `Sandbox.Game` → `Engine.Procedural` | Phase 12 — **added** | `--demo=graybox` procedural prototype/graybox demo |
| `Engine.Text` as separate project | Phase 10 — **added** | Font assets, text layout, glyph atlas/text renderer, world-space `TextLabel` (ADR-014) |
| `Engine.Text` → `Engine.Assets`, `Engine.Core`, `Engine.Graphics`, `Engine.Mathematics`, `Engine.Rendering`, `Engine.Scene` | Phase 10 — **added** | Font loader, atlas rendering via Renderer2D, world label component |
| `Engine.UI` as separate project | Phase 10 — **added** | Retained UI tree, screen-relative viewports, panels/labels/buttons, input (ADR-015) |
| `Engine.UI` → `Engine.Core`, `Engine.Graphics`, `Engine.Input`, `Engine.Mathematics`, `Engine.Rendering`, `Engine.Text` | Phase 10 — **added** | UI layout/render/input; must not reference `Engine.Scene` |
| `Sandbox.Game` → `Engine.Text`, `Engine.UI` | Phase 10 — **added** | `--demo=ui` world labels + anchored viewports + buttons |
| `Engine.Editor` → `Engine.Runtime`, backends | later | Composition root for the editor |
| `Engine.Tilemaps` as separate project | Phase 17 Step 2 (planned) | Tilemap data + Tiled JSON import/rendering; tentative refs `Assets, Graphics, Mathematics, Rendering, Scene`; **not created** |
| `Engine.Navigation` as separate project | Phase 17 Step 3 (planned) | Pure CPU grid A*/BFS; tentative refs TBD; **not created** |
| `Engine.Spatial` as separate project | Phase 17 Step 4 (planned) | Candidate module for 2D shape overlap/raycast + spatial hash; placement TBD; **not created** |
| `Engine.Serialization` as separate project | Phase 17 Step 5 (planned) | Scene save/load + prefabs (path-based, no UUIDs); edges/codec boundary TBD; **not created** |
| `Engine.Particles` as separate project | Phase 17 Step 6 (planned) | CPU particle simulation + batched rendering; tentative refs `Assets, Graphics, Mathematics, Rendering, Scene`; **not created** |
| `Sandbox.Game` → Phase 17 modules | Phase 17 (planned) | Composition-root references added per step when the project is created |

None of the Phase 17 projects or edges exist yet. Creating one requires updating this document,
`Engine.Architecture.Tests`, the solution file and the relevant ADR.

## 3. Layering Rules

1. **Downward only.** Higher layers depend on lower layers; never the reverse.
2. **Backends are leaves** (except for contracts they implement).
3. **Game/sandbox is the composition root**: it may reference concrete backends, nothing references it.
4. **Mathematics is the foundation** and depends on no engine module.
5. **No circular references**, direct or transitive.
6. **One owner per module**, and public contracts are coordinated by the architecture owner before parallel implementation.

## 4. Notes on Deviations from the Initial Bootstrap Draft

The bootstrap instructions proposed `Engine.Runtime → Engine.Graphics.OpenGL` and `Engine.Runtime → Engine.Scene`. The implementation deviates deliberately and per the later "Dependency Architecture" task:

1. **`Engine.Runtime` does not reference `Engine.Graphics.OpenGL`.** The task requires the runtime to depend on abstractions, with `Sandbox.Game` acting as composition root. This keeps the runtime testable and backend-agnostic. If a separate bootstrap project is introduced later, the OpenGL reference moves there.
2. **`Engine.Scene` did not exist at bootstrap.** Per "create projects incrementally", the project and its references were deferred and added in Phase 2A (with no project references).
3. **`Engine.Runtime` directly references `Engine.Graphics`** so it can talk to graphics contracts when coordinating render (this is an abstraction, not a backend).
4. **`Sandbox.Game` references `Engine.Platform` and `Engine.Graphics.OpenGL`** so it can construct the window and the OpenGL backend and inject them into the runtime.
5. **`Directory.Build.props` is the single source of truth for `TargetFramework`, `Nullable` and `ImplicitUsings`.** Individual `.csproj` files omit them.
6. **`Directory.Packages.props` centralizes test tooling versions too.** With Central Package Management enabled, every `PackageReference` must be versionless and declared there.

## 5. Verifying the Reference Graph

- `dotnet build` fails on missing references; circular references are rejected by MSBuild at evaluation time.
- To audit the graph, inspect `.csproj` `<ProjectReference>` items (`rg "ProjectReference" --glob '*.csproj'`) or run:

```bash
dotnet list Beryl.sln reference
```

- `Tests/Engine.Architecture.Tests` asserts the exact allowed project references/package ownership,
  no cycles, all projects are in `Beryl.sln`, and composition-root/test boundaries; CI
  (`.github/workflows/ci.yml`) runs these tests together with Release build/tests and format checks.

## 6. Phase 1 Contract Notes (Wave 1)

No project references were added or removed by the Wave 1 contracts:

- `Engine.Platform` defines `IPlatformWindow` and `IGraphicsContext`; the Silk.NET window + context
  implementation stays internal to `Engine.Platform`.
- `Engine.Graphics.OpenGL` consumes `Engine.Graphics.IGraphicsDevice` and
  `Engine.Platform.IGraphicsContext` (its existing references).
- `Engine.Runtime` consumes `Engine.Platform.IPlatformWindow`, `Engine.Graphics.IGraphicsDevice`,
  `Engine.Core.*`, and owns no concrete backend (ADR-004).
- `Sandbox.Game` is the composition root that constructs the concrete window and OpenGL device and
  disposes them in reverse order.

Authority for the Phase 1 API surface is `docs/phase-1-plan.md` plus the XML-documented source files.

### Phase 2A note (Scene)

- `Engine.Scene` was created in Phase 2A with no project references (uses `System.Numerics` directly).
- No existing edges changed; `Engine.Scene` is a leaf module and must never reference OpenGL/Platform/Rendering.

### Phase 2B note (2D rendering + assets)

- Added `Engine.Rendering → Engine.Scene` (rendering reads transforms and `SpriteRenderer` components).
- Created `Engine.Assets` with the owner-approved `StbImageSharp` package reference (no engine project refs yet).
- `Sandbox.Game` now references `Engine.Assets`, `Engine.Rendering`, `Engine.Scene` in addition to its backends.
- `Engine.Runtime` still does **not** reference `Engine.Scene`; the composition root owns the scene and
  passes it to the application. `IApplication` gained `OnRender(GameTime)` for the render phase.
- Added test projects `Tests/Engine.Rendering.Tests` and `Tests/Engine.Assets.Tests`.
- No forbidden edges were introduced; `Engine.Scene` and `Engine.Graphics` still have no backend refs.

### Phase 3 note (input)

- Created `Engine.Input` (no project references; uses `System.Numerics` directly): `Key`, `MouseButton`,
  `IInputSource`, `IInputState`, `IInputSystem`, `InputSystem`.
- Added `Engine.Platform → Engine.Input` (Platform implements `SilkInputSource` and exposes it via
  `IPlatformWindow.CreateInputSource()`), `Engine.Runtime → Engine.Input` (the runtime advances the injected
  input system in `ProcessEvents()` after `DoEvents()`), and `Sandbox.Game → Engine.Input`.
- No new packages: `Silk.NET.Input 2.23.0` was already referenced by `Engine.Platform`.
- `Engine.Core`, `Engine.Scene`, `Engine.Rendering`, `Engine.Graphics` and `Engine.Assets` remain input-free;
  no backend types leak into `Engine.Input`.
- Added test project `Tests/Engine.Input.Tests`.

### Phase 4 note (assets)

- Added `Engine.Assets → Engine.Graphics` for `TextureAsset`/`TextureLoader` (`ITexture`,
  `IGraphicsDevice`, `TextureDescription`); ADR-008 accepted and implemented.
- `Engine.Assets` stays free of `Engine.Core`, `Engine.Platform`, `Engine.Rendering`, `Engine.Scene`,
  OpenGL and Silk.NET references; no new packages. `Engine.Assets` and `Tests/Engine.Assets.Tests`
  reference `Engine.Graphics` only.
- Asset identity is `(Type, AssetPath)`; no global UUIDs were added (editor GUIDs deferred to the
  serialization/editor phase per ADR-008).

### Phase 14 + Phase 16 note (2D rendering optimization and 2D lighting)

- No new projects, packages or reference edges were added.
- Phase 14 added culling/sorting/flip/atlas/statistics in `Engine.Rendering`/`Engine.Assets`.
- Phase 16 added `Engine.Mathematics.Polygon2D`, `PointLight2D`, `BoxOccluder2D`,
  `PolygonOccluder2D`, `Lighting2DRenderer`/`Lighting2DStats` in existing modules and
  `BlendMode.Multiply` in `Engine.Graphics`/`Engine.Graphics.OpenGL`; `--demo=lighting` uses existing
  `Sandbox.Game` references. Review hardening changed behavior/docs only, not the graph.
- Arcade demos `--demo=snake`/`--demo=tetris` add only `Sandbox.Game/Demos` files; no edges/packages.
- Gameplay visibility sensors (ADR-025) add `Engine.Rendering` types/tests plus
  `Sandbox/Sandbox.Game/Demos/SensorDemo.cs`; no edges/packages.
- Architecture graph demo (`--demo=architecture`) adds only `Sandbox.Game/Demos` files; no edges/packages.

### Phase 15 note (UI images/9-slice/optimization)

- No new projects, packages or reference edges: additive `Engine.UI` types/behavior only
  (`UIImage`, `UIButton` state textures/regions, `UINineSliceImage`, `UISystem` draw forwarding). `Engine.UI` still does
  not reference `Engine.Scene`, `Engine.Graphics.OpenGL`, Silk.NET or `Engine.Platform`.

### Phase 13 note (3D polish + OBJ model import)

- Additive contracts only in `Engine.Graphics`/`Engine.Platform`/`Engine.Assets`/`Engine.Rendering`
  (culling, `SetUniform(Vector2)`, MSAA `WindowOptions.SampleCount`, `TextureLoader` wrap,
  `CullMode`/`MeshRenderer` material props/`Renderer3D` shader+culling).
- Created `Engine.Models` with `MeshAsset`/`ObjMeshLoader` (no packages) with edges to `Assets`,
  `Graphics`, `Mathematics`, `Rendering`; `Sandbox.Game → Engine.Models`; new
  `Tests/Engine.Models.Tests`; sample `Assets/Models/crate.obj`; `--demo=model`; ADR-018 accepted.
- `Engine.Assets` still has no Rendering/Models/backend reference; `Engine.Rendering` stays
  asset-free; no new NuGet packages; graph remains acyclic.

### Phase 12 note (procedural prototype/graybox assets)

- Created `Engine.Procedural` at `Engine/Engine.Procedural` with edges to `Engine.Assets`,
  `Engine.Graphics`, `Engine.Mathematics`, `Engine.Rendering`, `Engine.Scene`; `Sandbox.Game →
  Engine.Procedural`; new `Tests/Engine.Procedural.Tests`; ADR-017 accepted and implemented.
- No new packages/backends/file pipeline; runtime-only generation (offline exporter deferred);
  `docs/procedural-assets.md` catalog; no existing APIs changed.

### Phase 11 note (3D rendering foundation)

- No new projects, packages or reference edges: additive `Engine.Graphics` members
  (`IGraphicsDevice.EnableDepthTest(bool)`, `Clear` also clears depth, `IShader.SetUniform(string,
  float/Vector3)`) + OpenGL implementations; additive `Engine.Rendering` 3D types (`Camera3D`, `Mesh`,
  `MeshVertex`, `MeshRenderer`, `Renderer3D`, `Renderer3DStats`) and `Renderer2D` depth-disable calls;
  Sandbox `IDemo.OnRender3D` + `--demo=3d`; ADR-016 accepted and implemented.

### Phase 10 note (text + UI)

- Added package `StbTrueTypeSharp 1.26.13` (only `Engine.Text`) and modules `Engine.Text`/`Engine.UI`
  with edges listed above; additive `Renderer2D.BeginScreen`, `IGraphicsDevice.SetScissor/ResetScissor`,
  and `ITexture.UpdateRegion` (+ OpenGL implementations); new tests `Tests/Engine.Text.Tests` and
  `Tests/Engine.UI.Tests`; ADR-014/ADR-015 accepted and implemented.
- No runtime/OpenGL/Silk dependencies in Text/UI; `Engine.Rendering` stays Text/UI-free; OFL font
  asset `Assets/Fonts/Lato-Regular.ttf` + `OFL.txt` copied to Sandbox output.

### Phase 9 note (demo feedback iteration)

- Additive APIs only; no new projects, packages or reference edges: `Engine.Physics` gained
  `PhysicsContact` + `PhysicsSystem.ContactBegun`/`ContactEnded`; `Engine.Rendering` gained
  `Camera2D.ScreenToWorld`/`WorldToScreen` and `Renderer2DStats`/`Renderer2D.Stats`. `Sandbox.Game`
  demo code updated (viewport provider from `IPlatformWindow.Size`, click-spawn, contact tone, render
  stats logging). ADR-013 accepted and implemented.

### Phase 8 proposal (asset database — paused/deferred)

- Paused pending demo/capability evaluation (`docs/demos.md`); no edges/packages changed by the
  proposal. If resumed: `AssetId`, `AssetDatabase`, `AssetDatabaseException` in `Engine.Assets` using
  BCL `System.Text.Json`/`Guid`, `.meta` sidecars and `Assets` content root in Sandbox
  (ADR-012 / `docs/phase-8-plan.md`).

### Phase 7 note (audio)

- Created `Engine.Audio` (refs `Engine.Assets` only) and `Engine.Audio.OpenAL` (refs `Engine.Audio` +
  pinned `Silk.NET.OpenAL 2.23.0` MIT package); added `Sandbox.Game → Engine.Audio,
  Engine.Audio.OpenAL` and `Tests/Engine.Audio.Tests` (refs Audio, Assets); ADR-011 accepted and
  implemented.
- `Engine.Audio` exposes no Silk/native types; `Engine.Runtime`, `Engine.Core`, `Engine.Platform`,
  `Engine.Rendering`, `Engine.Graphics`, `Engine.Scene`, `Engine.Animation`, `Engine.Physics` stay
  audio-free; no `Runtime → Audio` edge. Release packaging should bundle OpenAL Soft per platform
  (see ADR-011); Phase 7 uses system OpenAL with silent fallback.

### Phase 6 note (2D physics)

- Created `Engine.Physics` referencing `Engine.Scene` and pinned `Aether.Physics2D 2.2.0` (pure managed,
  MS-PL, wrapped behind engine types); added `Sandbox.Game → Engine.Physics` and
  `Tests/Engine.Physics.Tests` (refs Physics, Scene); ADR-010 accepted and implemented.
- `Engine.Rendering`, `Engine.Animation`, `Engine.Assets`, `Engine.Input`, `Engine.Graphics`,
  `Engine.Core` and `Engine.Runtime` stay physics-free; no `nkast.Aether.*` types appear in public APIs;
  no other new packages.

### Phase 5 note (sprite animation)

- Created `Engine.Animation` (refs `Engine.Scene`, `Engine.Rendering`, `Engine.Graphics`); added
  `Sandbox.Game → Engine.Animation` and `Tests/Engine.Animation.Tests` (refs Animation, Graphics,
  Mathematics, Rendering, Scene); ADR-009 accepted and implemented.
- `Engine.Rendering` stays animation-free (only gained `TextureRegion` usage via `SpriteRenderer.SourceRegion`
  and the `Renderer2D` region overload); `Engine.Scene`, `Engine.Core`, `Engine.Input`, `Engine.Assets`,
  `Engine.Graphics` remain animation-free; no new packages.

## 7. Package Version Policy

- All Silk.NET packages must share the same version (currently `2.23.0`).
- Versions are pinned centrally in `Directory.Packages.props`.
- Upgrading Silk.NET or any other dependency requires:
  1. Build on all three desktop platforms.
  2. Runtime verification when graphics are involved.
  3. An ADR or an explicit note in the task report if the change is significant.
- Prefer stable releases; no pre-release packages without approval.
