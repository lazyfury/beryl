# Phase 5 Plan — Sprite Animation System and Texture Regions

**Status: Implemented** — automated checks, smoke run and visual animation verified; owner acceptance
pending.

Phase 5 follows Phase 4 (asset system: paths, reference-counted cache/handles, texture assets;
accepted). It adds spritesheet texture regions to the 2D renderer and a backend-agnostic sprite
animation module driving frame selection deterministically.

Rules from [`AGENTS.md`](../AGENTS.md) and ADRs 001–008 apply unchanged. The animation decisions are
recorded in [ADR-009](architecture/decisions/ADR-009-sprite-animation.md) (Accepted — owner approved,
implemented).

## 1. Scope

In scope:

- `TextureRegion` value type in `Engine.Graphics`: pixel-space sub-rectangle (X, Y, Width, Height) for
  spritesheets, validated at construction (non-negative origin, positive size).
- `Engine.Rendering`:
  - `SpriteRenderer.SourceRegion` (`TextureRegion?`; `null` = full texture).
  - `Renderer2D.DrawSprite` overload accepting an optional `TextureRegion?`; existing 4-argument
    overload keeps full-texture behavior. Region UVs map top-left-origin pixel regions onto the quad;
    bounds are validated against the bound texture; batching stays keyed by texture (different regions
    of the same texture still batch); a `null` texture ignores the region and draws a solid quad.
- New `Engine.Animation` project:
  - `SpriteAnimationFrame` (`TextureRegion Region`, `float Duration` seconds).
  - `SpriteAnimationClip` (ordered frames, `Loop` flag, total duration, validation).
  - `SpriteAnimator : Component` (parameterless for `Entity.AddComponent<SpriteAnimator>()`):
    clip, speed, play state, elapsed time, current frame index/region, `Play`, `Stop`, `Advance`.
  - `SpriteAnimationSystem`: advances all `SpriteAnimator` components in a scene and applies
    `CurrentRegion` to each entity's `SpriteRenderer.SourceRegion` (when the animator has a clip).
- Sandbox demo: a 4-frame horizontal spritesheet asset (`Assets/Textures/sandbox-spritesheet.png`,
  256×64 = four 64×64 frames) loaded through the existing `AssetManager`, animated by a looping clip
  and updated from the application's variable update using `GameTime.DeltaTime`.
- Tests: texture region UVs/validation/batching in `Engine.Rendering.Tests`; clip/animator timing,
  loop/non-loop boundaries, speed, play/stop, and system integration in `Tests/Engine.Animation.Tests`.
- Documentation: ADR-009, module dependencies, overview/README/AGENTS status.

Out of scope (unchanged from roadmap):

- Animation state machines/transitions, blend trees, events/callbacks, sprite pivots/packing/trimming,
  per-frame collision shapes, skinned/mesh animation, 3D animation, audio sync.
- Asset import pipeline/GUIDs, hot reload, asynchronous loading, editor timeline, physics, audio,
  Vulkan.

## 2. Architecture (owner approved)

See [ADR-009](architecture/decisions/ADR-009-sprite-animation.md). Summary of the decisions:

1. **Texture region placement.** `TextureRegion` lives in `Engine.Graphics` as a shared pixel-space
   data type; `Renderer2D` normalizes it against `ITexture.Width/Height` at draw time. No GL/Silk types.
2. **Animation module placement.** New `Engine.Animation` project referencing `Engine.Scene`,
   `Engine.Rendering` and `Engine.Graphics` (one-way). `Engine.Rendering` never references
   `Engine.Animation`; future renderers are not coupled to animation.
3. **Component + system model.** `SpriteAnimator : Component` holds pure timing/frame state and does not
   drive the game loop; `SpriteAnimationSystem` is called by the application/scene code with elapsed
   seconds and copies the animator's current region into the sibling `SpriteRenderer`. This matches the
   existing component rules (components data, systems processing, scene ownership).
4. **Timing semantics.** Durations and deltas are `float` seconds. Frame selection is deterministic:
   frames cover `[start, end)` intervals; looping wraps elapsed time modulo total duration;
   non-looping clamps to the last frame and stops; `Speed` scales elapsed time (`>= 0`);
   `Advance(delta <= 0)` is a no-op; `Stop()` resets elapsed time/frame and clears play state.
   Time base is provided by the caller, so no `Engine.Core` dependency and tests use direct deltas.
