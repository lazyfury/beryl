# ADR-009: Sprite Animation, Texture Regions, and Animation System Placement

- **Status:** Accepted (implemented in Phase 5)
- **Date:** 2026-12-23
- **Owner approval:** Approved

## Context

Phase 2B's `Renderer2D` always maps a sprite to the full texture (UV 0..1), and `SpriteRenderer` has no
notion of a sub-rectangle. Phase 4 added GPU texture assets (`TextureAsset`/`TextureLoader`) with
reference-counted lifetime. The next phase needs spritesheet-based frame animation: selecting regions
of one texture over time, updating them deterministically, and rendering them through the existing
batched 2D pipeline. The engine rules require components to be data/state (they never drive the game
loop), systems to own processing, `Engine.Scene` to stay backend-neutral, and no premature
abstractions.

## Problem

1. Where should texture-region data live and how should the renderer apply it without breaking the
   existing overloads/batching?
2. Should animation live in `Engine.Rendering` or a new `Engine.Animation` module, and in which
   direction may dependencies flow?
3. How is animation time advanced deterministically, and how do animators apply their current frame to
   sprites without components controlling the global loop?

## Considered alternatives

**A. Animation inside `Engine.Rendering`.** Fewest projects, but bloats rendering with timing/gameplay
state, makes a future 3D/animation system harder to separate, and contradicts the roadmap's planned
`Engine.Animation` module. Rejected.

**B. `Engine.Animation` independent of `Engine.Rendering` (pure data; app copies region to sprite).**
Keeps animation fully decoupled, but every game must write the same glue loop to apply regions, and
integration tests cannot verify end-to-end scene → animator → `SpriteRenderer` wiring. Rejected for
Phase 5; the system can still be used standalone if needed.

**C. `Engine.Animation` with a scene system that writes `SpriteRenderer.SourceRegion` (chosen).**
One-way edges `Animation → Scene`, `Animation → Rendering`, `Animation → Graphics`; `Rendering` never
knows about animation. Mirrors the existing `Rendering → Scene` pattern (rendering reads scene data).
The animator holds only data/timing; the system is invoked by the application (or a future scene
scheduler) with elapsed seconds.

**D. Store a `SpriteRenderer` reference inside the animator and update it in `Advance`.** Tighter
coupling and hidden side effects; makes animator behavior depend on attachment order and complicates
tests. Rejected.

## Decision

1. **Texture regions in `Engine.Graphics`.** Add a pixel-space `TextureRegion` value type
   (`X`, `Y`, `Width`, `Height`; non-negative origin, positive size). `Renderer2D` normalizes regions
   against the bound texture's `Width`/`Height` (top-left UV origin, matching decoded image rows),
   validates that the region lies inside the texture, and throws a clear `ArgumentException` when it
   does not. `null` region means full texture. A `null` texture ignores the region and draws a solid
   colored quad.
2. **Renderer API compatibility and batching.** `SpriteRenderer` gains `TextureRegion? SourceRegion`
   (default `null`). `Renderer2D` gains a `DrawSprite(..., TextureRegion? region)` overload; the
   existing 4-argument overload forwards with `null`. The batch key remains the texture only:
   different regions of the same texture still batch into one draw call (per-quad UVs); texture changes,
   capacity limits, and `End()` still flush as before.
3. **New `Engine.Animation` module.** References `Engine.Scene`, `Engine.Rendering` and
   `Engine.Graphics` (one-way, acyclic). Contains:
   - `SpriteAnimationFrame`: `TextureRegion Region`, `float Duration` seconds.
   - `SpriteAnimationClip`: non-empty ordered frames, all durations `> 0`, `bool Loop` (default
     `false`), computed `TotalDuration`.
   - `SpriteAnimator : Component` (parameterless ctor for `Entity.AddComponent<SpriteAnimator>()`):
     `Clip`, `Speed` (`>= 0`, default 1), `IsPlaying`, `CurrentTime`, `CurrentFrameIndex`,
     `CurrentRegion`; `Play(clip)`, `Stop()`, `Advance(float deltaSeconds)`.
   - `SpriteAnimationSystem`: `Update(Scene scene, float deltaSeconds)` iterates `scene.Entities` in
     insertion order, advances every `SpriteAnimator`, then—if the animator has a clip and the entity has
     a `SpriteRenderer`—assigns `SpriteRenderer.SourceRegion = animator.CurrentRegion`.
4. **Timing semantics.** Frames occupy `[start, end)` intervals of elapsed time. `Play(clip)` sets
   elapsed time to 0, frame index to 0, and `IsPlaying = true`. `Advance(delta)` ignores `delta <= 0`,
   stopped animators, and `null` clips; otherwise adds `delta * Speed`:
   - looping clips wrap elapsed time modulo `TotalDuration`;
   - non-looping clips clamp to `TotalDuration` (last frame) and set `IsPlaying = false`;
   `Speed == 0` freezes progression without changing play state. `Stop()` clears `IsPlaying` and
   resets elapsed time and frame index to 0. `CurrentRegion` is `null` when no clip is assigned.
5. **Component/system rules.** `SpriteAnimator` is state only and never advances itself or touches the
   loop; `SpriteAnimationSystem` is processing invoked explicitly by the application with frame delta
   (Phase 5 Sandbox calls it in `OnUpdate` with `(float)time.DeltaTime.TotalSeconds`). Animators hold
   only regions (no GPU/resource handles), so GPU ownership stays with `SpriteRenderer.Texture` /
   asset handles.
6. **Sandbox demo.** Add `Assets/Textures/sandbox-spritesheet.png` (4 horizontal 64×64 frames) copied to
   output; load it via `AssetManager`/`TextureAsset`; add an animated entity with a looping 4-frame clip
   (~0.15 s/frame). Existing scene entities, input controls, smoke mode and teardown order are unchanged.

## Consequences

- Spritesheet animation works through the existing batched 2D pipeline without extra draw calls for
  same-texture frames; backend contracts remain unchanged and no GL/Silk types leak.
- `Engine.Animation` is a pure CPU module (no Core/Platform/OpenGL refs) and is fully unit-testable with
  deterministic deltas; `Engine.Rendering` stays independent of animation.
- Public API additions: `TextureRegion` in `Engine.Graphics`; `SpriteRenderer.SourceRegion` and a
  `Renderer2D.DrawSprite` overload; new `Engine.Animation` module. Existing rendering call sites remain
  source-compatible.
- Animation state machines, events, pivots, fixed-step scheduling and editor timelines are deferred;
  `SpriteAnimationSystem` currently runs in variable update, so extremely frame-rate-dependent
  gameplay timing must be designed before relying on it for simulation.
- Path-based asset identity from Phase 4 remains; the spritesheet is referenced by path in Phase 5.
