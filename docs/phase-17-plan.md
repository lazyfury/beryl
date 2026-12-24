# Phase 17 Plan — 2D Feature Completeness (Nez Benchmark)

**Status: In progress — Step 0 implemented (owner acceptance pending); Steps 1–11 planned.**
Scope, benchmark and tentative sequencing approved by the owner; architecture review findings from
[`godot-architecture-review.md`](architecture/godot-architecture-review.md) are integrated below
(see §2.1). Step 0 adds no new projects, packages or reference edges. Each remaining step starts
only after owner confirmation, and every architecture-changing step requires an ADR before
implementation.

## 1. Benchmark

Primary reference: [**Nez**](https://github.com/prime31/Nez) (MIT, C#, a feature-rich 2D framework
built on MonoGame/FNA). It was chosen because it is the closest open-source project to Beryl's
positioning: code-first, 2D-first, Scene/Entity/Component based, with a broad gameplay feature set
and no mandatory editor.

Nez is **not** a low-level engine benchmark: it delegates platform, OpenGL and asset pipelines to
MonoGame/FNA, while Beryl owns its own Platform/Graphics.OpenGL backend. For low-level items
(render targets, audio streaming, gamepad) use Raylib / MonoGame.Extended as secondary references.
Nez's `README.md` feature list is the comparison baseline (checked at planning time).

### 1.1 What Beryl already matches or leads

- Scene/Entity/Component model with cached Transform hierarchy.
- Batched 2D rendering: culling, sorting, flip, `SpriteAtlas`, texture-switch stats, blend modes.
- Sprite animation, 2D physics (Aether wrapper with contact events), WAV/OpenAL audio basics,
  text/UI with screen-relative viewports, images, textured buttons and 9-slice.
- 3D foundation (camera/mesh/depth/lit shader/OBJ import), 2D lighting (CPU lightmap + hard shadows),
  CPU gameplay visibility sensors/visibility polygons.

### 1.2 Main gaps identified against Nez

| Gap | Nez capability | Beryl status |
| --- | --- | --- |
| Render targets / post-processing | PostProcessor pipeline, render layers | No render-target/FBO contract (`Engine.Graphics` notes deferred) |
| Tilemaps | Tilemap support, Tiled import | Not present (Phase 14 backlog) |
| Pathfinding | A* and BFS | Not present |
| General collision/spatial queries | SpatialHash, AABB/circle/polygon overlap/triggers | Only `Visibility2D` raycasts + Aether physics; no engine query API |
| Scene serialization/prefabs | JSON/NSON/binary, polymorphic references | Not present (Phase 8 UUID/asset DB remains deferred) |
| Particles | Particle system + Particle Designer import | Not present (Phase 14 backlog) |
| Tweening / scheduling | Tween, `Core.schedule`, coroutines | Not present |
| Camera feel | Follow, bounds, shake, dead zone | Not present (Phase 14 backlog) |
| Audio depth | Mixer/buses, streaming, pooling | Single clip/source; no streaming/mixer |
| Input depth | Action mapping, gamepad, text input | Keyboard/mouse snapshot only |
| Debug tooling | Console, profiler, component inspector, physics debug | Renderer/UI stats only; no debug overlay |
| Camera/scene transitions | Scene transition system | Not present |

## 2. Scope and Non-Goals

In scope: the gap-closing features listed in §3, delivered step by step with tests and Sandbox demos,
plus the architecture prerequisites from the Godot review mapped in §2.1 (new Step 0 and expanded
ADR scopes inside existing steps).

Out of scope for Phase 17 (later phases or separate owner approval):

- GPU 2D lighting / normal maps / deferred lighting (follows once Step 1 render targets exist).
- Scene transition system, line/trail renderers, glTF/skeletal animation/3D shadows.
- Editor (`Engine.Editor`), ECS rewrite, networking, scripting.
- Phase 8 asset database / UUID `.meta` sidecars (still deferred; scene serialization uses paths;
  import pipeline/async loading decision is tracked in §6).
- Full Godot-style server/RID/command-buffer split, node tree, global singletons or reflection-first
  `Variant` object model (see `godot-architecture-review.md` §5).
