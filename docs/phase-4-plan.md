# Phase 4 Plan — Asset System: Paths, Cache, Handles, Texture Assets

Phase 4 follows Phase 3 (input system + interactive camera, accepted). Phase 2B introduced only a
minimal `ImageLoader` in `Engine.Assets`; the Sandbox still creates and owns its GPU texture manually.
Phase 4 adds deterministic asset identity, shared loading, reference-counted lifetime, and texture
assets built on the existing `Engine.Graphics` contracts.

Rules from [`AGENTS.md`](../AGENTS.md) and ADRs 001–007 apply unchanged. The asset decisions are
recorded in [ADR-008](architecture/decisions/ADR-008-asset-system.md) (Proposed — owner approval
required before implementation).

## 1. Scope

In scope:

- `AssetPath` value type: normalized content-relative paths (reject absolute paths, `..` traversal, and
  empty segments; normalize `\` to `/`).
- Generic asset cache (`AssetManager`) with one loader per asset type, keyed by `(type, path)`.
- Reference-counted `AssetHandle<T>` (`IDisposable`) returned by `AssetManager.Load<T>()`; duplicate
  loads of the same type/path share one instance; the asset is disposed and evicted when the last
  handle is released.
- `TextureAsset` + `TextureLoader` in `Engine.Assets` using `ImageLoader` and `IGraphicsDevice`
  (`CreateTexture`), with deterministic `ITexture` disposal while the context is current.
- Sandbox integration: composition root creates `AssetManager`, registers the texture loader, and
  shares the manager with the application; the application loads the sprite texture through a handle
  and disposes it before the device.
- Unit tests for path validation, cache sharing, reference-counted disposal/reload, failure handling,
  manager disposal, and texture loader/asset behavior using fakes.
- Documentation: ADR-008, module dependencies, lifecycle teardown order, README/roadmap status.

Out of scope (unchanged from roadmap):

- Audio/font/shader assets, asset packs/archives, async/background loading or streaming, hot reload,
  handle generations/weak references, automatic eviction policies, multi-threaded caches.
- Scene/runtime-owned asset systems: assets remain composition-root/application scoped.
- Render targets, animation, physics, editor, 3D renderer, Vulkan.

## 2. Proposed Architecture (owner approval)

See [ADR-008](architecture/decisions/ADR-008-asset-system.md). Summary of owner decisions needed:

1. **Asset identity and paths.** `AssetPath` is a validated, normalized content-relative path.
   `AssetManager` is constructed with a content root directory and resolves relative paths under it;
   rooted paths and `..` segments are rejected before touching the filesystem.
2. **Typed loaders.** `IAssetLoader<T>` (`T : class`) exposes `T Load(string fullPath)` and is
   registered per asset type via `RegisterLoader<T>(IAssetLoader<T>)`. Loaders are sync and
   single-threaded; missing/duplicate loaders throw clear exceptions.
3. **Cache and handles.** `AssetManager` caches by `(typeof(T), AssetPath)`. `Load<T>(relativePath)`
   returns `AssetHandle<T>`; repeated loads while cached return additional handles to the same
   instance without reloading. `AssetHandle<T>.Dispose()` is idempotent and releases one reference;
   when the reference count reaches zero the entry is removed and the asset is disposed if it
   implements `IDisposable`. Failed loads are never cached.
4. **Manager lifetime.** `AssetManager : IDisposable`; disposing it disposes all remaining cached
   assets, clears the cache, and invalidates outstanding handles (`Asset` access throws
   `ObjectDisposedException`). Handles must not outlive the manager. All GPU-affecting work stays on
   the context-owning thread, and the manager is disposed before the graphics device/window.
5. **Texture assets.** `TextureAsset` owns an `ITexture` plus width/height and disposes it
   deterministically. `TextureLoader` (in `Engine.Assets`) takes an `IGraphicsDevice`, decodes via
   `ImageLoader`, and creates the texture with `TextureDescription` (RGBA8, default `Linear` filter,
   optional filter configuration). `Engine.Assets → Engine.Graphics` is added (planned edge); no new
   packages.
6. **Sandbox ownership.** Composition root creates `AssetManager(AppContext.BaseDirectory)`, registers
   `TextureLoader(device)` after `device.Initialize()`, passes the manager to `SandboxApplication`,
   and disposes the manager after the application and before the input source/device/window. The
   application holds the `AssetHandle<TextureAsset>` for the sprite and disposes it in its `Dispose`.
7. **Teardown order:** `runtime` → application (releases handle; texture disposed if last reference) →
   `assetManager` (remaining cached assets) → `inputSource` → `device` → `window`.

## 3. Milestone 4 Waves

| Wave | Work package | Key deliverables | Status |
| --- | --- | --- | --- |
| 1 | Architecture contracts | Finalize/approve ADR-008; define `AssetPath`, `IAssetLoader<T>`, `AssetHandle<T>`, `AssetManager`, `TextureAsset`, `TextureLoader` contracts; update `module-dependencies.md`, `lifecycle.md`, `overview.md`, `README.md` | Proposed |
| 2 | Cache + handles | Implement path validation/normalization, typed loader registry, cache, reference-counted handles, deterministic disposal and error handling | Proposed |
| 3 | Texture assets | Implement `TextureAsset` + `TextureLoader` using `ImageLoader`/`IGraphicsDevice`; add `Engine.Assets → Engine.Graphics` | Proposed |
| 4 | Tests | Extend `Tests/Engine.Assets.Tests`: paths, cache sharing, refcount unload/reload, handle/manager disposal, failure rollback, loader registry errors, texture loader/asset fakes | Proposed |
| 5 | Sandbox + QA | Wire asset manager/texture handle in `Sandbox.Game` (with teardown order), no visual regression; build 0 warnings, full test run, dependency audit, smoke run, docs status | Proposed |

## 4. Acceptance Criteria

Automated:

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: existing 71 tests plus new asset tests covering:
  - `AssetPath` normalization and rejection of empty, rooted, `.`/`..` and invalid paths;
  - same type + same path returns the same asset instance with incremented reference count;
  - different type or path loads separately;
  - disposal order: asset disposed only when the last handle is disposed; subsequent load reloads a
    fresh instance;
  - handle `Dispose` idempotency and `Asset` access after disposal throws;
  - failed loader does not cache an entry and later loads retry;
  - duplicate/missing loaders throw clear exceptions; loads on a disposed manager throw;
  - manager disposal disposes remaining assets and invalidates outstanding handles;
  - `TextureLoader` creates a texture from decoded bytes via a fake `IGraphicsDevice`; `TextureAsset`
    disposes the underlying texture once.
- Dependency audit: `Engine.Assets → Engine.Graphics` only (no OpenGL/Silk/Platform edge); no backend
  types in public contracts; graph remains acyclic; no new packages.
- Sandbox smoke run exits with code 0 and ordered teardown logs (including asset release before device
  disposal).

Manual (macOS first, Windows/Linux when available):

- Sandbox still renders the rotating textured sprite and all colored quads exactly as in Phase 3.
- Input controls (pan/zoom/Escape) still work; no texture leaks or disposal warnings in logs.

## 5. Planned Module Edges

| Edge | Reason | Status |
| --- | --- | --- |
| `Engine.Assets → Engine.Graphics` | `TextureAsset`/`TextureLoader` use `ITexture` and `IGraphicsDevice` | Proposed (Phase 4) |
| `Sandbox.Game` passes `AssetManager` to `SandboxApplication` | Composition root owns the cache/loader lifetime | Proposed (Phase 4, no new edge) |

`Engine.Assets` keeps its existing `StbImageSharp` package; `Engine.Assets` does not reference
`Engine.Core`, `Engine.Platform`, `Engine.Rendering` or `Engine.Scene`. Any new edge is recorded in
`docs/architecture/module-dependencies.md` before implementation.

## 6. Risks and Notes

- **Reference counting:** a leaked handle keeps a texture (and its GPU memory) alive until manager
  disposal; a handle accessed after its own or the manager's disposal throws. Document and test both.
- **GPU thread affinity:** `TextureLoader.Load` calls `IGraphicsDevice.CreateTexture` and therefore must
  run while the graphics context is current on the owning thread; `AssetManager.Dispose` likewise runs
  before `device.Dispose()`/`window.Dispose()`.
- **Path handling:** `AssetPath` normalizes separators and rejects traversal; case sensitivity follows
  the underlying filesystem (Windows/macOS may be case-insensitive). Content root is resolved once at
  manager construction.
- **Synchronous loading:** image decode + GPU upload block the calling frame; asynchronous loading and
  hot reload are intentionally out of scope.
- **Loader errors:** missing files, decode failures and graphics creation failures propagate as
  `AssetLoadException`/`GraphicsException` with the resolved path in diagnostics; failed loads leave no
  cache entry.
- **Single-threaded:** `AssetManager` is not thread-safe; all calls happen on the main/rendering thread
  in Phase 4.

## 7. Change Control

- `Engine.Graphics`, `Engine.Rendering`, `Engine.Scene`, `Engine.Input`, `Engine.Core` and
  `Engine.Runtime` public APIs remain unchanged in Phase 4.
- `Engine.Assets` gains public API and a new project reference (`Engine.Graphics`); the new ADR-008
  requires owner approval before implementation.
- Existing `ImageLoader`/`ImageData`/`AssetLoadException` APIs stay backward compatible.
