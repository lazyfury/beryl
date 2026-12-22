# Phase 8 Plan — Asset Database and Stable Asset UUIDs (`.meta` Sidecars)

**Status: Paused (deferred)** — owner paused future feature phases to build capability demos and
re-evaluate priorities (`docs/demos.md`). Plan/ADR kept as a proposal for later; not implemented.

Phase 8 follows Phase 7 (audio; accepted). It introduces stable asset identities for editor and
serialization workflows: a `Guid`-backed `AssetId`, per-asset `.meta` sidecar files, and an
`AssetDatabase` that scans a content root and maps IDs to paths.

Rules from [`AGENTS.md`](../AGENTS.md) and ADRs 001–011 apply unchanged. The identity/database
decisions are recorded in [ADR-012](architecture/decisions/ADR-012-asset-database.md) (Proposed — owner
approval required before implementation). ADR-008 deferred editor GUIDs to the
serialization/editor phase; this phase implements that prerequisite while keeping the runtime cache
path-keyed.

## 1. Scope

In scope:

- `Engine.Assets` additions (no new project, no new packages; `System.Text.Json`/`Guid` from the BCL):
  - `AssetId`: readonly value type wrapping a non-empty `Guid`; `New()` creates a random ID; canonical
    string form is lowercase 32-hex (`Guid.ToString("N")`); `Parse`/`TryParse` accept standard Guid
    formats and reject empty/unparseable values.
  - `AssetDatabaseException` for database integrity/IO errors (malformed meta, duplicate IDs).
  - `.meta` sidecar format: `<asset file>.meta` UTF-8 JSON with `version` (currently `1`) and `guid`
    (canonical `"N"` string); unknown extra fields ignored for forward compatibility.
  - `AssetDatabase`: constructed with a content root (same root as `AssetManager`); recursively scans
    asset files (ignoring `.meta` files, hidden files/directories whose names start with `.`), loading
    existing sidecars without writing on scan; exposes:
    - `ContentRoot`, `AssetCount` (discovered assets), `IdentifiedAssetCount` (assets with IDs);
    - `TryGetId(string relativePath, out AssetId id)` and `TryGetId(AssetPath path, out AssetId id)`;
    - `GetPath(AssetId id)` / `TryGetPath(AssetId id, out AssetPath path)`;
    - `GetOrCreateId(string relativePath)`: returns existing ID or creates a new sidecar with `AssetId.New()`
      for an existing asset file (throws if the asset file does not exist / cannot be written);
    - `EnsureMetaFiles()`: creates missing `.meta` files for all discovered assets and returns the count
      created;
    - `Refresh()`: rescans the content root, rebuilding the index atomically (on error the previous
      index remains unchanged).
  - Scan rules: sorted deterministic traversal; malformed sidecar next to an asset, missing/invalid
    `version`/`guid`, duplicate GUIDs across assets, and path conflicts throw `AssetDatabaseException`
    with the offending path(s); orphan `.meta` files (without an asset file) are ignored; assets
    without `.meta` remain indexed by path but have no ID until `GetOrCreateId`/`EnsureMetaFiles`.
  - Runtime `AssetManager` remains path-keyed (no API changes): serialization/editor code resolves
    `AssetId → AssetPath` via `AssetDatabase` then loads by path. Renaming/moving an asset together
    with its `.meta` preserves the ID after `Refresh()`/rescan.
- Sandbox integration:
  - Commit `.meta` files next to the source assets (`sandbox-sprite.png.meta`,
    `sandbox-spritesheet.png.meta`, `Audio/sandbox-tone.wav.meta`) and copy them to output.
  - Use a dedicated content root `Path.Combine(AppContext.BaseDirectory, "Assets")` for both
    `AssetManager` and `AssetDatabase`; asset paths become content-relative (`sandbox-sprite.png`,
    `sandbox-spritesheet.png`, `Audio/sandbox-tone.wav`).
  - Composition root creates `AssetDatabase`, logs asset/ID counts, and `SandboxApplication` loads
    assets by resolving committed `AssetId`s to paths (demonstrating stable IDs); logs IDs. Existing
    visuals/input/animation/physics/audio/smoke/teardown behavior unchanged.