- Headless/tools mode and full scene transition stack (tracked in §6).
- New NuGet packages by default. Any package (e.g. an in-game UI library) requires explicit approval.
- AI/Verlet libraries: game-level or already covered by Aether; not planned as engine modules.

### 2.1 Godot Architecture Review Integration (Overlap Check)

The Godot review found twelve items (F1–F12). The table below records where each is handled so
there is no duplicate work: existing Phase 17 steps are expanded where they already cover a finding,
new work is isolated as Step 0, and items outside Phase 17 are explicitly deferred.

| Review finding | Phase 17 disposition |
| --- | --- |
| F1 system scheduler / lifecycle propagation (High) | **Step 0 implemented** (ADR-026); not covered by the original plan (Step 7 only covers timers/tween) |
| F2 rendering submission / materials / render targets | Covered by **Step 1**; ADR scope expanded (material/uniform cache, target/viewport ownership, state restore; no full server/RID split now) |
| F3 scene model enable/visibility/query/events | **Step 0 implemented** minimal `Scene.IsPaused` + entity/component lifecycle events; groups/type-indexed query deferred if profiling justifies |
| F4 physics / gameplay geometry queries | Covered by **Step 4**; expanded to engine-native physics query facade, collision layers/masks, shared primitives |
| F5 asset pipeline / async loading / stable IDs | **Not Phase 17** — Phase 8 decision gate before editor; scene-scoped ownership policy folded into Step 5 ADR |
| F6 input actions / routing / focus | Covered by **Step 10**; expanded to input consumption result visible to gameplay and UI focus/keyboard navigation, additive contracts |
| F7 audio buses / streaming / pooling / positional | Covered by **Step 9** (already aligned) |
| F8 scene transitions / scene-scoped ownership | Transition system **deferred (§6)**; scene ownership/lifetime policy folded into Step 5 ADR |
| F9 serialization / editor metadata | Covered by **Step 5**; expanded to explicit component descriptors/metadata for future editor, no reflection/Variant |
| F10 gameplay visibility in `Engine.Rendering` | Covered by **Step 4 ADR** (evaluate moving/delegating to shared query layer; preserve compatibility) |
| F11 headless/tools mode | **Deferred (§6)**, not part of Phase 17 |
| F12 module granularity | Existing §4 cross-cutting requirements; add explicit new-module criteria |

## 3. Steps

Each step is independently buildable/testable and follows the existing Definition of Done: build
0 warnings, affected tests pass, `dotnet format` checks pass, demo smoke run exits 0, and docs/ADRs
are updated. The order below is the recommended dependency order; the owner may reorder or split
steps.

| Step | Content | New projects / edges (tentative) | Demo | Status |
| --- | --- | --- | --- | --- |
| 0 | Architecture prerequisites: system scheduler + scene lifecycle foundation (Godot review F1/F3) | none (existing `Engine.Scene` only) | existing demos regression | Implemented (owner acceptance pending) |
| 1 | RenderTarget/FBO + post-processing foundation | none (existing `Graphics`, `Graphics.OpenGL`, `Rendering`) | `--demo=post` | Planned |
| 2 | Tilemaps + Tiled JSON import | `Engine.Tilemaps` → `Assets, Graphics, Mathematics, Rendering, Scene` | `--demo=tilemap` | Planned |
| 3 | Grid pathfinding (A*/BFS) | `Engine.Navigation` (pure CPU; edges TBD) | integrated into tilemap demo | Planned |
| 4 | General 2D collision/spatial queries | placement TBD (candidate `Engine.Spatial` → `Mathematics`) | physics/sensor demo extension | Planned |
| 5 | Scene serialization + prefabs (path-based) | `Engine.Serialization` (edges/codec boundary TBD) | `--demo=serialization` | Planned |
| 6 | Particle system | `Engine.Particles` → `Assets, Graphics, Mathematics, Rendering, Scene` | `--demo=particles` | Planned |
| 7 | Tween/easing + scheduler/timers | none (extend `Engine.Animation` / `Engine.Core`) | showcase/UI integration | Planned |
| 8 | Camera2D feel | none (extend `Engine.Rendering`) | `--demo=camera` | Planned |
| 9 | Audio mixer/streaming/pooling/2D attenuation | none (extend `Engine.Audio` / `Engine.Audio.OpenAL`) | `--demo=audio` | Planned |
| 10 | Input: actions, gamepad, mouse capture, text input | none (extend `Engine.Input` / `Engine.Platform`) | `--demo=input` or UI extension | Planned |
| 11 | Debug tooling (optional/stretch) | Sandbox-first; module extraction TBD | TBD | Planned (optional) |

