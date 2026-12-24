# AGENTS.md

## Project Identity

You are working on Beryl, a modular C# game engine built with Silk.NET and OpenGL 3.3 Core Profile.

The engine is 2D-first but must preserve a clean extension path toward 3D.

The project prioritizes:

- Correct architecture.
- Explicit module boundaries.
- Low-level graphics understanding.
- Deterministic resource ownership.
- Cross-platform desktop support.
- Incremental, verifiable development.

Read this file before making changes.

## Where to find things

| Document | Purpose |
| --- | --- |
| `AGENTS.md` (this file) | How to work in this repository. |
| `docs/project-context.md` | What the project is and the confirmed decisions. |
| `docs/architecture/overview.md` | Layer map and module responsibilities. |
| `docs/architecture/module-dependencies.md` | Allowed/forbidden project references. |
| `docs/architecture/lifecycle.md` | Startup/shutdown order, ownership, game loop. |
| `docs/architecture/rendering.md` | Rendering layers and Milestone 1 rendering scope. |
| `docs/architecture/decisions/` | Architecture Decision Records (ADRs). |
| `docs/phase-1-plan.md` | Phase 1 contract baseline, wave plan, and acceptance record. |
| `docs/phase-2-plan.md` | Phase 2 plan: Scene foundation (done) and 2D rendering (next). |
| `docs/learning/phase-1-concepts.md` | Knowledge and concepts needed for Phase 1. |

---

## 1. Mandatory Technical Constraints

- Target framework: `net10.0`.
- Language: C#.
- Graphics API: OpenGL 3.3 Core Profile.
- Graphics binding: Silk.NET.
- Math foundation: System.Numerics.
- Initial architecture: Component-Based.
- Initial rendering: 2D.
- Coordinate system: right-handed, +Y up, -Z forward.
- Initial rendering model: single-threaded.

Do not change these decisions without explicit approval.

Pin package versions and keep all Silk.NET package versions compatible with each other.

Do not assume a package version is compatible merely because NuGet allows installation. Verify compilation and runtime behavior.

---

## 2. Architecture Rules

### 2.1 Layer Separation

The engine must preserve these conceptual boundaries:

- Core: lifecycle, time, logging, game loop.
- Platform: windows, input integration, OS services.
- Graphics: backend-independent graphics contracts.
- Graphics.OpenGL: OpenGL-specific implementation.
- Rendering: render orchestration and rendering algorithms.
- Scene: entities, components, transforms and scenes.
- Runtime: coordinates engine systems.
- Game: consumes public engine APIs.

### 2.2 Dependency Direction

- Mathematics must not depend on engine modules.
- Core must not depend on Rendering.
- Scene must not depend on OpenGL.
- Graphics must not depend on a concrete graphics backend.
- Graphics.OpenGL may depend on Graphics and Platform.
- Rendering must not expose OpenGL-specific types.
- Game code must not directly use Silk.NET OpenGL APIs.

The authoritative reference graph is `docs/architecture/module-dependencies.md`.

Avoid circular project references.

If two modules need to communicate, prefer a small interface or a data-transfer contract over a direct dependency in both directions.

### 2.3 No Premature Abstraction

Do not create interfaces merely because a class exists.

Introduce abstractions when:

- A real module boundary exists.
- Multiple implementations are expected.
- Backend isolation is required.
- Testing benefits from substitutability.

Do not build a complete Vulkan-ready abstraction in the first milestone.

---

## 3. Coding Standards

- Enable nullable reference types.
- Use clear, descriptive names.
- Prefer explicit ownership.
- Use readonly for immutable state where appropriate.
- Use IDisposable for deterministic resource cleanup.
- Avoid unnecessary static mutable state.
- Avoid hidden global dependencies.
- Avoid unnecessary reflection.
- Avoid unnecessary third-party packages.
- Keep methods focused.
- Keep public APIs small and intentional.
- Document non-obvious architectural decisions.

Do not suppress compiler warnings without understanding their cause.

---

## 4. Graphics and OpenGL Rules

- OpenGL calls belong exclusively in the OpenGL backend.
- Do not leak OpenGL handles into public engine APIs.
- OpenGL resources must be disposed while a valid owning context is available.
- All GPU resource operations must respect context/thread ownership.
- Do not assume OpenGL calls are thread-safe.
- Request OpenGL 3.3 Core Profile explicitly.
- Use GLSL 330 Core shaders.
- Avoid APIs that require OpenGL 4.x.
- Handle shader compilation and linking failures with useful diagnostics.
- Handle framebuffer incompleteness.
- Avoid unnecessary OpenGL state changes.
- Keep CPU-side resource data and GPU-side resource ownership conceptually separate.

Initially, use a single rendering thread.

Do not introduce asynchronous GPU uploads or multiple rendering contexts in the first milestone.