5. **Batching policy unchanged.** Region changes on the same texture do not force a flush (vertices
   carry per-quad UVs); texture changes/capacity/`End` still flush exactly as in Phase 2B.
6. **Sandbox integration.** Composition root loads the spritesheet through `AssetManager`/`TextureAsset`;
   the application adds an animated entity (`SpriteAnimator` + `SpriteRenderer`), calls
   `SpriteAnimationSystem.Update(scene, (float)time.DeltaTime.TotalSeconds)` in `OnUpdate`, and keeps
   all existing 2B/3B/4B demo entities and input controls unchanged.

## 3. Milestone 5 Waves

| Wave | Work package | Key deliverables | Status |
| --- | --- | --- | --- |
| 1 | Architecture contracts | Finalize/approve ADR-009; define `TextureRegion`, `SpriteRenderer.SourceRegion`, `Renderer2D` region overload, `SpriteAnimationFrame`, `SpriteAnimationClip`, `SpriteAnimator`, `SpriteAnimationSystem`; update docs | Done |
| 2 | Texture regions + renderer | Implement `TextureRegion`, region UV generation/bounds validation in `Renderer2D`, batching behavior; add rendering tests | Done |
| 3 | Animation core + tests | Create `Engine.Animation` (`Engine.Scene`, `Engine.Rendering`, `Engine.Graphics` refs); implement clip/animator/system and deterministic timing tests | Done |
| 4 | Sandbox demo | Add spritesheet asset + content copy, load via `AssetManager`, wire animation system in `OnUpdate`, keep smoke mode/input/demo intact | Done |
| 5 | QA | Build 0 warnings, full test run, dependency audit, smoke run, visual check, docs status update | Done |

## 4. Acceptance Criteria

Automated:

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: existing 105 tests plus new tests covering:
  - `TextureRegion` validation (negative origin, non-positive size);
  - `Renderer2D` region UVs (top-left origin mapping), region bounds validation against texture size,
    full-texture default via existing overload, multiple regions of the same texture batched into one
    draw call, `null` texture ignoring region;
  - `SpriteAnimationClip` validation (empty frames, non-positive duration, total duration);
  - `SpriteAnimator`: `Play` starts at frame 0, elapsed time advances frames, exact frame boundary
    behavior, loop wrap, non-loop clamp/stop at last frame, `Speed` scaling, `Speed = 0`, negative/zero
    delta no-op, `Stop` resets state, `CurrentRegion` null without clip;
  - `SpriteAnimationSystem`: advances animators in scene order, applies current region to sibling
    `SpriteRenderer`, handles entities without animator/renderer/clip, respects destroyed entities;
  - `Engine.Animation` has no Core dependency and `Engine.Rendering` has no Animation reference.
- Dependency audit: `Engine.Animation → Engine.Scene, Engine.Rendering, Engine.Graphics` only; no
  OpenGL/Silk/Platform references; graph acyclic; no new packages.
- Sandbox smoke run exits with code 0 and ordered teardown logs.

Manual (macOS first, Windows/Linux when available):

- Spritesheet entity visibly animates (4 distinct frames, ~0.15 s each, looping) alongside the existing
  rotating textured sprite, orbiting quad and colored quads.
- Input controls (pan/zoom/Escape) and window resize still behave as accepted in Phase 3.
- No visual bleeding/cropping issues from texture regions; window title/version log reflects Phase 5.

## 5. Planned Module Edges

| Edge | Reason | Status |
| --- | --- | --- |
| `Engine.Animation → Engine.Scene` | `SpriteAnimator : Component` | Added (Phase 5) |
| `Engine.Animation → Engine.Rendering` | `SpriteAnimationSystem` writes `SpriteRenderer.SourceRegion` | Added (Phase 5) |
| `Engine.Animation → Engine.Graphics` | Uses `TextureRegion` | Added (Phase 5) |
| `Sandbox.Game → Engine.Animation` | Demo application drives `SpriteAnimationSystem` | Added (Phase 5) |
| `Tests/Engine.Animation.Tests → Engine.Animation, Engine.Scene, Engine.Rendering, Engine.Graphics` | Unit tests with scene/rendering fakes | Added (Phase 5) |