### Step 0 — System scheduling and scene lifecycle foundation (Godot review F1/F3) — Implemented

**Implemented (ADR-026):** `Engine.Scene` adds `SceneSystemPhase` (`FixedUpdate`,
`VariableUpdate`, `Render`), `SceneSystemContext`, `SceneSystemCallback`, `SceneSystemHandle` and
`SceneSystemScheduler` (phase/order dispatch with registration tie-break, enabled/run-when-paused,
mutation-safe snapshot, failure collection + original/aggregate rethrow, reentrancy/argument
validation). `Scene` adds `IsPaused`, `EntityCreated`/`EntityDestroyed` and
`ComponentAdded`/`ComponentRemoved` (explicit non-Transform components); `ShowcaseDemo` now
registers Physics (fixed) and SpriteAnimation (variable) through the scheduler. No project/package/
edge changes. 16 new Scene tests (Scene total 44); verification in §7.

- Context: `EngineRuntime` only calls `IApplication` hooks; every demo currently orders and advances
  systems manually. Step 7's `scheduler/timers` covers delayed/repeating tasks only and is **not**
  an engine-level per-frame system scheduler.
- ADR first: ordered systems with `Phase` (fixed update, variable update, render), `Order`,
  `Enabled`, deterministic tie-breaking, pause semantics (scene/system level), mutation-safe
  dispatch during entity/component/system changes, and failure behavior. Candidate placement:
  `Engine.Scene` or a small dedicated contract; composition root owns the scheduler instance so
  `Engine.Runtime` stays Scene-free unless a separate ADR approves an edge.
- Minimal scene model additions only where justified: scene active/paused state, entity/component
  lifecycle events (created/destroyed/added/removed) for system caches, and optional entity
  enabled/active flag; groups/type-indexed queries only if profiling shows full scans are hot.
- Migration: move existing demos/systems to the scheduler incrementally; preserve frame results and
  all existing demo behavior; keep deterministic order for content/creation ties.
- Tests: ordering across phases/orders, enabled/pause semantics, mutation during dispatch,
  lifecycle event delivery, failure isolation; existing tests unchanged.
- Dependency note: Step 1 (render target) has no scheduler dependency and may run in parallel with
  this ADR; it is recommended to land Step 0 before Steps 2, 5, 6, 7 and 8 add per-frame systems.
- ADR required (new scheduling contract and scene lifecycle semantics).

### Step 1 — RenderTarget/FBO + post-processing foundation

- `Engine.Graphics`: backend-agnostic render-target contract (`IRenderTarget` +
  `RenderTargetDescription`, RGBA color attachment, optional depth; exact API decided in the ADR),
  device create/bind APIs, validation and deterministic disposal.
- `Engine.Graphics.OpenGL`: FBO creation, texture color attachment, optional depth attachment,
  completeness check with diagnostics, binding/save/restore of framebuffer/viewport/scissor state.
- `Engine.Rendering`: allow `Renderer2D` (and the world pass) to render into a bound render target;
  full-screen post-process pass using an existing `IShader`/quad; at least one effect in the demo
  (tint/vignette/CRT). MSAA target resolve is deferred unless cheap.
- ADR also covers (Godot review F2): render-target/viewport ownership and state restoration,
  depth/MSAA scope, a CPU-side material/uniform cache strategy to avoid repeated string uniform
  lookups in hot paths, and which layer owns shared shaders/default textures. Keep the current
  immediate single-threaded model; no full RID/command-buffer split or render thread.
- Unlocks: GPU lighting, bloom/post effects, minimap, split screen, screenshots.
- Tests: contract/state validation with fake graphics device; renderer target validation;
  Sandbox `--demo=post` smoke + visual screenshot; FBO behavior verified on macOS.