- Tests: extend `Tests/Engine.Assets.Tests` with `AssetIdTests` and `AssetDatabaseTests` covering ID
  parsing/formatting/empty rejection, sidecar JSON format/version, scan/index, missing meta,
  `GetOrCreateId` persistence across reload, `EnsureMetaFiles` only creates missing, rename with
  `.meta` preserves ID, orphan meta ignored, duplicate/malformed meta errors, `Refresh` picks up
  changes and retains previous index on failure, hidden files/dirs and `.meta` files ignored, path
  normalization, and content-root validation.
- Documentation: ADR-012, module-dependencies note (no new edges; Engine.Assets APIs only), overview/
  README/AGENTS status, lifecycle note that `.meta` files are source-controlled and content root is
  the `Assets` directory.

Out of scope (unchanged from roadmap):

- Scene/prefab serialization consuming `AssetId` (next phase), editor UI, asset import/reimport
  settings, drag-and-drop/move tooling, GUID remapping/repair tools, file watchers/hot reload,
  sub-asset IDs (e.g., spritesheet frames), multiple content roots, packed assets/Addressables,
  deterministic GUID seeds, concurrent/multi-threaded database access.
- Changing runtime `AssetManager` cache keys from paths to IDs in this phase (deferred; path resolution
  remains explicit).
- New packages or backend changes.

## 2. Proposed Architecture (owner approval)

See [ADR-012](architecture/decisions/ADR-012-asset-database.md). Summary of owner decisions needed:

1. **Identity format:** `AssetId` wraps a non-empty `Guid`; canonical text `"N"` (32 lowercase hex),
   JSON sidecar records it as `guid`. `AssetId.New()` uses `Guid.NewGuid()` (random on creation, stable
   once persisted).
2. **Persistence model:** per-asset sidecar `.meta` JSON files beside each asset (Unity-style, chosen
   over a central manifest) so moving/renaming an asset together with its `.meta` preserves identity
   and merge conflicts are localized. `version` field enables future format evolution.
3. **Database semantics:** `AssetDatabase` is an in-memory index over a content root; scanning never
   writes; index mutations happen only through `GetOrCreateId`/`EnsureMetaFiles`/`Refresh`;
   duplicate/malformed metadata is an explicit error; orphan metas are ignored; hidden files/dirs
   (`.gitkeep`, `.DS_Store`, `.git`) are ignored.
4. **Runtime cache unchanged:** `AssetManager` stays path-keyed; `AssetDatabase` supplies stable IDs
   for serialization/editor/prefabs and resolves IDs back to `AssetPath` for loading.
5. **Content root:** the composition root uses the `Assets` output directory as the shared content
   root for `AssetManager` and `AssetDatabase`; Sandbox asset paths drop the `Assets/` prefix and
   committed `.meta` files are copied to output.
6. **Future integration:** scene serialization will reference assets by `AssetId` and resolve through
   `AssetDatabase`; this phase only builds and demonstrates the database/ID layer.

## 3. Milestone 8 Waves

| Wave | Work package | Key deliverables | Status |
| --- | --- | --- | --- |
| 1 | Architecture/contracts | Finalize/approve ADR-012; define `AssetId`, `.meta` JSON schema, `AssetDatabaseException`, `AssetDatabase` contracts; update docs | Proposed |
| 2 | ID + meta format | Implement `AssetId` (parse/format/new/validation) and `.meta` sidecar read/write with version/guid diagnostics | Proposed |
| 3 | Database + tests | Implement `AssetDatabase` scanning/index/GetOrCreateId/EnsureMetaFiles/Refresh/rename/duplicate/error handling; add asset tests | Proposed |
| 4 | Sandbox integration | Add committed `.meta` files for the 3 assets; copy to output; shared `Assets` content root; resolve loads via `AssetId`; log asset/ID mapping | Proposed |
| 5 | QA | Build 0 warnings, full test run, dependency audit (no new packages/edges), smoke run (asset DB logs, exit 0), visual no-regression, docs status | Proposed |

## 4. Acceptance Criteria