`Engine.Rendering` must not reference `Engine.Animation`; `Engine.Scene`, `Engine.Core`, `Engine.Input`,
`Engine.Assets` and `Engine.Graphics` remain animation-free. No new third-party packages.

## 6. Delivered (Phase 5)

- `Engine.Graphics`: `TextureRegion` (validated pixel region).
- `Engine.Rendering`: `SpriteRenderer.SourceRegion`; `Renderer2D.DrawSprite(..., TextureRegion?)` overload
  with region UV normalization, texture-bounds validation, same-texture batching, and null-texture passthrough.
- `Engine.Animation` (new project; refs Scene, Rendering, Graphics): `SpriteAnimationFrame`,
  `SpriteAnimationClip`, `SpriteAnimator : Component`, `SpriteAnimationSystem` with deterministic
  `[start, end)` frame timing, loop wrap, non-loop clamp/stop, speed scaling, and idempotent stop semantics.
- `Sandbox.Game`: new 4-frame 64×64 spritesheet (`Assets/Textures/sandbox-spritesheet.png`, 256×64) loaded
  through `AssetManager`/`TextureAsset`; animated entity driven by `SpriteAnimationSystem` in `OnUpdate`;
  renderer sends `SourceRegion`; existing sprite/quads/input/smoke mode unchanged.
- Tests: 20 rendering tests (+5 region tests) and new `Tests/Engine.Animation.Tests` (33 tests: clip
  validation/immutability, animator defaults/play/stop/advance/loop/non-loop/speed/delta validation,
  system integration with scene entities).

## 7. Verification

Automated (macOS, .NET SDK 10.0.405):

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 143 passed, 0 failed (Core 11, Mathematics 4, Scene 24, Rendering 20, Assets 39,
  Input 12, Animation 33).
- Sandbox smoke run `--exit-after-frames=30`: exit code 0; logs show both textures loaded
  (64×64 sprite, 256×64 spritesheet), 8 entities, ordered teardown.
- Visual check (macOS window screenshots): window title `MyGameEngine Sandbox — 2D Renderer + Input +
  Assets + Animation`; animated spritesheet entity shows changing frames (yellow up arrow → blue down
  arrow across captures) alongside rotated textured sprite, orbiting quad and colored quads; first
  spritesheet generation bug (frames 1–3 transparent) was caught by the screenshot and fixed.
- Dependency audit: `Engine.Animation` references only Scene/Rendering/Graphics; no OpenGL/Silk/Platform/
  Core references; `Engine.Rendering` has no Animation reference; graph acyclic; no new packages.

Manual / platform checks:

- Input controls remain accepted from Phase 3; Windows/Linux runtime remains unverified.
- Owner acceptance of Phase 5 is pending.

## 8. Risks and Notes

- **Frame boundary semantics:** floating-point elapsed time can land exactly on a boundary; tests must
  lock the `[start, end)` convention and loop wrap behavior. `float` seconds is adequate for Phase 5;
  if deterministic replay needs `TimeSpan`/ticks later, the animator API can accept a time source
  without changing clips.
- **Variable vs fixed update:** Sandbox advances animation in the variable update using frame delta;
  gameplay-affecting timing should eventually move to fixed update or a scene system schedule. Document
  this clearly.
- **Texture bounds:** region validation uses the currently bound `ITexture` dimensions; a region larger
  than the texture throws a clear `ArgumentException` at draw time. `TextureAsset` guarantees texture
  lifetime via handles, so animators hold regions only (no GPU handles).
- **Component/system rules:** `SpriteAnimator` does not drive the game loop; the application/system
  advances it. System iteration order follows `Scene.Entities` insertion order; destroyed entities are
  skipped.
- **No new dependencies:** animation is pure CPU timing logic; spritesheet demo asset is generated
  locally and committed under `Assets/Textures/`.
- **Platform checks:** macOS is the verified platform; Windows/Linux runtime remains unverified.

## 9. Change Control

- `Engine.Graphics` gains `TextureRegion`; `Engine.Rendering` gains `SpriteRenderer.SourceRegion` and a
  `Renderer2D.DrawSprite` overload (existing overload remains compatible); `Engine.Core`,
  `Engine.Scene`, `Engine.Input`, `Engine.Assets`, `Engine.Runtime` public APIs stay unchanged.
- New public module `Engine.Animation` and its project edges require owner approval of ADR-009 before
  implementation.