- ADR required (new GPU contract + state/material ownership).

### Step 2 — Tilemaps + Tiled JSON import

- New `Engine.Tilemaps` project (tentative edges `Assets, Graphics, Mathematics, Rendering, Scene`).
- CPU tilemap data: multiple tile layers, tilesets with `TextureRegion` mapping, per-tile flip
  flags, optional animated tiles, object layers exposed as data.
- Tiled JSON loader using built-in `System.Text.Json` (no new package); validates version/fields/
  paths with clear errors; integrates with `AssetManager`/`TextureLoader` via the composition root.
- `TilemapRenderer`: viewport-limited tile range/chunk culling through `Renderer2D`, stats.
- Collision layers/object layers exported as data for Step 4 or physics consumption.
- Tests: JSON parsing fixtures (layers/tilesets/flips/errors), tile selection, culling counts;
  Sandbox `--demo=tilemap` (camera scroll, culling stats, HUD); smoke + screenshot.
- ADR required (new module and edges).

### Step 3 — Grid pathfinding (A*/BFS)

- Pure CPU module (candidate `Engine.Navigation`; no rendering/backend dependencies).
- Deterministic grid A* (4/8-neighbour option, walkability/cost delegate, stable tie-breaking),
  BFS flood fill/reachability, optional path smoothing if cheap.
- Tests: shortest path, obstacles, unreachable targets, determinism; integrated into the tilemap
  demo (click/hover goal to visualize path); no new packages.
- ADR required if a new project/edge is created.

### Step 4 — General 2D collision/spatial queries

- First decide module placement in an ADR: candidate pure `Engine.Spatial` (→ `Mathematics`) or an
  engine-native query facade over/alongside `Engine.Physics`; must not duplicate `Visibility2D`
  raycast logic or leak Aether types. `Visibility2D` may later delegate to shared primitives.
- Scope: AABB/circle/polygon shape overlap tests, raycast queries, reusable spatial hash/grid
  broadphase, overlap/raycast result structs; validation and deterministic iteration order.
- Fold in Godot review F4/F10: add collision layer/mask filtering and an engine-native physics
  query facade (shape/ray/overlap queries) without exposing Aether; decide in the ADR whether
  gameplay visibility (`Visibility2D`/`VisibilitySensor2D`/`VisibilitySensorSystem`) moves out of
  `Engine.Rendering` or delegates to the shared query layer, preserving public API compatibility.
- Tests: shape overlaps, ray/shape intersections, spatial hash query correctness, query filtering
  by layers/masks, visibility delegation equivalence; demo integration (e.g. highlighting query
  hits in physics/sensor demo).
- ADR required (module boundary, physics query facade and relationship to `Visibility2D`).

### Step 5 — Scene serialization + prefabs (path-based)

- Goal: save/load a `Scene` (entities, hierarchy, transforms, registered components) as JSON and
  instantiate prefabs; asset references are relative content paths, not UUIDs (Phase 8 remains
  deferred). Built-in `System.Text.Json`; no new package.
- Component codec ownership must be decided in the ADR: avoid `Engine.Serialization` referencing
  every gameplay module. Candidate: generic codec contract + explicit (non-reflection) registry;
  each component module registers its codec at the composition root or via a small leaf contract.
- Fold in Godot review F9/F8: define minimal explicit component descriptors/metadata (stable type
  name, defaults, validation) usable later by the editor/Inspector without reflection/Variant;
  define scene ownership and instance lifetime policy (who owns scene assets/handles, teardown on
  scene replace) so a later transition system can reuse it. Scene transition/stack itself stays
  out of scope (§6).
- Validation: deterministic ordering, unknown/missing component errors, path containment consistent
  with `AssetPath`; round-trip tests for hierarchy/transform/registered components; prefab
  instantiation tests; `--demo=serialization` save/load round trip.
- ADR required (module/codec boundary, metadata and scene ownership).

### Step 6 — Particle system