---

## 5. Lifecycle and Ownership

The engine must have an explicit initialization and shutdown order.

Expected high-level lifecycle:

1. Create application.
2. Initialize platform/window.
3. Create graphics context.
4. Initialize graphics backend.
5. Initialize engine systems.
6. Start application.
7. Run game loop.
8. Stop game systems.
9. Dispose GPU resources.
10. Dispose graphics backend.
11. Destroy window/context.
12. Exit application.

The actual ownership relationships must be explicit in code.

Never dispose GPU resources after their owning context has been destroyed.

Do not let multiple modules independently own the same resource.

See `docs/architecture/lifecycle.md` for the detailed contract.

---

## 6. Game Loop Rules

The runtime must distinguish:

- Event processing.
- Fixed update.
- Variable update.
- Rendering.
- Presentation.

Use a fixed timestep for fixed simulation updates.

Use elapsed time for variable updates.

The fixed update loop must support an accumulator and a maximum catch-up policy to avoid a runaway update spiral.

Rendering may interpolate between simulation states when appropriate.

Do not make simulation correctness dependent on rendering FPS.

---

## 7. Component Architecture Rules

The initial design is Component-Based, not a complete Archetype ECS.

Keep the following concepts distinct:

- Entity: identity.
- Component: object data and state.
- System: processing logic.
- Scene: ownership and organization of entities.

Components must have a defined ownership and lifecycle policy.

Do not allow arbitrary components to independently control the global game loop.

Transform must support:

- Vector3 position.
- Quaternion rotation.
- Vector3 scale.
- Parent-child hierarchy.
- Local and world transformations.

Avoid implementing a complicated ECS storage system before the first working scene implementation.

---

## 8. Testing Requirements

For each task:

1. Build affected projects.
2. Run relevant automated tests.
3. Check nullable and compiler warnings.
4. Verify project references.
5. Verify resource cleanup where applicable.

Prefer unit tests for:

- Time calculations.
- Transform mathematics.
- Entity identity.
- Component lifecycle.
- Scene behavior.
- Resource state management.

Graphics integration tests may require an actual desktop environment and valid graphics context.

Clearly distinguish:

- Tests executed and passed.
- Tests not executed.
- Tests blocked by environment limitations.

Never claim a test passed if it was not run.

---

## 9. Agent Collaboration Rules

Before working:

- Read the repository instructions.
- Inspect the existing implementation.
- Identify the authoritative interface contracts.
- Check for existing changes by other agents.

During work:

- Only modify files within the assigned scope.
- Do not overwrite another agent's changes.
- Do not change public interfaces without coordination.
- Do not introduce conflicting implementations.
- Keep commits or changes focused.

If multiple agents are working:

- One agent owns each module.
- Shared contracts are coordinated by the architecture owner.
- Integration is performed after individual module builds succeed.

After work, report:

1. Summary of implementation.
2. Files created or modified.
3. Public API changes.
4. Project dependencies added or changed.
5. Build results.
6. Test results.
7. Known limitations.
8. Recommended next task.

---

## 10. Decision Management

Architectural decisions must be documented.

For significant changes, create or update an Architecture Decision Record (ADR).

Suggested location:

`docs/architecture/decisions/`

Suggested naming:

`ADR-001-graphics-backend.md`

Each ADR should contain:

- Context.
- Problem.
- Considered alternatives.
- Decision.
- Consequences.

Do not silently reverse an existing architectural decision.

If requirements conflict with existing decisions, explain the conflict and request approval.

---

## 11. Current Milestone

Milestone 1: Engine Core and OpenGL Window.

Required deliverables:

- .NET 10 solution.
- Modular project structure.
- Application entry point.
- Silk.NET window integration.
- OpenGL 3.3 Core context.
- Basic game loop.
- Event processing.
- Framebuffer clearing.
- Buffer swapping.
- Deterministic shutdown.

Out of scope:

- SpriteBatch.
- Scene editor.
- Full ECS.
- Physics engine.
- Audio engine.
- Vulkan backend.
- Full 3D renderer.

The milestone is complete only when the Sandbox application builds, starts, renders a clear color, and exits cleanly.

### Current status

- Phase 0 (architecture definition + repository bootstrap): **done**.
- Phase 1 / Milestone 1 (Engine Core + Platform window + OpenGL context + game loop + clear/present +
  orderly shutdown): **accepted** (owner confirmed window, clear color, and clean close via the window
  button; `docs/phase-1-plan.md`).
- Phase 2A (Milestone 2A): **done** — `Engine.Scene` (`Entity`, `Component`, `Transform`, `Scene`),
  24 unit tests (`Tests/Engine.Scene.Tests`), ADR-005.
