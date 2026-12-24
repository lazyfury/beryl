# Architecture Review — Beryl against Godot Engine

**Status: Review completed; findings integrated into Phase 17 plan.** No engine code or architecture
decisions changed. The integration map in [`../phase-17-plan.md`](../phase-17-plan.md) §2.1 records
where each finding is handled (new Step 0 for F1/F3, expanded scopes in Steps 1/4/5/9/10, deferred
items in §6). This document remains a read-only architectural assessment of the current Beryl
implementation, using the engine portion of [Godot](https://github.com/godotengine/godot) (MIT) as a
reference. Findings are proposals for owner discussion; any resulting architecture change still
needs an ADR and owner approval.

## 1. Scope and Method

Reviewed materials:

- `docs/project-context.md`, `docs/architecture/overview.md`,
  `docs/architecture/module-dependencies.md`, `docs/architecture/lifecycle.md`,
  `docs/architecture/rendering.md`, `docs/phase-17-plan.md`.
- Key implementation files: `Engine.Scene` (`Scene`, `Entity`, `Component`, `Transform`),
  `Engine.Core` (`GameLoop`, `IApplication`), `Engine.Runtime` (`EngineRuntime`),
  `Engine.Graphics` (`IGraphicsDevice`), `Engine.Rendering` (`Renderer2D`, `Renderer3D`,
  `Camera2D`), `Engine.Assets` (`AssetManager`), and the module reference graph.

Godot is used as a **design reference, not a parity target**. Godot is much larger and deliberately
uses different choices in several places (node composition, `Object`/`Variant` reflection,
singleton-style servers). The useful comparison is how Godot separates concerns across engine
layers, and which of those separations Beryl will need as it grows toward more systems and an editor.

### 1.1 Godot engine layers (summary)

| Layer | Godot concepts | Purpose |
| --- | --- | --- |
| Core | `Object`, `RefCounted`, `Resource`, `Variant`, math/containers, `StringName` | Generic object/resource model, serialization and editor metadata |
| Servers | `RenderingServer`, `PhysicsServer2D/3D`, `AudioServer`, `DisplayServer`, input | Opaque, backend-facing APIs using `RID` handles; decouple scene from implementation |
| Scene | `Node`, `SceneTree`, `PackedScene`, signals/groups, process modes | Composition tree, lifecycle propagation, saving/instancing, pause/groups |
| Resources | `ResourceLoader`/`ResourceSaver`, import pipeline, UIDs, threaded loading | Content identity, caching, import artifacts, async load |
| Platform / Main | OS/display drivers, main loop, project settings, headless/tools mode | Bootstrapping, platform services, editor/runtime sharing |
| Modules / Editor | optional modules, GDExtension, editor built on the same engine | Extensibility and tooling |

### 1.2 Beryl layers (current)

```
Engine.Core / Engine.Mathematics / Engine.Graphics / Engine.Platform / Engine.Input  (leaves/abstractions)
        ↑
Engine.Scene / Engine.Assets / Engine.Audio / Engine.Animation / Engine.Physics
        ↑
Engine.Rendering / Engine.Text / Engine.UI / Engine.Procedural / Engine.Models
        ↑
Engine.Runtime  (loop + application hooks; no Scene/Rendering dependency)
        ↑
Sandbox.Game (composition root; wires concrete backends, owns Scene and renderers)
```

This layering is already clear and enforced by `Tests/Engine.Architecture.Tests` and CI.

## 2. Overall Assessment

### Strengths worth keeping

1. **Explicit dependency graph with automated enforcement.** The module graph is documented and
   tested; backends are leaves; no OpenGL/Silk types leak into public engine APIs. This is stronger
   enforcement than most small engines have.
2. **Deterministic ownership and lifecycle.** The composition root owns window/device/managers,
   resources are disposed before context destruction, and disposal paths are error-aggregated. This
   is a deliberate and well-documented alternative to Godot's `RefCounted`/RID lifetime model.
3. **Backend isolation.** `Engine.Graphics`/`Engine.Graphics.OpenGL` and
   `Engine.Audio`/`Engine.Audio.OpenAL` keep backend types out of public APIs; Godot's server/RID
   boundary serves a similar purpose.
4. **Testable CPU-first core.** Fixed-step `GameLoop`, `Transform` caches, physics wrappers,
   layout/atlas/lighting/visibility logic all have deterministic unit tests; the Sandbox smoke demos
   make runtime verification repeatable.
5. **Incremental, verifiable delivery.** Phase plans and ADRs make trade-offs explicit. This is the
   right process to keep while tackling the Phase 17 feature set.

### What Godot highlights as missing or risky

| # | Finding | Godot reference | Severity | Suggested horizon |
| --- | --- | --- | --- | --- |
| F1 | No engine-level system scheduler / lifecycle propagation | `SceneTree` process/pause/priority, node enter/exit/ready, groups | **High** | Before Phase 17 steps add many systems |
| F2 | Rendering is immediate and monolithic: no render targets, material/uniform contract, or submission boundary | `RenderingServer` + `RenderingDevice`, materials/resources, render targets | Medium-High | Phase 17 Step 1 ADR |
| F3 | Scene model lacks enable/visibility/group/query support and lifecycle notifications | `Node` visibility/process mode/groups, signals | Medium | Phase 17/18 |
| F4 | Physics query/filtering is thin; visibility raycasting lives separately in Rendering | `PhysicsServer2D` bodies/areas, collision layers/masks, queries | Medium-High | Phase 17 Step 4 |
| F5 | Asset pipeline lacks import pipeline, stable IDs, async loading, scene-scoped lifetime | `ResourceLoader`/`ResourceSaver`, import pipeline, UIDs, threaded load | Medium | Before editor; Phase 8 decision |
| F6 | Input has no action mapping, event routing/consumption, focus or gamepad/text support | `InputMap`, `InputEvent` propagation, UI focus | Medium | Phase 17 Step 10 |
| F7 | Audio has no buses, streaming, pooling or positional attenuation | `AudioServer` buses/effects, positional `AudioStreamPlayer` | Medium | Phase 17 Step 9 |
| F8 | No scene change/transition stack or scene-scoped resource ownership | `SceneTree.change_scene`, autoload/root, scene-local resources | Medium | Phase 17/18 |
| F9 | No serialization/editor metadata contract; future editor has no property model | `Object` property metadata, `PackedScene`, `ResourceSaver` | Medium | Phase 17 Step 5 |
| F10 | Gameplay visibility/collision-adjacent logic lives in `Engine.Rendering` | Physics/visibility queries owned by simulation servers, not renderer | Low-Medium | Decide in Phase 17 Step 4 |
| F11 | No headless/tools mode; runtime always needs a real window + GL context | `DisplayServer` headless, `--headless`, tools mode | Low | Future tooling/CI |
| F12 | Module granularity is very fine (18 projects; Phase 17 may add up to 5) | Godot groups features into core/servers/scene/modules | Low-Medium | Enforce new-module criteria per step |

## 3. Detailed Findings

### F1 — System scheduling and scene lifecycle (High)

**Observed in Beryl.** `EngineRuntime` only invokes `IApplication` hooks (`OnStart`, `OnFixedUpdate`,
`OnUpdate`, `OnRender`, `OnStop`). Systems are advanced manually by each demo/application in an order
it chooses: e.g. `PhysicsSystem.Step(scene, dt)` in `OnFixedUpdate`, `SpriteAnimationSystem.Update`
and `UISystem` in `OnUpdate`, and render passes in `OnRender`. `Engine.Scene` has component
attach/detach hooks but no scene-level system registry, paused state, priority, or scene lifecycle
events.

**Godot contrast.** `SceneTree` propagates `_process` / `_physics_process` according to process
modes and priority, supports pausing the tree, groups, and node enter/exit-tree notifications. Scene
systems and gameplay code do not each invent their own frame order.

**Risk.** Every new system (tween/scheduler, particles, navigation, serialization, AI/scripting,
editor) adds ordering work to every application. Pause, fixed-vs-variable update, deterministic
order, and safe add/remove during iteration will drift or be implemented inconsistently. This is the
highest-leverage architectural gap.

**Recommendation.** Introduce an explicit scheduler contract rather than changing the runtime's
dependency surface casually:

- Define ordered systems with `Phase` (fixed update, variable update, render), `Order`, `Enabled`,
  and deterministic tie-breaking. Start it in `Engine.Scene` (pure CPU) or a small
  `Engine.Scheduling`-style contract, and let the composition root own the instance, calling it from
  `IApplication.OnFixedUpdate`/`OnUpdate` (or wire an optional scheduler through runtime without
  forcing `Engine.Runtime → Engine.Scene`).
- Add scene lifecycle notifications (entity created/destroyed, component added/removed) for systems
  that cache data; keep iteration mutation-safe.
- Define pause semantics explicitly (per-system or scene-level) and document whether pause stops
  fixed update, variable update, or both.
- Add tests for ordering, pause, mutation during dispatch, and failure isolation before migrating
  existing systems.

Do not add a Godot-style node tree or global singleton manager to solve this; the component-based
model (ADR-002) is valid.

### F2 — Rendering submission, materials and render targets (Medium-High)

**Observed in Beryl.** Renderers (`Renderer2D`, `Renderer3D`, `Lighting2DRenderer`, `TextRenderer`)
own their GPU resources (`IShader`, buffers, VAOs, white textures, atlas/lightmap textures) directly
and issue immediate calls through a broad `IGraphicsDevice` (resource creation, state changes,
`DrawIndexed`, `Clear`, `Present`). Shader uniforms are set by string name; `Renderer3D` caches
material/texture state and owns a hardcoded default lit shader. There is no render-target/FBO
contract; `BlendMode.Multiply` composites lightmaps directly into the default framebuffer. This is
an accepted single-threaded milestone design (ADR-003/ADR-006/ADR-024) and works at current scale.

**Godot contrast.** `RenderingServer` exposes opaque resource IDs (`RID`) and scene-facing APIs;
`RenderingDevice` owns low-level GPU resources, pipelines/framebuffers and command submission. The
scene does not own GPU handles, and rendering can be decoupled from window creation (headless).

**Risk.** As materials, post-processing, multiple viewports/render targets, editor previews, and
possibly a render thread arrive, the current all-in-one device contract and resource ownership in
renderer objects will be hard to evolve. String-keyed uniforms and hardcoded shaders make per-object
materials and editor previews awkward.

**Recommendation.**

- Keep the current immediate model for now; do **not** jump to a full RID/command-buffer system.
- Phase 17 Step 1 should define render-target/viewport ownership and state restore carefully
  (`FBO binding`, viewport, scissor, depth, MSAA resolve policy), and introduce a small CPU-side
  material/uniform cache to replace repeated string lookups in hot paths.
- Split `IGraphicsDevice` conceptually (resource factory vs render state/draw vs present/clear) if
  its method set keeps growing; introduce an ADR for submission/threading only when an editor,
  multiple windows, or a render thread requires it.
- Keep renderer-owned GPU resources deterministic, but document which layer owns shared resources
  (e.g. shader cache, default textures) before post-processing and multi-pass rendering arrive.

### F3 — Scene model expressiveness (Medium)

**Observed in Beryl.** Entities have stable ids, names, required `Transform`, ordered components and
component attach/detach hooks. `Scene` owns entities and destroys hierarchies; `GetComponent<T>` is
a linear scan; there is no entity enabled/visibility flag, tag/group, scene pause/active state, or
type-indexed query. Systems iterate `scene.Entities` and filter by component type.

**Godot contrast.** Nodes carry visibility, process mode, groups, signals, and parent/child tree
lifecycle; `SceneTree` can pause whole subtrees and query groups.

**Risk.** Fine at 2,800 entities, but systems that run each frame (and editor queries later) will
increasingly pay for full scans; gameplay code will invent incompatible enabled/pause conventions.

**Recommendation.** Add minimal, explicit features only when needed:

- A scene-level or entity-level active/enabled flag with documented effect on systems (likely
  Phase 17 scheduler work).
- Optional component-type query cache or groups/tags if profiling shows full scans are hot.
- Scene events (`EntityCreated`, `EntityDestroyed`, `ComponentAdded`, `ComponentRemoved`) for
  systems that maintain caches; `PhysicsSystem` already maintains its own dictionary and could
  benefit from a consistent pattern.
- Avoid generic reflection-heavy property bags until serialization/editor metadata (F9) is designed.

### F4 — Physics and gameplay geometry queries (Medium-High)

**Observed in Beryl.** `Engine.Physics` wraps Aether: `Rigidbody2D`, `BoxCollider2D`,
`CircleCollider2D`, `PhysicsSystem.Step` and contact events. There are no collision layers/masks,
joints, body queries, shape casts, or area/trigger queries exposed as engine APIs. Separately,
`Engine.Rendering` contains `Visibility2D`/`VisibilityQuery` raycasts and visibility polygons using
`BoxOccluder2D`/`PolygonOccluder2D` geometry, independent of Aether.

**Godot contrast.** `PhysicsServer2D` provides bodies and areas with collision layers/masks, shape
and ray queries, direct space state queries, and trigger semantics. Gameplay visibility checks use
physics space queries rather than a renderer-owned raycast copy.

**Risk.** Two unrelated collision/query worlds (Aether physics vs `Visibility2D`) will diverge in
filtering, transforms, and edge cases. Gameplay features (tilemap collision, sensors, AI line-of-
sight, projectile queries) will each add another ad-hoc shape/raycast implementation. Phase 17 plans
tilemaps, pathfinding, and spatial queries, so this boundary needs a decision soon.

**Recommendation.** Make Phase 17 Step 4 an explicit ADR:

- Define shared geometry/query primitives (AABB/circle/polygon overlap, raycast, spatial hash/grid
  broadphase) with deterministic results and no backend types.
- Decide whether `Engine.Physics` exposes an engine-native query facade backed by Aether, or a pure
  CPU module (candidate `Engine.Spatial`) provides shared primitives used by both physics adapters
  and visibility.
- Add collision layer/mask filtering and query APIs to physics components; keep Aether types
  internal.
- Consider moving gameplay visibility (`Visibility2D`, `VisibilitySensor2D`,
  `VisibilitySensorSystem`) out of `Engine.Rendering` into the shared gameplay/simulation layer if
  that reduces conceptual coupling; rendering can keep only visual data.

### F5 — Asset/resource pipeline (Medium)

**Observed in Beryl.** `AssetManager` is path-based with reference-counted handles, a loader registry,
path containment, load limits and deterministic disposal; textures, WAV, fonts, OBJ and atlas assets
use it. Phase 8 (asset database, UUID `.meta`, import artifacts) is paused/deferred. There is no
async/threaded loading, hot reload, generic `ResourceSaver`, or scene-scoped asset unload.

**Godot contrast.** `ResourceLoader`/`ResourceSaver`, import pipeline (source → imported artifact),
stable UIDs, threaded loading, resource caching and scene-local resource lifetime.

**Risk.** Main-thread file parsing and GPU upload will cause hitches as content grows; path renames
break saved content (Phase 17 serialization uses paths); without import artifacts, heavy formats are
re-parsed every session. The explicit handle/refcount model itself is sound.

**Recommendation.** Keep the deterministic handle model. Before editor work:

- Revisit Phase 8 (stable asset IDs/import pipeline) and record the decision; do not quietly
  introduce UUIDs in Phase 17 serialization.
- Design an async load path that separates CPU parse (worker-safe) from GPU upload (context thread),
  keeping the existing single-threaded rendering rule.
- Define scene-scoped asset ownership/release policy for scene transitions (F8).

### F6 — Input routing and UI focus (Medium)

**Observed in Beryl.** `InputSystem` is a pure frame snapshot (keys/mouse position/delta/scroll);
`UISystem` hit-tests and consumes pointer input internally; gameplay demos poll raw keys directly.
There is no action map, gamepad, text input, event propagation/consumption, or UI keyboard focus.

**Godot contrast.** `InputMap` maps physical inputs to actions; input events propagate through
viewport GUI → unhandled input with explicit consumption; UI controls have focus and keyboard/action
navigation.

**Risk.** Hard-coded keys proliferate; the same click/keypress can trigger both UI and gameplay
because there is no shared consumption result; gamepad/remapping and text fields require breaking
input API changes later.

**Recommendation.** Implement Phase 17 Step 10 as an additive contract:

- `InputAction`/`InputMap` with key/mouse/gamepad bindings, dead zones and frame semantics.
- Make UI input consumption visible to game logic (e.g. consumed event/snapshot flag) so demos can
  suppress gameplay actions after UI handling; add focus/keyboard navigation for UI.
- Introduce gamepad/text-input abstractions in `Engine.Input` and keep Silk.NET implementation in
  `Engine.Platform`.

### F7 — Audio architecture (Medium)

**Observed in Beryl.** `Engine.Audio` has `AudioClip`, `WavLoader`, `IAudioDevice`, `IAudioSource`;
OpenAL backend is isolated. There is no mixer graph/buses, streaming, source pooling, or positional
attenuation. Demo docs already list “no buffer sharing/pooling, no music streaming or mixer” as gaps.

**Godot contrast.** `AudioServer` manages buses/effects; positional stream players and streaming
are first-class.

**Recommendation.** Keep audio Scene-free (pass listener/positions explicitly) and implement Phase 17
Step 9 with contracts for buses/gain, source pools, streaming, and 2D attenuation. Document the
single-thread update model; do not add background decode threads without an ADR.

### F8 — Scene transitions and scene-scoped ownership (Medium)

**Observed in Beryl.** A demo owns one scene for the process lifetime; there is no engine-level
scene load/change/stack, transition, pause, or scene-local resource lifetime. `AssetManager` is
global to the composition root; handles are released by application objects.

**Godot contrast.** `SceneTree` owns the current scene, supports `change_scene`, autoloads,
sub-scenes and scene-local resources; pause/groups are tree-wide.

**Risk.** Menus/levels/game-over flows eventually need deterministic scene teardown; unreleased
handles or systems retaining entity references across scene changes will leak GPU resources or
touch destroyed entities.

**Recommendation.** Phase 17 Step 5 (serialization/prefabs) should define scene ownership and
instantiation lifetime; a later scene-transition step should reuse that API. Add an explicit rule
for which services are application-scoped (audio device, input, assets) versus scene-scoped
(entities, bindings, per-scene caches), and test teardown with outstanding handles.

### F9 — Serialization and editor metadata (Medium)

**Observed in Beryl.** No scene serialization/prefabs yet (Phase 17 Step 5 planned, path-based).
AGENTS says avoid unnecessary reflection. Components are public classes with constructors; future
editor wants inspect/edit/save, but there is no property metadata/codec contract.

**Godot contrast.** `Object` exposes properties through its metadata system; `ResourceSaver` and
`PackedScene` serialize resources/scenes; editor UI is generated from that metadata.

**Recommendation.** In the Phase 17 Step 5 ADR, define an explicit, minimal codec/description
contract (stable type name, property getters/setters or codecs, defaults/validation). Keep codec
ownership near component modules to avoid `Engine.Serialization` referencing every gameplay module.
Keep the runtime free of editor code; editor can consume the same contract later. Avoid building a
reflection/Variant system up front.

### F10 — Gameplay visibility in the rendering module (Low-Medium)

`Visibility2D`, `VisibilityTarget2D`, `VisibilitySensor2D` and `VisibilitySensorSystem` are CPU-only
but live in `Engine.Rendering` (which references `Graphics` and `Scene`). This is acceptable today
and documented, but conceptually gameplay simulation queries belong with simulation/spatial
services, not render orchestration. If Phase 17 Step 4 creates a shared query layer, consider moving
these types (or having them delegate) then; preserve existing public APIs if external code depends
on them, or provide forwarding compatibility.

### F11 — Headless/tools mode (Low, future)

Beryl's runtime requires a window and graphics device; all demos open a window even in smoke mode.
Godot's DisplayServer/RenderingServer split supports `--headless` and editor/tools mode. For Beryl
this is not needed for current milestones, but CI/tooling would benefit from a null/headless device
or server split later. Note this as a future decision, not part of Phase 17.

### F12 — Module granularity (Low-Medium)

Godot groups many features under `core`, `servers`, `scene`, `modules`; Beryl already has 18 engine
projects and Phase 17 may add `Tilemaps`, `Navigation`, `Spatial`, `Serialization`, `Particles`.
Fine-grained modules improve isolation and tests, but increase solution/architecture-test overhead
and cross-module feature friction (serialization codecs are the clearest example). Apply a
consistent rule: create a new project only for a real reusable boundary or backend boundary;
otherwise extend an existing module (Phase 17 already intends this for render targets, tween,
camera, audio, input).

## 4. Recommended Architecture Actions

**Tracking:** all findings below are mapped in [`../phase-17-plan.md`](../phase-17-plan.md) §2.1.
F1/F3 become new Phase 17 Step 0 (system scheduler + scene lifecycle foundation); F2/F4/F10/F6/F9/
F8 fold into existing Step 1/4/10/5 ADR scopes; F5 and F11 are deferred to §6 / Phase 8; F12 is a
cross-cutting module criterion. This section is the rationale, not a second work list.

Ordered by leverage, not necessarily all before Phase 17:

1. **System scheduler/lifecycle ADR** (addresses F1): phases, order, pause, mutation safety,
   events; composition-root owned; migrate existing systems incrementally.
2. **Phase 17 Step 1 render-target ADR** (F2): render target/viewport ownership, state restore,
   material/uniform strategy; plan for future material abstraction without building a full
   RenderingServer.
3. **Shared geometry/query ADR** (F4/F10): one set of collision/raycast/spatial primitives;
   decide whether visibility moves out of `Engine.Rendering`; expose engine-native physics queries.
4. **Serialization/metadata contract ADR** (F9/F8): codec ownership, component descriptors, scene
   ownership/lifetime, path-based references now; Phase 8 asset IDs remain separate and deferred.
5. **Input routing ADR** (F6): action map, consumption result, UI focus; additive contracts.
6. **Asset pipeline decision** (F5): revisit Phase 8 before editor; async loading rule; scene-scoped
   resource policy.
7. **Keep single-threaded rule and document worker-safe boundaries** (F2/F5/F7): pure CPU parsing,
   pathfinding, visibility and spatial queries may stay worker-safe later, but GPU calls remain on
   the context thread.
8. **Module creation checklist** (F12): update `module-dependencies.md` + architecture tests + ADR
   for each new project; prefer existing modules when no real boundary exists.

## 5. What Not to Copy from Godot

- **Do not replace the component model with Node inheritance or a scene tree.** ADR-002's
  Component-Based direction is coherent; borrow lifecycle/scheduling *ideas*, not the node hierarchy.
- **Do not add global singleton servers/autoloads or a Service Locator.** Beryl's constructor
  injection/composition root is cleaner and testable.
- **Do not introduce a `Variant`/reflection-heavy object system for serialization/editor yet.**
  Explicit codecs/metadata fit Beryl's constraints and avoid `System.Reflection` dependence.
- **Do not build a full RID/command-buffer/rendering-server split or render thread now.** The
  immediate single-threaded model fits the current scope; revisit after render targets, materials,
  editor, or multi-window requirements are concrete.
- **Do not chase Godot feature breadth** (3D nodes, animation trees, visual scripting, physics
  server breadth). Keep the Phase 17 scope and incremental acceptance model.

## 6. Verification / Status

- This review is documentation-only; no code, projects, packages, or reference edges were changed.
- Beryl test/CI status remains as documented in `README.md` / `AGENTS.md` (377 tests, build 0
  warnings, all 13 demo smokes exit 0 at the time of this review; not re-run for this doc edit).

## 7. References

- Godot Engine repository: <https://github.com/godotengine/godot>
- Godot class docs: `RenderingServer`, `ResourceLoader`, `SceneTree`, `InputMap`
  (<https://docs.godotengine.org/en/stable/classes/>)
- Godot engine architecture / contribution docs:
  <https://docs.godotengine.org/en/stable/contributing/development/core_and_modules/>
- Beryl architecture docs: [`overview.md`](overview.md),
  [`module-dependencies.md`](module-dependencies.md), [`lifecycle.md`](lifecycle.md),
  [`rendering.md`](rendering.md)
- Beryl Phase 17 plan: [`../phase-17-plan.md`](../phase-17-plan.md)