- New `Engine.Particles` project (tentative edges `Assets, Graphics, Mathematics, Rendering, Scene`).
- CPU particle simulation (seeded deterministic RNG, capacity/pooling, world/local simulation
  space), emitter component (rate/burst, lifetime, velocity/spread, gravity, size/color curves,
  texture/region, additive/alpha blend via `Renderer2D`), batched drawing inside the active pass.
- Tests: deterministic emission/lifetime/curve math, capacity limits, validation; Sandbox
  `--demo=particles` (multiple emitters, texture regions, additive blend, stats HUD); smoke +
  screenshot.
- ADR required (new module and edges).

### Step 7 — Tween/easing + scheduler/timers

- Tween/easing in `Engine.Animation` (no new project): easing library, tween for float/Vector2/
  Vector3/Color/Quaternion, sequence/repeat/yoyo, transform/property targets wired without
  reflection.
- Scheduler in `Engine.Core`: delayed/repeating tasks with cancellation, driven by `GameTime`
  (fixed vs variable semantics documented), deterministic tests with manual time source. This is
  **not** the per-frame system scheduler from Step 0; timer callbacks may be driven by systems
  registered there.
- Tests: easing endpoints/midpoints, tween completion/cancel/repeat, scheduler ordering/cancel;
  use in Sandbox UI/camera transitions; no new packages/edges.

### Step 8 — Camera2D feel

- Extend `Engine.Rendering` (input-free): smooth follow (exponential damping), world bounds
  clamping, dead zone, screen shake (deterministic noise), pixel-perfect snapping given
  pixels-per-unit; controller takes target position from caller (no Input dependency).
- Tests: follow convergence, clamp/dead-zone/shake/snap determinism; Sandbox `--demo=camera`
  (moving target, bounds, shake key, HUD); smoke + screenshot.

### Step 9 — Audio mixer/streaming/pooling/2D attenuation

- Extend `Engine.Audio` contracts + `Engine.Audio.OpenAL` implementation (no new package):
  mixer/buses with per-bus volume/mute, source pooling/acquire/release, streaming source for long
  audio (looping/queued buffers), listener position + 2D distance attenuation; main-thread update
  policy documented (no new background upload/decode threading in the first pass).
- `Engine.Audio` stays Scene/Rendering-free: attenuation/listener info passed via explicit
  parameters by the caller. Tests: gain/attenuation/clamp math, pooling, bus state, WAV streaming
  chunk logic; `--demo=audio` smoke (looping stream + pooled SFX) + existing audio tests.
- ADR required (audio contract expansion / streaming and thread ownership).

### Step 10 — Input: actions, gamepad, mouse capture, text input

- `Engine.Input` (pure): action map (`InputAction`/bindings, keys/mouse buttons/gamepad
  buttons/axes, dead zone, frame pressed/held/released, cancellation), gamepad state contracts,
  typed-character/text-input state; additive APIs with careful compatibility for existing
  `IInputState` fakes/tests.
- `Engine.Platform`: implement gamepad enumeration/state and text input via already-referenced
  `Silk.NET.Input`; mouse capture/cursor-mode contract in `IPlatformWindow` + runtime forwarding.
- Fold in Godot review F6: ADR defines input routing/consumption so UI handling can mark a pointer/
  key event consumed and gameplay actions suppress it; add UI focus/keyboard navigation where
  needed; avoid breaking existing `IInputState` fakes.
- Tests: action binding edge cases, dead zone, chords, frame reset, consumption routing, mock
  source; platform builds; gamepad hardware verification may be environment-limited and must be
  reported honestly.
- `--demo=input` or UI extension; smoke + screenshot; ADR required (contract expansion/routing).

### Step 11 — Debug tooling (optional/stretch)

- Sandbox-first debug overlay: frame timing/profiler, entity/component/render/physics stats, HUD
  toggle; then decide extraction to `Engine.Diagnostics` if reuse justifies it.
- Optional console commands and component inspector using the explicit Step 5 component
  descriptors/metadata (no reflection required), physics/collider debug drawing, scene reload/save
  hotkeys.
- Any third-party debug UI package is **not** assumed; requires owner approval and an ADR.
- Tests: profiler timing math/formatting/registered debug data; Sandbox smoke + screenshot.