- Phase 2B (Milestone 2B): **done** — graphics resource contracts (`IShader`, `IBuffer`, `ITexture`,
  `IVertexArray`) + OpenGL implementations, `Camera2D` / `SpriteRenderer` / `Renderer2D` batched 2D
  renderer, `Engine.Assets` image loader (`StbImageSharp` 2.30.16), `IApplication.OnRender` hook,
  Sandbox 2D demo; ADR-006 accepted. Visual acceptance verified on macOS (fixed `DrawIndexed`
  element-buffer offset bug).
- Phase 3 (input system): **accepted** — `Engine.Input` (`Key`, `MouseButton`, `IInputSource`,
  `IInputState`, `IInputSystem`, `InputSystem`), `SilkInputSource` in `Engine.Platform`,
  `IPlatformWindow.CreateInputSource()`, runtime input advance hook in `ProcessEvents()`, Sandbox
  WASD/arrow pan + wheel zoom + Escape; 12 input tests; ADR-007 accepted and owner-accepted after
  manual interactive verification.
- Phase 4 (asset system): **accepted** — `Engine.Assets` gained
  `AssetPath`, `IAssetLoader<T>`, `AssetHandle<T>`, `AssetManager` (reference-counted cache, deterministic
  disposal), `TextureAsset`, `TextureLoader`; `Engine.Assets → Engine.Graphics` edge added; Sandbox
  loads its sprite through the asset manager; 34 new asset tests; ADR-008 accepted. Path-based identity
  only (editor-style UUIDs deferred).
- Phase 5 (sprite animation): **accepted** — `Engine.Graphics.TextureRegion`,
  `SpriteRenderer.SourceRegion`, region-aware `Renderer2D.DrawSprite`, new `Engine.Animation` module
  (`SpriteAnimationFrame`, `SpriteAnimationClip`, `SpriteAnimator`, `SpriteAnimationSystem`), Sandbox
  spritesheet demo (4×64×64 frames); 38 new tests (5 rendering + 33 animation); ADR-009 accepted.
- Phase 6 (2D physics): **accepted** — `Engine.Physics` with
  `BodyType`, `Rigidbody2D`, `BoxCollider2D`, `CircleCollider2D`, `PhysicsSystem` wrapping pinned
  `Aether.Physics2D 2.2.0` (pure managed, MS-PL; only `Engine.Physics` references it; no Aether types
  in public APIs); Sandbox physics demo (static floor, dynamic crate/ball) stepped in `OnFixedUpdate`;
  24 physics tests; ADR-010 accepted.
- Phase 7 (audio): **accepted** — `Engine.Audio` (`AudioClip`,
  `AudioDeviceInfo`, `AudioException`, `IAudioDevice`, `IAudioSource`, `WavLoader`), `Engine.Audio.OpenAL`
  (`OpenALAudioDevice`, `OpenALAudioSource`) wrapping pinned `Silk.NET.OpenAL 2.23.0` (MIT; only
  Audio.OpenAL references it; no Silk types in public APIs); `Engine.Audio → Engine.Assets`;
  `Sandbox.Game` loads `Assets/Audio/sandbox-tone.wav` via `AssetManager` and plays on Space with
  silent fallback if OpenAL is unavailable; 20 audio tests; ADR-011 accepted.
- Phase 10 (text + UI): **accepted** — new `Engine.Text` (`FontFace`,
  `TrueTypeFontLoader`, `TextLayoutEngine`/options/result, `TextRenderer` dynamic glyph atlas,
  `TextLabel` world-space component) and `Engine.UI` (`UIRect`, `UIElement`, `UIViewport` with
  screen-relative anchors, `UIPanel`/`UILabel`/`UIButton`, `UISystem` input hit-testing + clipped screen
  rendering); package `StbTrueTypeSharp 1.26.13` (only Text) + OFL Lato font/license; additive
  `Renderer2D.BeginScreen`, `IGraphicsDevice.SetScissor/ResetScissor`, `ITexture.UpdateRegion`;
  Sandbox `--demo=ui`; 37 new tests (Text 19, UI 18) + 2 rendering tests; ADR-014/015 accepted.
- Phase 11 (3D rendering foundation): **accepted** — `Camera3D`, `Mesh` (`MeshVertex`, 16-bit indices,
  cube/plane/dice procedural primitives), `MeshRenderer`, `Renderer3D`/`Renderer3DStats` with default
  lit GLSL 330 shader; additive `IGraphicsDevice.EnableDepthTest(bool)` (Clear also clears depth,
  window requests 24-bit depth), `IShader.SetUniform(string,float/Vector3)`, Renderer2D depth-disable;
  Sandbox `IDemo.OnRender3D` + `--demo=3d` (procedural dice demo); 12 new rendering tests (Rendering
  40); ADR-016 accepted.
