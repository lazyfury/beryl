# Sandbox Capability Demos

Sandbox capability demos exercise the engine's current features through self-contained scenes in
`Sandbox/Sandbox.Game/Demos`. (Phase 8 asset-database work remains paused/deferred.)

Visual language: the Sandbox "Field Instrument" style guide is in
[`docs/visual-design-guide.md`](visual-design-guide.md). `--demo=ui` is the reference implementation
and `--demo=showcase` (default) shares the same tokens; the shared tokens/theme assets live in
`Sandbox/Sandbox.Game/UI/SandboxTheme.cs`.

## Running

```bash
dotnet run --project Sandbox/Sandbox.Game -- --demo=showcase
dotnet run --project Sandbox/Sandbox.Game -- --demo=physics
dotnet run --project Sandbox/Sandbox.Game -- --demo=lighting
```

Smoke-test any demo (no window interaction, deterministic exit):

```bash
dotnet run --project Sandbox/Sandbox.Game -- --demo=physics --exit-after-frames=60
```

Demos are selected at startup with `--demo=<name>` (default `showcase`). All demos run on the same
engine runtime/window/input/asset/audio stack and exit with code 0 on smoke runs.

| Demo | Focus | Controls |
| --- | --- | --- |
| `showcase` | Field Instrument showcase: machined-grey canvas, rotating textured sprite, spritesheet animation, orbiting orb, physics floor/crate/ball, Space audio tone, paper title/controls cards with ink outlines + hard shadows and DEMO tag | WASD/arrows pan camera, mouse wheel zoom, Space play tone, Escape quit |
| `physics` | Walled arena: kinematic player box pushes dynamic crate stack + bouncing balls; physics contact events log first contact and play cooldown-limited impact tones; Space/left click spawn alternating crate/ball and despawn old spawns | WASD/arrows move kinematic player, Left click spawn at cursor, Space spawn at top, Escape quit |
| `stress` | Rendering/animation throughput: 2500 moving colored quads + 300 spritesheet-animated sprites (2800 entities, two texture batches); logs average frame time every 30 frames | WASD/arrows pan camera, mouse wheel zoom, Escape quit |
| `ui` | Field Instrument UI/text showcase: machined-grey framed live world scene with world-space labels (plain, rotating, scaled), paper anchored cards with 2 px ink outlines and +4/+4 hard shadows (brand with four channel chips, widget gallery, session/actions with SIMULATED DEMO tag, stage frame); `UIImage` region/FlipX, textured `UIButton` states, yellow 9-slice frame + small scaled-border 9-slice, baked-shadow buttons, live `UIStats`; logs UI stats every 30 frames | Click UI buttons (`Increment Counter`, `Play Tone`, `Toggle Label`, textured `Click`), WASD/arrows pan, wheel zoom, Escape quit |
| `3d` | 3D rendering foundation demo: perspective `Camera3D`, depth-tested ground plane, procedural rotating rounded red die with white geometric pips (`Mesh.CreateDice`, rounded-box bevel edges/corners), two colored spinning cubes with directional+ambient lighting, plus UI HUD overlay | Escape quit |
| `graybox` | Procedural prototype/graybox demo: 2D prototype quads (grid/checker/solid/circle/arrow) in lower-left + 3D graybox modular level (UvGrid ground, ramp, stairs, pillars, wall, doorway, checker sphere, cylinder) from `Engine.Procedural` + UI HUD | Escape quit |
| `model` | Phase 13 model demo: OBJ crate loaded via `AssetManager`/`ObjMeshLoader`, tiled Repeat UvGrid ground (`TextureTiling`), alpha-cutout marker plane (`AlphaCutoff=0.5`, `CullMode=None`), MSAA back buffer, UI HUD | Escape quit |
| `atlas` | Phase 14 Step 4 atlas/culling comparison demo: left 120 sprites with 4 separate textures vs right 120 sprites sharing 1 packed `SpriteAtlas` (`SourceRegion`), 4 offscreen sprites for culling, periodic render stats log; UI HUD | WASD/arrows pan, wheel zoom, Escape quit |
| `lighting` | Phase 16 2D lighting (ADR-024): CPU-baked lightmap (ambient + 3 orbiting colored `PointLight2D`s + cursor light), hard shadows from `BoxOccluder2D` crates/pillars/orbs and rotating `PolygonOccluder2D` concave arrow/pentagon rocks, camera-bounds light culling + occluder relevance (camera bounds or visible shadow-casting light AABB), multiply composite; HUD + periodic culling/shadow-ray stats log | WASD/arrows pan, wheel zoom, cursor casts shadow-casting light, Escape quit |
| `snake` | Screen-space arcade demo: 24×16 grid Snake with glowing pulsing food, 2-turn input queue, score-based speed ramp, deterministic food stream, ready/running/paused/game-over/won overlays, HUD + 30-frame stats log | Arrows/WASD turn, Space/Enter start, P/Space pause, R restart, Escape quit |
| `tetris` | Screen-space arcade demo: 10×20 board with 7-bag randomizer, next-piece preview, ghost piece, rotation with wall kicks, soft/hard drop scoring, line clears and level speed ramp, ready/running/paused/game-over overlays, HUD + 30-frame stats log | Left/Right or A/D move, Up/W/X rotate CW, Z rotate CCW, Down/S soft drop, Space hard drop, P pause, R restart, Space/Enter start, Escape quit |
| `sensor` | Gameplay visibility/stealth trigger demo (ADR-025): `VisibilitySensorSystem` scanning a rotating 95° guard vision cone (6.2u) + circular 2.8u lamp light trigger against a moving ghost `VisibilityTarget2D`; walls/crates `BoxOccluder2D` block line of sight; smooth `ComputeVisibilityPolygon` visible polygon fill/outline (dark shadow wedges behind walls via `Renderer2D.DrawTriangle`), cone/ring outlines, HUD detection status, event/30-frame logs | WASD/arrows move the ghost, Escape quit |
| `architecture` | Interactive infinite-canvas architecture node graph: 19 module nodes (18 `Engine.*` + `Sandbox.Game`) describing each module's key public parts and 60 dependency edges matching `module-dependencies.md` (A → B means A depends on B); world-space cards/edges/grid, hover/selection edge highlighting, pinned detail inspector with DEPENDS ON / USED BY lists, minimap with viewport frame, LOD text, F fit / H reset | Drag empty canvas or WASD/arrows pan, mouse wheel or +/- zoom around cursor, click node to pin details, drag nodes to rearrange, F fit all, H reset layout/view, Escape quit |