Automated:

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: existing 187 tests plus new asset tests covering at least:
  - `AssetId`: `New()` non-empty; canonical `ToString()` is 32 lowercase hex; `Parse`/`TryParse` accept
    canonical/standard Guid forms; reject empty/malformed; equality/hash; default invalid handling;
  - `.meta` read/write: version 1 JSON with guid; unknown fields ignored; bad JSON/missing fields/
    unsupported version/invalid guid throw `AssetDatabaseException` with path context;
  - `AssetDatabase` scan: finds nested assets sorted, ignores `.meta`, dotfiles and dot-directories;
    counts assets/identified assets; `TryGetId`/`TryGetPath` round-trip; missing meta yields no ID;
  - `GetOrCreateId`: creates `.meta` beside asset, returns existing ID on second call, persists across
    new `AssetDatabase` instance/reload; missing asset file/write failure throws clear exception;
  - `EnsureMetaFiles`: creates only missing metas (returns created count), preserves existing IDs;
  - rename/move: moving asset + `.meta` (and `Refresh`/new scan) keeps same ID with updated path and
    removes old path;
  - integrity: duplicate GUID across two assets throws; malformed meta next to asset throws; orphan
    meta ignored; `Refresh` failure keeps previous index intact;
  - root validation: null/empty/whitespace root throws; relative root resolves to full path.
- Dependency audit: no new packages or project references/edges; `Engine.Assets` still references only
  `Engine.Graphics`; public APIs contain no backend types.
- Sandbox smoke run exits with code 0 and logs asset database counts/IDs plus ordered teardown; visual
  demo unchanged.

Manual (macOS first, Windows/Linux when available):

- Running Sandbox uses committed `.meta` IDs for sprite/spritesheet/tone (logs show stable IDs across
  runs); existing animation/physics/input/audio demo still works.
- Copying/renaming an asset together with its `.meta` in the output directory preserves the logged ID
  (optional manual check).

## 5. Planned Module Edges and Packages

| Edge / package | Reason | Status |
| --- | --- | --- |
| `Engine.Assets` public API additions only | `AssetId`, `AssetDatabase`, `AssetDatabaseException` in existing project | Proposed (Phase 8) |
| No new project references/packages | Uses BCL `System.Text.Json`/`Guid`; existing edges unchanged | Proposed (Phase 8) |
| Sandbox `.meta` files + content root change | Copy committed metas to output; load assets via ID → path | Proposed (Phase 8) |

`Engine.Assets` still references only `Engine.Graphics`; other engine modules remain unaware of
`AssetDatabase` until serialization/editor integration. Existing `Tests/Engine.Assets.Tests` gains new
tests; no new test project needed.

## 6. Risks and Notes

- **Source-control responsibility:** `.meta` files must be committed with assets; deleting/forgetting
  a `.meta` causes a new random ID on next import (references break). Files renamed without their
  `.meta` appear as delete+add until moved together; no automatic repair tool in Phase 8.
- **Random GUIDs:** `AssetId.New()` is non-deterministic; tests assert persistence/stability and format
  rather than specific values. If deterministic IDs are needed later, an import/ID provider abstraction
  can be added without changing `AssetId`.
- **Merge conflicts/duplicates:** duplicated `.meta` IDs (e.g., bad merge/copy) are detected during
  scan and fail loudly with both paths; no automatic reassignment.
- **Scanning rules:** hidden files/directories are ignored; symlink cycles/very large trees are not
  optimized in Phase 8; scanning is synchronous at startup/Refresh. Content root should contain only
  game assets (Sandbox uses `.../Assets`, not the whole bin directory).
- **Write failures:** `GetOrCreateId`/`EnsureMetaFiles` write to the content root and throw
  `AssetDatabaseException` on IO failures; scans are read-only and leave no partial state.
- **Format evolution:** `.meta` `version` must be `1`; unknown JSON fields are ignored, but future
  schema changes require a version bump/migration strategy.
- **JSON dependency:** `System.Text.Json` is part of the BCL (no new NuGet package); no backend/GL/Silk
  types are involved.

## 7. Change Control

- `Engine.Assets` gains public types (`AssetId`, `AssetDatabase`, `AssetDatabaseException`); no
  existing APIs break and no project edges/packages change. ADR-012 requires owner approval before
  implementation.
- Runtime `AssetManager` cache semantics stay path-keyed; serialization referencing `AssetId` is the
  next phase and must resolve IDs through `AssetDatabase`.