- Phase 12 (procedural prototype/graybox assets): **implemented, owner acceptance pending** — new
  `Engine.Procedural` (`Textures/ProceduralTextures`: solid/checker/grid/uv grid/noise/gradient/2D
  markers; `Meshes/PrototypeMeshes`: cube/plane/ramp/stairs/pillar/wall/doorway/sphere/cylinder;
  `Prototypes/PrototypePalette`, `Prototype2D` quad helpers); runtime-only generation, no packages;
  Sandbox `--demo=graybox` (2D prototype quads + 3D graybox level + UI HUD); 21 new tests
  (`Tests/Engine.Procedural.Tests`); ADR-017 accepted; `docs/procedural-assets.md` catalog.
- Phase 13 (3D polish + OBJ model import): **implemented, owner acceptance pending** — additive
  graphics/platform APIs (`CullFaceMode`, `IGraphicsDevice.EnableCulling/SetCullFace`,
  `IShader.SetUniform(Vector2)`, `WindowOptions.SampleCount` default 4 + GL multisample, optional
  `TextureLoader` wrap); `CullMode`, `MeshRenderer` material props (`AlphaCutoff`, `TextureTiling`,
  `TextureOffset`, `CullMode`), `Renderer3D` shader/overload/culling state; new `Engine.Models`
  (`MeshAsset`, `ObjMeshLoader` OBJ geometry parser, `Assets/Models/crate.obj`), Sandbox
  `--demo=model`; 18 new Models tests + 2 new Rendering tests; ADR-018 accepted.
- Phase 14 (2D rendering optimization, incremental): **accepted** —
  Step 1 implemented (confirmed; advanced to Step 2): `WorldBounds2D`, `Camera2D.GetVisibleWorldBounds(aspect)`, `Renderer2D.Begin(camera, enableCulling)`
  (existing `Begin(camera)` culls by default; `BeginScreen` never culls), world-AABB skip before
  batch/flush, `Renderer2DStats.CulledQuadCount`, stress log `culled`; 6 new Rendering tests (Rendering
  48); ADR-019 accepted. Future 2D backlog recorded in `docs/phase-14-plan.md`.
- Phase 14 Step 2 (2D sorting/flip): **implemented (confirmed; advanced to Step 3)** —
  `SpriteRenderer.SortingOrder` (stable insertion ties), `FlipX`/`FlipY`,
  `Renderer2D.DrawSprite(..., region, flipX, flipY)` overload, reusable-entry
  `Renderer2D.DrawSprites(Scene)` sorted draw path, Sandbox world pass uses `DrawSprites`; 5 new
  Rendering tests (Rendering 53).
- Phase 14 Step 3 (2D texture atlas): **implemented (confirmed; advanced to Step 4)** — `Engine.Assets`
  gains `SpriteAtlasBuilder` (deterministic shelf packing, edge extrusion padding, sub-region Add,
  single texture upload, capacity/validation diagnostics) and `SpriteAtlas` (owned `TextureAsset` +
  read-only `TextureRegion` map, idempotent dispose); 6 new Assets tests (Assets 45).
- Phase 14 Step 4 (stats/benchmark/demo/docs): **implemented** — `Renderer2DStats.TextureSwitchCount`,
  `--demo=atlas` (4 separate textures vs 1 packed atlas + offscreen culling; logs expected
  quads=240/culled=4/drawCalls=121/textureSwitches=120), `SandboxApplication` forwards world-pass stats
  to `IDemo.OnRenderComplete` instead of UI-pass stats, stress/atlas logs include texture switches;
  1 new Rendering test (Rendering 54); Phase 14 all steps complete and accepted.
- Phase 15 (UI images/9-slice/optimization, incremental): **implemented, owner acceptance pending** —
  Step 1 implemented (confirmed; advanced to Step 2): `Engine.UI.UIImage` (`Texture`/`Region`/`Color`/`FlipX`/`FlipY`), textured `UIButton` state
  textures/regions (`Normal`/`Hover`/`Pressed`) with tint/fallback and solid-color default preserved,
  `UISystem` draw/`DrawQuad` flip forwarding; `--demo=ui` bottom-left panel showcases image regions,
  FlipX and textured button frames (visual screenshot verified); 3 new UI tests (UI 21); ADR-020 accepted.
- Phase 14 (2D rendering optimization): **accepted** — all 4 steps implemented (culling, sorting/flip,
  texture atlas, texture-switch stats + `--demo=atlas`).
- Phase 15 Step 2 (UI 9-slice): **implemented (confirmed; advanced to Step 3)** — `UINineSliceImage`
  (border insets, up to 9 quads, destination border scaling for small rects, region/tint, validation,
  solid fallback), `UISystem` draw pass `try/finally` ensuring `Renderer2D.End`, `--demo=ui` generated
  9-slice frame showcase; 3 new UI tests; review fixes added ancestor-cycle detection, viewport root
  ownership (reject duplicate/owned adds, detach on remove), and `long` border-overflow checks in
  9-slice draw; 2 more layout tests (UI 26).