## Initial Capability Evaluation (Phase 8/9 snapshot, macOS, Apple M4, .NET 10)

Automated checks at that time:

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 187 passed, 0 failed (all prior engine tests unchanged).
- Smoke runs (`--exit-after-frames=60`) for `showcase`, `physics`, `stress`: exit code 0, ordered
  teardown, OpenAL device initialized and tone loaded.
- Stress demo logs: 2800 entities rendered at ~7.9–8.3 ms average frame delta (~120–127 FPS logged with
  VSync enabled; client-side delta, not a GPU profiler).
- Visual checks via macOS window screenshots:
  - `physics`: crate stack settled with rotation, balls bounced/rested on floor, walls/floor/player
    visible;
  - `stress`: dense grid of 2500 colored quads plus 300 animated spritesheet sprites rendered without
    corruption; varied animation frames visible.

What works well:

- Scene/entity/component model handles 2800 entities (spawn, transform updates, renderer iteration).
- `Renderer2D` batches 2500 colored quads and 300 spritesheet quads without manual batch management.
- `AssetManager` + `TextureAsset`/`AudioClip` loaders + `TextureRegion`/`SpriteAnimationSystem` work
  together across demos.
- `PhysicsSystem` wrapping Aether handles stacking, restitution/friction, multiple colliders, rotation
  sync, kinematic bodies (demo setup), and runtime entity creation/removal paths.
- Input/camera and optional audio device wiring share one composition-root path across demos.

Gaps / friction found while building demos (Phase 9 addressed 2/3/5):

