# Phase 4 Plan — Asset System: Paths, Cache, Handles, Texture Assets

**Status: Implemented** — automated checks, smoke run and visual rendering verified; owner acceptance
pending.

Phase 4 follows Phase 3 (input system + interactive camera, accepted). Phase 2B introduced only a
minimal `ImageLoader` in `Engine.Assets`; the Sandbox still creates and owns its GPU texture manually.
Phase 4 adds deterministic asset identity, shared loading, reference-counted lifetime, and texture
assets built on the existing `Engine.Graphics` contracts.

Rules from [`AGENTS.md`](../AGENTS.md) and ADRs 001–007 apply unchanged. The asset decisions are
recorded in [ADR-008](architecture/decisions/ADR-008-asset-system.md) (Accepted — owner approved,
implemented).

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

## 2. Architecture (owner approved)

See [ADR-008](architecture/decisions/ADR-008-asset-system.md). Summary of the decisions:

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
8. **Identity scope (no global UUIDs in Phase 4).** Assets are identified by `(type, AssetPath)`.
   Unity-style editor GUIDs are deliberately deferred to a future editor/serialization ADR; the
   identity stays behind `AssetPath`/`AssetManager` so a manifest/GUID database can be added later
   without breaking runtime loaders or call sites.

## 3. Milestone 4 Waves

| Wave | Work package | Key deliverables | Status |
| --- | --- | --- | --- |
| 1 | Architecture contracts | Finalize/approve ADR-008; define `AssetPath`, `IAssetLoader<T>`, `AssetHandle<T>`, `AssetManager`, `TextureAsset`, `TextureLoader` contracts; update `module-dependencies.md`, `lifecycle.md`, `overview.md`, `README.md` | Done |
| 2 | Cache + handles | Implement path validation/normalization, typed loader registry, cache, reference-counted handles, deterministic disposal and error handling | Done |
| 3 | Texture assets | Implement `TextureAsset` + `TextureLoader` using `ImageLoader`/`IGraphicsDevice`; add `Engine.Assets → Engine.Graphics` | Done |
| 4 | Tests | Extend `Tests/Engine.Assets.Tests`: paths, cache sharing, refcount unload/reload, handle/manager disposal, failure rollback, loader registry errors, texture loader/asset fakes | Done |
| 5 | Sandbox + QA | Wire asset manager/texture handle in `Sandbox.Game` (with teardown order), no visual regression; build 0 warnings, full test run, dependency audit, smoke run, docs status | Done |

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

## 6. Delivered (Phase 4)

- `Engine.Assets`: `AssetPath` (validated/normalized relative paths), `IAssetLoader<T>`,
  `AssetHandle<T>` (reference-counted lease, idempotent disposal), `AssetManager` (typed loader registry,
  cache keyed by `(Type, AssetPath)`, failure rollback, deterministic disposal), `TextureAsset`,
  `TextureLoader` (StbImageSharp decode + `IGraphicsDevice.CreateTexture`, filter option).
- `Engine.Assets → Engine.Graphics` project reference added; no new packages; no UUID/global IDs
  introduced (path identity; editor GUIDs deferred to serialization/editor phase).
- `Sandbox.Game`: composition root creates `AssetManager(AppContext.BaseDirectory)`, registers
  `TextureLoader(device)` after `device.Initialize()`, passes the manager to `SandboxApplication`;
  the app loads `Assets/sandbox-sprite.png` through a handle and releases it in `Dispose`; teardown
  order: `runtime → application → assetManager → inputSource → device → window`.
- `Tests/Engine.Assets.Tests`: 34 new tests (39 total in the project) covering path validation and
  normalization, cache sharing, independent types/paths, reference-counted eviction/reload, handle and
  manager disposal semantics, failure rollback, loader registry errors, texture loader filtering and
  disposal, and asset-manager + texture-loader integration.

## 7. Verification

Automated (macOS, .NET SDK 10.0.405):

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 105 passed, 0 failed (Core 11, Mathematics 4, Scene 24, Rendering 15, Assets 39,
  Input 12).
- Sandbox smoke run `--exit-after-frames=30`: exit code 0; texture loaded via `AssetManager`
  (`Assets/sandbox-sprite.png`, 64×64), ordered teardown logs, no errors.
- Visual check (macOS screenshot of the running window): title
  `MyGameEngine Sandbox — 2D Renderer + Input + Assets`; rotating textured sprite, orbiting child quad
  and four colored quads render unchanged from Phase 3.
- Dependency audit: `Engine.Assets → Engine.Graphics` only; no OpenGL/Silk/Platform/Core/Rendering/
  Scene references; `Engine.Input` and `Engine.Scene` remain dependency-free; graph acyclic; no new
  packages.

Manual / platform checks:

- Input controls remain accepted from Phase 3; re-run the Sandbox window for manual pan/zoom/Escape if
  desired. Windows/Linux runtime execution remains unverified.
- Owner acceptance of Phase 4 is pending.

## 8. Risks and Notes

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

## 9. Change Control

- `Engine.Graphics`, `Engine.Rendering`, `Engine.Scene`, `Engine.Input`, `Engine.Core` and
  `Engine.Runtime` public APIs remain unchanged in Phase 4.
- `Engine.Assets` gains public API and a new project reference (`Engine.Graphics`); the new ADR-008
  requires owner approval before implementation.
- Existing `ImageLoader`/`ImageData`/`AssetLoadException` APIs stay backward compatible.