- Phase 15 Step 3 (UI performance): **implemented (confirmed; advanced to Step 4)** — `UIViewport`
  layout dirty cache + screen-size cache (`ResolveLayoutIfNeeded`; invalidation from viewport/element
  anchor+offset setters and add/remove via parent-chain root `OwnerViewport`), single resolve across
  `Update`/`Draw`; reusable stable-sorted viewport list and single-pass button collection, indexed
  draw traversal, `stackalloc` 9-slice spans, internal per-widget `TextLayoutCache`; new public
  `UIStats` (`UISystem.Stats`: viewport/visible/button counts, layout resolves, draw passes, drawn
  elements, nine-slice quads, text layout builds/hits); scissor reset only when active; 9 new UI tests
  (UI 35); no dependency/package changes.
- Phase 15 Step 4 (UI demo/docs/QA): **implemented, awaiting owner acceptance** — `--demo=ui`
  bottom-left panel expanded (height 260) with region image, textured button, FlipX image, 148×38
  9-slice frame, 60×12 scaled-border 9-slice (6 quads) and live green `UIStats` readout
  (`pass/drawn/9s/layout/buttons`, omitting text build/hit counters to avoid self-invalidating cache);
  periodic UI stats log every 30 frames; steady state `layoutResolves=0, drawPasses=4,
  drawnElements=24, nineSliceQuads=15, textBuilds=0, textHits=16`; all 8 demo smokes exit 0; macOS
  visual screenshot verified; Phase 15 docs/README/AGENTS/ADR/overview/demos updated. Phase 15 all
  steps complete, awaiting owner acceptance.
- Hardening pass (ADR-021): **implemented** — shared `AssetLoadLimits` in `Engine.Assets` applied to
  image/texture, OBJ, WAV, font loaders and glyph atlas page cap (16); `AssetPath` rejects control/
  colon/reserved device names; `AssetManager` canonicalizes and rejects symlink targets escaping the
  content root; `OpenGLTexture` long region validation, `GL_MAX_TEXTURE_SIZE` check and GL binding
  save/restore in texture/buffer/VAO creation+updates; scissor bounds validation; component attach/
  detach rollback and `Renderer2D/3D` pass-state `finally` resets; `SandboxApplication.Dispose`
  aggregates disposal errors; removed unused `Engine.Runtime → Engine.Rendering` reference.
  16 new tests (total 340); build 0 warnings; format checks pass; all 8 demo smokes exit 0.
- P1 follow-up pass (ADR-022): **implemented** — `PhysicsSystem` caches `Rigidbody2D` per body and
  uses O(1) entity membership; internal `WorldTextLayoutCache` per `TextLabel` +
  `TextRenderer.LastWorldLayoutStats`; indexed hot-path traversal in renderers/text/animation/scene/
  physics/demo; `ReadOnlyCollection<T>` views for Scene/Entity/Transform/UI public collections;
  `Tests/Engine.Architecture.Tests` dependency/package/cycle/solution rules + `.github/workflows/ci.yml`
  (Release `-warnaserror` build, tests, format checks). 9 new tests (total 349); build 0 warnings;
  format checks pass; all 8 demo smokes exit 0.
- P2 follow-up (in progress): `Transform` caches `LocalMatrix`/`WorldMatrix` with dirty subtree
  invalidation on local value changes and reparenting (`Transform.WorldMatrix` no longer recomputes
  recursively per access); 1 new scene test (Scene 28). `TextRenderer` adds `ReleaseFont(FontFace)` and
  `PurgeDisposedFonts()` (disposes/disposes-atlas pages for released/disposed fonts; auto-purges
  disposed fonts at world-label draw start and before creating a new atlas); 2 new text tests (Text 23).
  `Renderer3D` now uploads a CPU-computed inverse-transpose `uNormalMatrix` (identity fallback for
  singular models) for correct non-uniform-scale lighting and caches material uniforms/texture bindings
  per pass; 1 new rendering test (Rendering 56). Remaining P2 candidates: glyph page LRU/deferred
  eviction, physics collider property resync, DrawSprites sort caching, input polling optimization, API
  validation and repo hygiene items.
- 2D lighting preview (ADR-023): `Engine.Graphics.BlendMode` (`Alpha`/`Additive`) +
  `IGraphicsDevice.SetBlendMode` (default no-op for compatibility; OpenGL maps Additive to
  `SrcAlpha/One`), `Renderer2D.SetBlendMode` (flushes batch before switching, resets on
  Begin/BeginScreen/End), `--demo=lighting` (ambient dark overlay + 3 orbiting additive radial lights +
  cursor-following light on checker floor/crates, HUD); 1 new rendering test (Rendering 57).