1. ~~**No on-screen text/HUD**~~ — **addressed (Phase 10)**: `Engine.Text` font assets/layout/dynamic
   glyph atlas/world-space `TextLabel` + `Engine.UI` retained tree, screen-relative anchored `UIViewport`s,
   panels/labels/buttons, scissor clipping and pointer input; new `--demo=ui`.
2. ~~**No screen-to-world mouse helper**~~ — **addressed (Phase 9)**: `Camera2D.ScreenToWorld` /
   `WorldToScreen` take logical viewport size; `physics` demo spawns bodies on left click at the cursor
   using `IPlatformWindow.Size` supplied by the composition root.
3. ~~**No collision/trigger events**~~ — **addressed (Phase 9)**: `PhysicsSystem.ContactBegun` /
   `ContactEnded` (`PhysicsContact` with entities + trigger flag, queued/deduped after step); `physics`
   demo logs the first contact and plays cooldown-limited impact tones.
4. **No scene serialization/reset/prefabs**: each demo is hardcoded C#; no save/load or runtime scene
   switching beyond `--demo=` (Phase 8 asset-database/UUID proposal remains deferred).
5. ~~**No render stats/diagnostics API**~~ — **addressed (Phase 9)**: `Renderer2D.Stats` reports
   `QuadCount`, `DrawCallCount`, `MaxQuadsInBatch`; `stress` demo logs
   `quads=2800, drawCalls=2, largestBatch=2500`.
6. **Audio is minimal**: single source per clip, no buffer sharing/pooling, no music streaming or
   mixer; audible retrigger/impact tones are limited (cooldown used in physics demo).
7. **Input/platform polish**: no mouse capture/cursor modes, no gamepad, no UI to pick demos without
   restarting.
8. **Cross-platform runtime still unverified**: only macOS runtime was exercised; OpenAL Soft
   bundling for Windows/Linux remains a packaging task.

Phase 9 (demo feedback iteration) is tracked in `docs/phase-9-plan.md` / ADR-013.

Phase 11 added the `3d` demo (`Camera3D`, `Mesh`/`MeshRenderer`/`Renderer3D`, depth testing, lit
shader) and a UI HUD overlay; see `docs/phase-11-plan.md` / ADR-016. Visual check confirmed
perspective plane, depth-occluded lit cubes and textured cube rendering.

Interactive verification status (updated after synthetic mouse input became available):

- Verified with real mouse events: `--demo=lighting` cursor light pool/shadows follow mouse movement,
  wheel zoom changes scale, red window close button exits with code 0; `--demo=ui` button clicks
  (`Increment Counter`, `Play Tone`, `Toggle World Label`) update state/log; `--demo=physics` left
  clicks spawn `SpawnBall1`/`SpawnBox2` at the cursor.
- Verified with real keyboard events + macOS screenshots: `--demo=snake` starts with Space/arrow keys,
  turns with arrow keys, reaches GameOver on wall collision, restarts with R and exits with Escape;
  `--demo=tetris` starts with Space, moves/rotates with arrows, hard-drops with Space (score and next
  piece update), pauses/resumes with P, reaches GameOver after stacking, restarts with R and exits
  with Escape. Ready/running/paused/game-over overlays for both demos checked visually.
  `--demo=sensor` moves the ghost with held D into the guard's sweeping cone, logging
  `Sensor 'Guard' detected 'Ghost' (...)` and `lost 'Ghost'` transitions plus HUD/ghost color
  changes; walls/crates block the cone and the lamp trigger ring is visible; Escape exits with 0.
  `--demo=architecture` fits all 19 nodes via F, zooms with the mouse wheel around the cursor,
  selects a node (detail inspector shows KEY PARTS / DEPENDS ON / USED BY), and exits with Escape;
  initial view, fit-all view, minimap and detail panel checked via screenshots.
- Still not verified interactively: WASD/arrow camera/player movement in the earlier non-arcade demos
  and audible audio output (OpenAL initialization/playback was verified programmatically in Phase 7;
  tones were not audibly confirmed in this pass).

Phase 11 3D rendering (`--demo=3d`, accepted): perspective camera, depth-tested ground plane, rotating
rounded dice with geometric pips, colored cubes, UI HUD.

