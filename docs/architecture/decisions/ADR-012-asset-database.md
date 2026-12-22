# ADR-012: Asset Database and Stable Asset UUIDs (`.meta` Sidecars)

- **Status:** Deferred (proposed; Phase 8 paused)
- **Date:** 2026-12-23
- **Owner approval:** Pending

## Context

Phase 4 introduced path-keyed assets (`AssetPath`, `AssetManager` cache/handles) and ADR-008
explicitly deferred Unity-style editor GUIDs to a later serialization/editor phase. Phase 8 now needs
stable asset identities so future scene/prefab serialization and editor tooling can reference assets
independently of file location, while the runtime cache can stay deterministic and path-keyed.

## Problem

What identity model, persistence format and API should stable asset IDs use so that:
- references survive asset renames/moves when metadata is preserved,
- malformed/duplicate metadata is detected rather than silently corrupting references,
- runtime loading/caching semantics stay simple and deterministic,
- no editor/import pipeline or new third-party package is required yet.

## Considered alternatives

**A. Keep paths as the only identity (status quo).** Simple, but renaming/moving an asset breaks saved
references and gives no stable key for serialization. Rejected for editor/serialization readiness.

**B. Central manifest (`assets.json`) mapping paths to GUIDs.** Single file is easy to load, but
renames must rewrite the manifest, merge conflicts concentrate in one large file, and an asset moved
without editing the manifest keeps a stale path entry. Rejected.

**C. Per-asset `.meta` sidecar JSON (chosen).** Each asset has `<file>.meta` containing its GUID
(Unity-style). Moving/renaming the asset together with its `.meta` preserves identity with no central
rewrite; conflicts stay localized; `.meta` files are source-controlled alongside assets. Requires
scanning/validation and discipline to keep metas paired.

**D. Content hash as identity.** Changes whenever the asset is edited/re-imported; unsuitable for
persistent references. Rejected.

**E. In-memory random IDs only.** Not stable across runs; defeats the purpose. Rejected.

## Decision

1. **`AssetId`.** Readonly value type wrapping a non-empty `Guid`; `AssetId.New()` creates a random
   Guid; canonical string form is lowercase 32-hex (`"N"`); `Parse`/`TryParse` accept standard Guid
   forms and reject empty/unparseable values. No global mutable ID state.
2. **`.meta` sidecar format.** `<asset file>.meta`, UTF-8 JSON:
   ```json
   {
     "version": 1,
     "guid": "0123456789abcdef0123456789abcdef"
   }
   ```
   `version` must equal `1`; `guid` must parse to a non-empty Guid. Unknown JSON fields are ignored for
   forward compatibility. Malformed JSON/missing fields/unsupported versions/invalid GUIDs throw
   `AssetDatabaseException` with the offending path.
3. **`AssetDatabase`.** Constructed with a content root (validated/resolved to full path); scans
   recursively in deterministic sorted order, ignoring `.meta` files and hidden files/directories
   (names starting with `.`). Scanning is read-only; existing `.meta` files are loaded into an
   in-memory bidirectional index (`AssetPath ↔ AssetId`). Assets without `.meta` are counted as assets
   but have no ID until explicitly imported.
   - `TryGetId(relativePath/AssetPath, out AssetId)` and `TryGetPath(AssetId, out AssetPath)` /
     `GetPath(AssetId)` resolve mappings.
   - `GetOrCreateId(relativePath)` returns the existing ID or creates a `.meta` with `AssetId.New()`
     next to an existing asset file (throws clear `AssetDatabaseException` for missing files/write
     failures).
   - `EnsureMetaFiles()` creates missing `.meta` files for all discovered assets and returns the count
     created, preserving existing IDs.
   - `Refresh()` rescans and rebuilds the index atomically (on duplicate/malformed entries the previous
     index remains intact and an `AssetDatabaseException` is thrown).
   - Duplicate GUIDs across assets throw `AssetDatabaseException` listing paths; orphan `.meta` files
     without an asset file are ignored.
4. **Runtime cache separation.** `AssetManager` remains keyed by `(Type, AssetPath)`; Phase 8 does not
   change cache keys or loading APIs. Serialization/editor code resolves `AssetId → AssetPath` through
   `AssetDatabase` and then loads by path. Renaming/moving an asset together with its `.meta` and
   rescanning yields the same ID with the new path.
5. **Content root.** The composition root uses the game's `Assets` output directory as the shared
   content root for both `AssetManager` and `AssetDatabase`; Sandbox asset paths become
   content-relative (`sandbox-sprite.png`, `sandbox-spritesheet.png`, `Audio/sandbox-tone.wav`) and
   committed `.meta` files are copied to output. The Sandbox creates the database, logs counts/IDs, and
   loads assets by resolving committed IDs to paths.
6. **Module/package impact.** All additions live in `Engine.Assets` using BCL `System.Text.Json` and
   `Guid`; no new packages, projects or reference edges. `Engine.Assets` keeps referencing only
   `Engine.Graphics`.
7. **Future use.** Scene/prefab serialization (next phase) will persist `AssetId`s for asset
   references; the `.meta` `version` field provides a migration path for import settings/sub-asset IDs
   later.

## Consequences

- Assets gain stable, human-readable UUIDs persisted beside them; moving/renaming with `.meta` keeps
  references valid, and duplicate/malformed metadata fails loudly with diagnostics.
- Runtime loading/caching stays simple and deterministic; `AssetDatabase` is an additive layer that
  serialization/editor code can consume without breaking existing APIs.
- `.meta` files become source-controlled artifacts in the content root; forgetting/deleting one
  creates a new random ID on import, and bad merges can duplicate IDs (detected by scan).
- Scanning is synchronous and single-threaded, ignores hidden files, and does not repair/modify
  existing metadata except explicit `GetOrCreateId`/`EnsureMetaFiles` calls.
- No new dependencies; GUID randomness is confined to creation, and tests verify persistence/format
  rather than exact values.
