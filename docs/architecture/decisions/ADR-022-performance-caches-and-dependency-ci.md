# ADR-022: Physics/Text Caching, Read-Only Views and Dependency CI

- **Status:** Accepted (P1 follow-up hardening/performance pass, implemented)
- **Date:** 2026-12-23
- **Owner approval:** Requested by owner as continuation of ADR-021 review follow-ups

## Context

After the P0 hardening pass (ADR-021), the review left five P1 items:

- `PhysicsSystem` performed an O(Bodies × Entities) membership scan per fixed step and repeated
  `TryGetComponent<Rigidbody2D>` lookups per body in create/gravity/sync phases.
- `TextRenderer.DrawWorldLabels` recomputed `TextLayoutOptions` and full text layout for every
  world-space `TextLabel` every frame (UI labels already had a layout cache).
- Hot scene/glyph traversals used `foreach` over `IReadOnlyList<T>` interface properties, causing
  enumerator boxing allocations per frame/step.
- Public collection properties returned backing `List<T>` instances as `IReadOnlyList<T>`, allowing
  callers to downcast and mutate internal state.
- The documented dependency graph had no automated enforcement and the repository had no CI.

## Decision

1. **Physics state cache**: `SceneState.Bodies` stores `BodyState(AetherBody Body, Rigidbody2D
   Rigidbody)`. Entity membership uses the O(1) `Entity.IsDestroyed`/`Entity.Scene` invariant instead
   of scanning `scene.Entities` per body; `Rigidbody2D` is cached per body entry and reused by
   gravity/sync. Replacing a `Rigidbody2D` component rebuilds its Aether body. Entity/component loops
   in `PhysicsSystem` use indexed loops.
2. **World text layout cache**: internal `WorldTextLayoutCache` per `TextLabel` keyed by font
   reference, text (ordinal), font size, raster scale (`PixelsPerUnit`), alignment, wrap width,
   word wrap and line spacing; invalidates on change or disposed font. `TextRenderer.DrawWorldLabels`
   uses the cache, iterates scene entities and glyph lists by index, and exposes
   `TextRendererStats` (`LastWorldLayoutStats`: build/hit counts).
3. **Indexed hot paths**: `Renderer2D.DrawSprites`, `Renderer3D.DrawScene`,
   `SpriteAnimationSystem.Update`, `TextRenderer` world/screen glyph loops, `Scene.DestroyEntity`,
   `PhysicsSystem` loops, `PhysicsPlaygroundDemo.DespawnFallenBodies` and `OpenGLVertexArray` layout
   validation iterate by index instead of boxing interface enumerators.
4. **Read-only public collections**: `Scene.Entities`, `Entity.Components`, `Transform.Children`,
   `UIViewport.Elements` and `UIElement.Children` return cached `ReadOnlyCollection<T>` views over
   their backing lists (same `IReadOnlyList<T>` type, indexable, no downcast mutation).
5. **Automated dependency rules + CI**: new `Tests/Engine.Architecture.Tests` parses `*.csproj`
   files and asserts exact allowed project-reference and package ownership, composition-root/test
   boundaries, no cycles, all projects are in `Beryl.sln`, and `Engine.Runtime` has no Rendering
   reference. `.github/workflows/ci.yml` runs restore, Release build with `-warnaserror`, Release
   tests and all three `dotnet format --verify-no-changes` checks on push/PR.

## Consequences

- Plus: fixed-step physics work no longer scales with bodies × entities or repeated component
  searches; unchanged world labels allocate no layout per frame; hot traversals avoid enumerator
  boxing; public collections cannot be mutated through casts; dependency rules are enforced in
  tests and CI; new tests: physics/read-only/scene/UI/text/architecture (total 349).
- Minus/limits: `Transform.WorldMatrix` caching, glyph atlas eviction/LRU, renderer sort caching,
  input polling optimization and P2 API validation items remain follow-ups. World label layout cache
  holds one `TextLayoutResult` per label. Collider property changes still do not resync fixtures.
- Verification: build (Debug + Release `-warnaserror`) 0 warnings; 349 tests pass; `dotnet format`
  whitespace/style/analyzers pass; all 8 Sandbox demo smoke runs exit 0.