Phase 12 procedural assets (`--demo=graybox`, implemented): 2D marker textures now 256×256 with 4×4
supersampled anti-aliased coverage; 2D prototype strip + 3D graybox modular level + UI HUD. Visual
check confirmed smooth circle/triangle markers, grid ground, ramp/stairs/pillars/doorway/sphere/cylinder.

Phase 13 model demo (`--demo=model`, implemented, owner acceptance pending): imports
`Assets/Models/crate.obj` through `AssetManager`/`ObjMeshLoader` (24 verts / 36 indices, bounds
±0.7), displays a Repeat-wrapped 2×2 tiled UvGrid ground, a checker-textured OBJ crate, an
alpha-cutout marker plane (`AlphaCutoff=0.5`, `CullMode=None`) whose transparent corners are
discarded, and a UI HUD; window requests `msaa=4x`. Visual screenshot confirmed tiled ground, textured
crate, cutout disc without quad transparency artifacts, smooth edges and HUD.

Phase 14 Step 1 (2D culling): stress demo periodic log now includes `render: ... culled=N ...`;
`Renderer2D.Begin(camera)` culls offscreen sprites by world AABB by default.

Phase 14 Step 2 (2D sorting/flip): Sandbox world pass uses `Renderer2D.DrawSprites(Scene)`, so
`SpriteRenderer.SortingOrder` (stable ties) and `FlipX`/`FlipY` are honored; default order 0 keeps
existing demo visuals identical.

Phase 14 Step 3 (texture atlas): `SpriteAtlasBuilder`/`SpriteAtlas` available in `Engine.Assets` for
packing multiple images/regions into one batched texture; demo/benchmark integration is scheduled for
Step 4.

Phase 14 Step 4 (`--demo=atlas`, accepted): 244 sprites total (240 visible
+ 4 offscreen). Left group uses 4 separate procedural textures; right group uses 1 packed `SpriteAtlas`
with `SourceRegion`. Smoke log: `quads=240, culled=4, drawCalls=121, textureSwitches=120,
largestBatch=120` (120 unbatched flushes + 1 atlas batch). Visual screenshot confirmed both groups
render identical checker/circle/arrow/gradient patterns with correct alignment and padding; HUD
explains the comparison; field clear of HUD. Sandbox now passes world-pass stats (after world `End`,
before UI) to `OnRenderComplete`.

Phase 15 Step 1 (UI images/textured buttons): `UIImage` and textured `UIButton` state textures/regions
implemented in `Engine.UI` with tests; `--demo=ui` now shows a bottom-left panel with a spritesheet
region image, a `FlipX` image and a textured button cycling normal/hover/pressed frames (visual
screenshot verified).

Phase 15 Step 2 (9-slice): `UINineSliceImage` widget (border insets, 9-quad/stretch rendering,
small-rect border scaling, validation) added to `Engine.UI` with tests; `--demo=ui` shows a generated
framed 9-slice widget with centered label.

Phase 15 Step 3 (UI performance): viewport layout dirty/screen-size caching (single resolve across
`Update`/`Draw`), reusable stable-sorted viewport list + single-pass button collection, index-based
draw traversal, `stackalloc` nine-slice spans, per-widget `TextLayoutCache`, `UIStats` diagnostics.

Phase 15 Step 4 (`--demo=ui`, implemented; owner acceptance pending): bottom-left panel expanded with
region image, textured button, FlipX image, 148×38 9-slice frame, 60×12 scaled-border 9-slice and
live `UIStats` readout; periodic log every 30 frames shows steady state
`viewports=4, visible=4, buttons=4, layoutResolves=0, drawPasses=4, drawnElements=24,
nineSliceQuads=15, textBuilds=0, textHits=16`; all 8 demo smoke runs exit 0 and macOS visual
screenshot verified. Phase 15 all steps implemented, awaiting owner acceptance.