## 4. Cross-Cutting Requirements

- New projects must be added to `Beryl.sln`, `docs/architecture/module-dependencies.md`,
  `docs/architecture/overview.md`, `README.md`, `project-context.md`, `AGENTS.md` and
  `Tests/Engine.Architecture.Tests` (exact allowed reference/package rules).
- Module creation criterion (Godot review F12): create a new project only for a real reusable
  boundary or backend boundary; otherwise extend an existing module. Do not add micro-projects for
  convenience (Phase 17 currently assumes new modules only where listed in §3).
- Existing constraints stay intact: no OpenGL/Silk types in public engine APIs, acyclic
  references, backend code only in `Engine.Graphics.OpenGL`/`Engine.Audio.OpenAL`/`Engine.Platform`,
  deterministic disposal, no new packages without approval.
- Keep rendering single-threaded and the context-owning thread rule; pure CPU work (parsing,
  pathfinding, visibility/spatial queries) should stay free of GPU/backend state so it can remain
  worker-safe later without changing public contracts.
- If a step touches a Godot-review architecture axis (F1–F12), record the decision in an ADR and
  update the integration map in §2.1 / review status.
- Demos must run through the standard composition root and exit 0 in `--exit-after-frames` smoke
  mode; visual/interactive checks are reported separately from automated tests.
- Update `docs/demos.md` whenever a demo is added or changed; record limitations and
  verification results honestly (executed vs not executed).

## 5. Open Decisions Before Implementation

1. ~~System scheduler placement/scope and scene lifecycle semantics~~ — resolved in ADR-026
   (Step 0 implemented); remaining follow-ups: entity enabled/active, groups/queries, `ISceneSystem`.
2. Render target contract shape, depth/MSAA scope and material/uniform ownership (Step 1 ADR; F2).
3. Tiled JSON vs optional TMX support; animated tiles in first pass? (Step 2 ADR).
4. Collision query module placement, physics query facade/layers and relationship with
   `Visibility2D`/`Engine.Physics` (Step 4 ADR; F4/F10).
5. Serialization codec contract/ownership, component metadata and scene ownership policy
   (Step 5 ADR; F5/F8/F9).
6. Audio streaming update model and thread ownership under the single-threaded rule (Step 9 ADR).
7. Input contract expansion, consumption routing and UI focus strategy compatible with existing
   `IInputState` test fakes (Step 10 ADR; F6).
8. Phase 8 asset pipeline/async loading/stable IDs decision before editor work (not Phase 17; F5).

## 6. Deferred / Follow-up Architecture Decisions

Not part of Phase 17 implementation; tracked for later phases:

- **Asset pipeline / Phase 8** (F5): stable asset IDs/UUID `.meta`, import artifacts, async load
  path separating CPU parse from context-thread upload, hot reload; decide before editor work.
- **Scene transition system** (F8): scene stack/change/transition effects built on Step 5 scene
  ownership/lifetime policy.
- **Headless/tools mode** (F11): no-window/no-OpenGL runtime device or server split for CI/tools
  and editor; requires display/rendering boundary redesign.
- **Submission/threading evolution** (F2): full server/RID command-buffer architecture or render
  thread only if editor, multiple windows/contexts or measured performance requires it.

## 7. Step 0 Verification (macOS, .NET SDK 10.0.405)

- `dotnet build Beryl.sln -c Release -warnaserror`: 0 warnings, 0 errors.
- `dotnet test`: 393 tests pass (Scene 44: existing 28 + 16 new scheduler/lifecycle tests; all other
  suites unchanged).
- Formatting: whitespace, style and analyzers checks pass.
- `--demo=showcase --exit-after-frames=60` smoke exits 0 (migrated systems run through the
  scheduler with unchanged behavior); existing demo smokes unaffected.
- ADR: `docs/architecture/decisions/ADR-026-scene-system-scheduler-and-lifecycle.md`.

Step 0 limitations carried forward: delegate-only registrations (no `ISceneSystem` interface yet);
most demos still invoke systems manually; pause only affects scheduler dispatch; entity/component
enable flags, groups and type-indexed queries deferred.
