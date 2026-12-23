# ADR-021: Asset Resource Limits, Path Containment and Rendering Exception Safety

- **Status:** Accepted (hardening pass, implemented)
- **Date:** 2026-12-23
- **Owner approval:** Requested by owner after full architecture/performance/security review

## Context

A full review of the engine found several defensive gaps that should be closed before growing
additional modules (Tilemap, editor, serialization):

- Asset loaders read whole files and allocated from untrusted dimensions/counts with no upper bounds
  (image decompression bombs, huge OBJ record counts/line lengths, oversized WAV/font files,
  unbounded glyph atlas pages).
- `OpenGLTexture.UpdateRegion` used `int` addition in its bounds check and did not validate
  `GL_MAX_TEXTURE_SIZE`; texture/buffer/VAO creation and updates reset global GL bindings, which
  could desynchronize `Renderer2D`'s cached texture binding during dynamic glyph uploads.
- `AssetPath` rejected `..`/absolute paths but did not reject control/colon/Windows device names,
  and `AssetManager` did not verify canonical/symlink containment under the content root.
- Exception paths could leave state inconsistent: `Component.Attach/Detach` and
  `Entity.AddComponent` lacked rollback, `Renderer2D/3D` could remain in a drawing state if
  `Begin`/`End` threw, and `SandboxApplication.Dispose` could skip renderer disposal if demo
  disposal threw.
- `Engine.Runtime` carried an unused `Engine.Rendering` project reference.

## Problem

Add defensive limits and exception safety without breaking existing public APIs or adding packages,
while keeping resource ownership and module boundaries explicit.

## Considered Alternatives

1. **Hard-coded constants per loader vs configurable `AssetLoadLimits` (chosen).** A shared
   immutable limits object in `Engine.Assets` with safe defaults and optional per-loader overrides
   lets tests/embedders tighten budgets and keeps limits explicit rather than scattered.
2. **Fail-open path resolution vs fail-closed canonical containment (chosen fail-closed).**
   Reject invalid characters/reserved names in `AssetPath` and resolve existing path components
   (including symlinks) against the canonical content root before loading.
3. **Explicit GL state save/restore vs global unbind-to-zero (chosen save/restore).** Save previous
   texture/array-buffer/VAO bindings and restore them in `finally` so resource creation/update
   during an active pass (dynamic glyph atlas upload) does not corrupt renderer cached state.
   A full device state-tracker abstraction remains future work.
4. **Best-effort cleanup vs exception aggregation (chosen aggregation).** `SandboxApplication.Dispose`
   always attempts both demo and renderer disposal and rethrows one exception or an
   `AggregateException`, matching `AssetManager` disposal semantics.

## Decision

Implement the hardening pass:

1. **`Engine.Assets.AssetLoadLimits`** (immutable, validated; `Default` static instance):
   `MaxFileBytes` (64 MiB), `MaxImageDimension` (8192), `MaxImagePixels` (33,554,432),
   `MaxObjLines`/`MaxObjLineLength`/`MaxObjFaceCorners`/`MaxObjPositions`/`MaxObjTexCoords`/
   `MaxObjNormals`, `MaxAudioSamples` (33,554,432), `MaxAudioSampleRate` (192,000).
   - `ImageLoader` pre-reads `ImageInfo` dimensions before decoding, checks file bytes/limits and
     rejects oversized dimensions/pixels; `TextureLoader` forwards limits.
   - `ObjMeshLoader` checks file/content length before parsing, scans lines without `Split('\n')`
     allocation of the whole file, limits lines/line length/corners/record counts, and rejects
     coordinate magnitudes above `1e9`.
   - `WavLoader` checks file bytes, max sample rate and sample count before allocation.
   - `TrueTypeFontLoader` checks file bytes; `TextRenderer` caps atlas pages per font/scale at 16.
   - `SpriteAtlasBuilder` bounds padding (`0..4096`) and uses `long` packing arithmetic.
2. **Path hardening**: `AssetPath.Parse` rejects control characters, `:` and Windows reserved device
   names (`CON`, `PRN`, `AUX`, `NUL`, `COM1-9`, `LPT1-9`); `AssetManager` canonicalizes and walks
   existing path components rejecting symlink/junction targets that resolve outside the content root.
3. **OpenGL robustness**: `OpenGLTexture.UpdateRegion` uses `long` bounds checks; texture creation
   validates dimensions against `GL_MAX_TEXTURE_SIZE`; texture/buffer/VAO create/update restore prior
   GL bindings in `finally`; `OpenGLGraphicsDevice.SetScissor` validates against framebuffer bounds.
4. **Exception safety**: `Component.Attach` rolls back `Entity` on `OnAttach` failure; `Detach`
   clears `Entity` in `finally`; `Entity.AddComponent` removes the component if attach fails;
   `Renderer2D`/`Renderer3D` reset pass state on setup/End exceptions; `SandboxApplication.Dispose`
   always disposes demo and renderer and aggregates errors.
5. **Dependency cleanup**: remove unused `Engine.Runtime → Engine.Rendering` project reference and
   update `module-dependencies.md`.

## Consequences

- Plus: bounded memory/CPU behavior for untrusted asset files, reject-by-default path escapes,
  no GL binding desync during glyph uploads, predictable exception-state recovery, consistent
  dependency graph; no new packages/project edges (one removed).
- Minus/limits: these are defensive caps, not full sandboxing/fuzzing; decompression bombs that fit
  under configured caps remain possible; intermediate native GL drivers/StbTrueTypeSharp are trusted;
  glyph atlas eviction/LRU, world-text layout caching and further hot-path allocations remain
  follow-up performance work (P1/P2).
- Verification: new tests cover loader limits, reserved paths, symlink escape rejection, padding
  bounds, component rollback and renderer End reset (340 tests total); build 0 warnings; all 8
  Sandbox demo smoke runs exit 0; `dotnet format` whitespace/style/analyzers pass.