- Phase 16 2D lighting (ADR-024, docs/phase-16-plan.md): **implemented, owner acceptance pending** —
  `BlendMode.Multiply`; `Engine.Mathematics.Polygon2D` (immutable validated polygon); `PointLight2D`,
  `BoxOccluder2D`, editable `PolygonOccluder2D` (`Points`/`SetPoints`/`SetPoint`/`AddPoint`/
  `RemovePoint`, >=3 points, convex/concave), `Lighting2DStats`, `Lighting2DRenderer` (CPU-baked
  aspect-correct lightmap, default max 256px; ambient + smooth radial lights; hard box/polygon edge
  shadows with AABB slab prefilter; camera-bounds light culling + occluder relevance (camera or
  visible shadow-casting light AABB) + per-light pixel/AABB culling; Multiply composite then Alpha
  restore); `--demo=lighting` upgraded with 3 orbiting lights +
  cursor light + 11 box + 2 rotating polygon occluders (concave arrow + pentagon), HUD + 30-frame
  stats log (`lights=4, occluders=13, lightmap=256x154, shadowRayTests≈60k–125k, avgFrame≈12–20 ms`);
  5 new tests + 3 review tests (Mathematics 7, Rendering 66; total 366); review pass fixed
  offscreen-light shadow culling (occluders outside camera kept when intersecting a visible
  shadow-casting light's AABB), overexposed light byte clamping, lightmap texture reallocation
  exception safety (new texture created before old disposed), Multiply blend restore via
  try/finally, finite polygon area validation and stale Box-only docs; screenshot + mouse verified
  cursor light/zoom/window close, UI button clicks and physics click-spawn; all 9 demo smokes exit 0.
  Limits: CPU-baked hard shadows, simple polygons assumed (self-intersection not validated), no
  FBO/shader lighting/normal maps/soft shadows yet.
- Arcade demos (`--demo=snake`, `--demo=tetris`): **implemented** — screen-space grid demos using
  `Renderer2D.BeginScreen` solid quads + `TextRenderer.DrawScreenLayout` (no new engine APIs, projects,
  packages or edges). `snake`: 24×16 grid, WASD/arrows with 2-turn queue, score-based speed ramp,
  deterministic food stream, P/Space pause, R restart, ready/running/paused/game-over/won overlays and
  30-frame stats log. `tetris`: 10×20 board, 7-bag randomizer, next preview, ghost piece, rotate with
  wall kicks, soft/hard drop scoring, line clears with level speed ramp, pause/restart/overlays and
  30-frame stats log. Verified by `--exit-after-frames=60` smokes (both exit 0), automated keyboard
  input and macOS screenshots (ready/running/paused/game-over).
- Gameplay visibility sensors (ADR-025, `docs/sensor-visibility.md`): **implemented** — pure CPU
  `Engine.Rendering` layer usable from update/fixed-update without a graphics context:
  `Visibility2D.TryRaycast`/`HasLineOfSight` (AABB slab prefilter + segment/edge tests, optional
  ignored entity), reusable snapshot `VisibilityQuery` (`Rebuild(scene)`, `TryRaycast`,
  `HasLineOfSight`, `ComputeVisibilityPolygon` for smooth visible-area boundary polygons with
  occluder shadows; `Visibility2D.ComputeVisibilityPolygon` convenience), `VisibilityHit2D`,
  `VisibilityTarget2D` (`Circle`/`Box`/`Polygon` sample points),
  `VisibilitySensor2D` (`Radius`, normalized `Direction`, `FieldOfViewDegrees` up to 360,
  `RequireLineOfSight`, `VisibleTargets`), `VisibilityDetection`, and `VisibilitySensorSystem.Step`
  (scene-order deterministic scans, ignores sensor/target own occluders, cleans disabled/destroyed
  sensors/targets with exit events, raises `TargetEntered`/`TargetExited` after state updates).
  `--demo=sensor` stealth demo: player ghost, rotating 95° guard cone (6.2u) + circular lamp trigger
  (2.8u), box walls/crates, smooth visibility-polygon fill/outline per sensor with dark occluded
  shadow regions (triangle fan via new `Renderer2D.DrawTriangle`, `VisibilityQuery.ComputeVisibilityPolygon`),
  HUD/ghost detection colors and 30-frame stats log. No new projects/packages/edges; 11 new Rendering
  tests (Rendering 77: 10 `Visibility2DTests` + `Renderer2D.DrawTriangle` batch/validation) covering
  raycast shapes/transforms/validation, line-of-sight distance/ignore, snapshot rebuild, visibility
  polygon cone/full-circle shadow shapes, cone/range/full-circle detection, target sampling and
  self-occluder ignoring, enter/exit transitions and disabled/destroyed cleanup; verified by smoke
  (exit 0), keyboard movement triggering `Sensor 'Guard' detected 'Ghost'` / lost logs and screenshots.
- Architecture graph demo (`--demo=architecture`): **implemented** — infinite-canvas node graph
  rendered in world space with `Renderer2D`/`TextRenderer` world layouts plus screen-space HUD/detail/
  minimap: 19 module nodes (18 `Engine.*` + `Sandbox.Game`) describing key public types/parts and
  60 dependency edges matching `docs/architecture/module-dependencies.md` (A → B means A depends on B).
  Controls: drag empty canvas or WASD/arrows pan, mouse wheel or +/- zoom around cursor, click node to
  pin details, drag nodes to rearrange, F fits all nodes (with right detail-panel inset), H resets
  layout/view; hover/selection highlights incident edges and shows DEPENDS ON / USED BY lists; minimap
  shows nodes and viewport. No engine API/dependency/package changes (reuses existing `Renderer2D`,
  `DrawTriangle`, Camera2D/TextRenderer); verified by smoke (exit 0), mouse/keyboard fit/zoom/
  selection and screenshots.
- Current test totals on macOS dev machine: 393 passed (Core 11, Mathematics 7, Scene 44, Rendering 77,
  Assets 55, Input 12, Animation 33, Physics 28, Audio 21, Text 23, UI 36, Procedural 21, Models 19,
  Architecture 6), build 0 warnings; Sandbox smoke runs (`showcase`, `physics`, `stress`, `ui`, `3d`,
  `graybox`, `model`, `atlas`, `lighting`, `snake`, `tetris`, `sensor`, `architecture` — 13 demos;
  `--exit-after-frames=60`/`90`) exit code 0; visual UI/3D/graybox/model/atlas/lighting/arcade/sensor/
  architecture checks verified via macOS screenshots.
- Current edges: added in 2B `Engine.Rendering → Engine.Scene`; added in 3 `Engine.Platform →
  Engine.Input`, `Engine.Runtime → Engine.Input`, `Sandbox.Game → Engine.Input`. `Engine.Runtime` still
  has no Scene dependency (composition root owns the Scene). Added in 4 `Engine.Assets → Engine.Graphics`;
  added in 5 `Engine.Animation → Engine.Scene, Engine.Rendering, Engine.Graphics` and
  `Sandbox.Game → Engine.Animation`; added in 6 `Engine.Physics → Engine.Scene`, `Sandbox.Game →
  Engine.Physics`, and `Tests/Engine.Physics.Tests`. `Engine.Input` and `Engine.Scene` currently have no
  engine project refs. Only `Engine.Graphics.OpenGL` calls OpenGL; public engine contracts expose no
  Silk/GL types; `Engine.Core`, `Engine.Scene`, `Engine.Rendering` have no input dependency;
  `Engine.Rendering` has no Animation dependency; `Engine.Assets` has no Core/Platform/Rendering/Scene
  or backend dependency; `Engine.Physics` references only `Engine.Scene` plus the pinned
  `Aether.Physics2D 2.2.0` package (MS-PL, wrapped internally; no Aether types in public APIs); added
  in 7 `Engine.Audio → Engine.Assets`, `Engine.Audio.OpenAL → Engine.Audio` (+ `Silk.NET.OpenAL 2.23.0`
  package), `Sandbox.Game → Engine.Audio, Engine.Audio.OpenAL`, and `Tests/Engine.Audio.Tests`; added
  in 10 `Engine.Text → Assets, Core, Graphics, Mathematics, Rendering, Scene` (+ `StbTrueTypeSharp
  1.26.13`), `Engine.UI → Core, Graphics, Input, Mathematics, Rendering, Text`, `Sandbox.Game →
  Engine.Text, Engine.UI`, and new Text/UI test projects; added in 12 `Engine.Procedural → Assets,
  Graphics, Mathematics, Rendering, Scene`, `Sandbox.Game → Engine.Procedural` and
  `Tests/Engine.Procedural.Tests`; added in 13 `Engine.Models → Assets, Graphics, Mathematics,
  Rendering`, `Sandbox.Game → Engine.Models` and `Tests/Engine.Models.Tests`; Phases 14/16, arcade
  demos, visibility sensor pass and architecture graph demo added no edges or packages. `Engine.Rendering` stays
  Animation/Text/UI-free; `Engine.Assets` stays Rendering/Scene/backend-free; `Engine.Text`/`Engine.UI`
  have no Scene/backend refs; `Engine.Runtime` has no Scene/Rendering edge.
- Sandbox capability demos: `Sandbox/Sandbox.Game/Demos` provides `showcase`, `physics`, `stress`,
  `ui`, `3d`, `graybox`, `model`, `atlas`, `lighting`, `snake`, `tetris`, `sensor` and `architecture`
  selectable with `--demo=<name>`; smoke runs (`--exit-after-frames=60`) all exit 0; results and
  remaining gaps recorded in `docs/demos.md`.
- Phase 9 (demo feedback iteration): **accepted** — `Engine.Physics`
  `PhysicsContact` + `PhysicsSystem.ContactBegun`/`ContactEnded` (queued after step, deduped per fixture
  pair, sensors flagged `IsTrigger`), `Engine.Rendering.Camera2D.ScreenToWorld`/`WorldToScreen`, and
  `Renderer2D.Stats` (`Renderer2DStats`: quads/draw calls/largest batch); demos updated (physics click
  spawn via viewport size provider + contact-driven tone cooldown, stress render-stat logs); 10 new
  tests (197 total: Rendering 26, Physics 28); ADR-013 accepted.
- Phase 10 (text + UI): **accepted** — see `docs/phase-10-plan.md`, ADR-014/015; includes OFL font
  asset `Assets/Fonts/Lato-Regular.ttf` + `OFL.txt`, `--demo=ui`, and additive graphics/rendering APIs
  (`BeginScreen`, scissor, `ITexture.UpdateRegion`).
- Phase 11 (3D rendering foundation): **accepted** — see `docs/phase-11-plan.md` and ADR-016; no new
  projects/packages/edges; includes procedural `Mesh.CreateDice` and `--demo=3d` dice demo.
- Phase 13 (3D polish + OBJ model import): **implemented, owner acceptance pending** — endpoints as
  above; `Engine.Models` edges `Assets, Graphics, Mathematics, Rendering`; `Sandbox.Game →
  Engine.Models`; no new packages; `Assets/Models/crate.obj` sample asset; `--demo=model`.
- Phase 12 (procedural prototype/graybox asset library): **implemented, owner acceptance pending** —
  endpoints as above; `Engine.Procedural` edges `Assets, Graphics, Mathematics, Rendering, Scene`;
  `Sandbox.Game → Engine.Procedural`; no new packages/file pipeline.
- Phase 8 asset-database/UUID proposal remains deferred (`docs/phase-8-plan.md`, ADR-012).
- Sandbox visual style "Field Instrument" (`docs/visual-design-guide.md`, refactored from v1
  "Colorful Mission Control"; references: Teenage Engineering OP-1 Field, neo-brutalism, Playdate):
  shared tokens/generated textures/helpers in `Sandbox/Sandbox.Game/UI/SandboxTheme.cs`;
  `--demo=ui` is the reference implementation and `--demo=showcase` (default) shares tokens,
  with machined-grey canvas `#E5E5E2`, paper cards `#FAFAF7`, 2 px ink outlines, +4/+4 px hard ink
  shadows, 4 px radius, rationed signal colors, baked-shadow buttons, solid status tags
  (`DEMO` / `SIMULATED DEMO`), yellow 9-slice accent frame and no gradients/blur/glow.
  Sandbox-only; no engine, package or reference-edge changes. Other demos are pending rollout.
- Phase 17 Step 0 (scene system scheduler + scene lifecycle events, ADR-026): **implemented,
  owner acceptance pending** — `Engine.Scene` adds `SceneSystemPhase`/`SceneSystemContext`/
  `SceneSystemCallback`/`SceneSystemHandle`/`SceneSystemScheduler` (phase/order dispatch with
  registration tie-break, enabled/run-when-paused, mutation-safe snapshots, failure collection and
  single/aggregate rethrow, reentrancy/argument validation) and `Scene.IsPaused` +
  `EntityCreated`/`EntityDestroyed`/`ComponentAdded`/`ComponentRemoved` events (implicit Transform
  excluded from component events). `ShowcaseDemo` now routes Physics (fixed) and SpriteAnimation
  (variable) through the scheduler; 16 new Scene tests (Scene 44, total 393); no new projects,
  packages or reference edges.
- Phase 17 remaining steps (1–11): **planned, not started** — `docs/phase-17-plan.md` lists
  render target/FBO + post-processing, tilemaps + Tiled JSON, grid pathfinding, shared collision/
  spatial queries + physics query facade, scene serialization/prefabs + metadata (path-based),
  particles, tween/timers, Camera2D feel, audio mixer/streaming/pooling, input actions/routing/
  gamepad/text input, optional debug tooling. Godot review findings F1–F12 are mapped in plan
  §2.1; each step requires owner confirmation and an ADR before architecture changes.

---

## 12. Definition of Done

A task is complete only if:

- Its implementation matches the assigned scope.
- Its project builds.
- Relevant tests pass.
- Resource ownership is clear.
- No unintended architectural dependency is introduced.
- Public APIs are documented where necessary.
- The result can be integrated without undocumented manual steps.

Working code and verifiable behavior take priority over theoretical completeness.