Phase 16 2D lighting (`--demo=lighting`, ADR-024): `PointLight2D` + `BoxOccluder2D` components,
`Lighting2DRenderer` CPU lightmap bake (default max 256px, aspect-correct; ambient + smooth radial
lights; hard box/polygon shadow rays with AABB prefilter), `Polygon2D` + editable `PolygonOccluder2D`
(convex/concave simple polygons; points editable via SetPoints/SetPoint/AddPoint/RemovePoint),
camera-bounds light culling + occluder relevance (camera bounds or any visible shadow-casting light
AABB), per-light AABB pixel loops and `Lighting2DStats`; `BlendMode.Multiply` (`DstColor/Zero`)
composites the lightmap over sprites; demo has 3 orbiting lights + cursor light and 13 occluders
(11 boxes + rotating concave arrow & pentagon polygons), HUD and periodic stats log (`lights=4,
occluders=13, lightmap=256x154, shadowRayTests≈60k–125k, avgFrame≈12–20 ms`). Review hardening
covered offscreen-light/occluder shadow culling, overexposure clamping, lightmap reallocation
failure safety and blend-mode restore. Screenshot verified colored light pools, box/polygon hard
shadow wedges and ambient darkness. This is CPU-baked prototype quality: no FBO/render-target shader
lighting, normal maps or soft shadows yet.

Arcade demos (`--demo=snake`, `--demo=tetris`): screen-space grid games drawn through
`Renderer2D.BeginScreen` solid quads and `TextRenderer.DrawScreenLayout` text, no new engine APIs,
packages or project edges. `snake` uses a 24×16 grid, 2-turn input queue, score-based speed ramp,
deterministic food stream and ready/running/paused/game-over/won overlays. `tetris` uses a 10×20
board, 7-bag randomizer, next preview, ghost piece, rotation wall kicks, soft/hard drop scoring,
line clears with level speed ramp and ready/running/paused/game-over overlays. Both log stats every
30 frames and were smoke-tested + keyboard/screenshot verified.

Current verification (Phase 16 + review pass + arcade demos + visibility sensors + architecture graph):
**377 tests pass** (Core 11, Mathematics 7, Scene 28, Rendering 77, Assets 55, Input 12, Animation 33,
Physics 28, Audio 21, Text 23, UI 36, Procedural 21, Models 19, Architecture 6), build 0 warnings,
format checks pass, all 13 demo smokes exit 0; mouse/keyboard verification listed above.

Architecture graph demo (`--demo=architecture`): Sandbox-only infinite-canvas node graph with 19
module nodes (every `Engine.*` module plus `Sandbox.Game`) listing key parts/types, and 60
dependency edges matching `docs/architecture/module-dependencies.md` (A → B = A depends on B). Supports
drag/WASD pan, wheel/+/- cursor zoom, click selection + pinned inspector, node dragging, hover edge
highlighting, F fit-all (right inspector inset), H reset layout/view, LOD text and a minimap with
viewport frame. No engine API, package or reference-edge changes; verifies via smoke, mouse/keyboard
and screenshots.

Gameplay visibility sensors (`--demo=sensor`, ADR-025): pure CPU `Visibility2D.TryRaycast`/
`HasLineOfSight` queries, reusable `VisibilityQuery` snapshots, `ComputeVisibilityPolygon` (smooth
visible-area polygons with occluder shadows), `VisibilityTarget2D` circle/box/polygon sample
targets, `VisibilitySensor2D` range/cone/360° sensors and `VisibilitySensorSystem` deterministic
scans with `TargetEntered`/`TargetExited` events; no graphics context or engine project/package
changes. The demo fills each sensor's visibility polygon via `Renderer2D.DrawTriangle` over a dark
range base: bright polygon = visible, dark wedges = wall shadows, crisp outlines around visible
boundaries. Covered by 11 new Rendering tests (10 in `Visibility2DTests`, 1 `Renderer2D.DrawTriangle`
batch/validation test) and the stealth demo; details in `docs/sensor-visibility.md`.

Next steps: owner acceptance of Phases 12, 13, 15 and 16; candidate directions: render-target/FBO GPU
lighting pipeline, Tilemap, Camera2D feel, particles, scene serialization/prefabs, audio
pooling/streaming, input/platform polish, glTF/advanced 3D, editor.
