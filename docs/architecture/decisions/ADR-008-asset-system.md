# ADR-008: Asset Paths, Reference-Counted Cache, and Texture Assets

- **Status:** Accepted (implemented in Phase 4)
- **Date:** 2026-12-23
- **Owner approval:** Approved

## Context

Phase 2B added a minimal synchronous `ImageLoader` (`Engine.Assets`, StbImageSharp) that decodes image
files into `ImageData`; the Sandbox creates and owns its single GPU texture manually. As the engine
grows, multiple systems will request the same texture, and GPU resources must have deterministic
ownership and disposal while the graphics context is current (ADR-003). `Engine.Assets` is planned to
own asset loading, handles, caching and lifetime, and the dependency plan already anticipates an
`Engine.Assets → Engine.Graphics` edge for texture contracts.

## Problem

How should assets be identified, loaded once, shared, and released deterministically without leaking
GPU resources, introducing Silk/OpenGL types into asset APIs, or blocking future asset kinds?

## Considered alternatives

**A. Global cache owning assets until shutdown (no handles).** Simple, but assets (including GPU
textures) live for the whole process, cannot be released when a scene/level unloads, and ownership is
implicit. Rejected.

**B. Reference-counted cache with disposable handles (chosen).** Repeated loads share one instance;
each `AssetHandle<T>` owns one reference; releasing the last handle disposes and evicts the asset.
Deterministic lifetime, unit-testable with fakes, no global static state (manager is composition-root
owned).

**C. Unique instance per load with manual disposal.** No sharing or deduplication: duplicate decodes and
GPU uploads, and callers must coordinate lifetime themselves. Rejected.

**D. Weak-reference cache relying on GC/finalizers.** Non-deterministic GPU disposal and finalizer use
conflict with the engine's explicit ownership rules (ADR-003). Rejected.

## Decision

1. **Asset identity.** `AssetPath` is a validated content-relative path value type: separators are
   normalized to `/`, and empty paths, rooted/absolute paths, `.`/`..` segments and traversal are
   rejected. `AssetManager` is constructed with a content root directory and resolves paths under it.
2. **Typed loaders.** `IAssetLoader<T>` (`T : class`) exposes `T Load(string fullPath)`. Loaders are
   registered per asset type with `AssetManager.RegisterLoader<T>(loader)`; duplicate registrations
   throw `InvalidOperationException`, and loading a type without a loader throws before touching disk.
   Loaders are synchronous and single-threaded.
3. **Cache and handles.**
   - `AssetManager` caches assets by `(Type, AssetPath)`.
   - `AssetManager.Load<T>(string relativePath)` returns `AssetHandle<T>`; if the entry is cached, the
     reference count is incremented and the same instance is returned; otherwise the loader is invoked
     and the asset is cached with reference count 1.
   - Failed loads are never cached and leave no partial state.
   - `AssetHandle<T>` is a non-copyable `IDisposable` class holding one reference. `Dispose()` is
     idempotent; at reference count zero the entry is evicted and the asset is disposed if it
     implements `IDisposable`. Accessing `Asset` after disposal throws `ObjectDisposedException`.
4. **Manager lifetime.** `AssetManager : IDisposable` owns the cache. Disposing it disposes all remaining
   cached assets, clears the cache, and invalidates outstanding handles. Handles must not outlive the
   manager. All GPU-affecting work runs on the context-owning thread; the manager is disposed before
   `IGraphicsDevice.Dispose()`/window disposal.
5. **Texture assets.** `TextureAsset` wraps an `ITexture` with width/height and disposes it
   deterministically (idempotent). `TextureLoader : IAssetLoader<TextureAsset>` takes an
   `IGraphicsDevice`, decodes via `ImageLoader.Load(fullPath)` and creates the texture through
   `IGraphicsDevice.CreateTexture` (RGBA8, default `TextureFilter.Linear`, optionally configured).
   `Engine.Assets` gains a project reference to `Engine.Graphics`; no new packages are added and no
   OpenGL/Silk/Platform types appear in public contracts.
6. **Ownership in the composition root.** `Sandbox.Game` creates the `AssetManager` after the graphics
   device is initialized, registers `TextureLoader(device)`, and passes the manager to
   `SandboxApplication`. The application owns its `AssetHandle<TextureAsset>` and disposes it before
   `AssetManager.Dispose()`. Teardown order:
   `runtime` → application (handles) → `assetManager` → `inputSource` → `device` → `window`.
7. **Identity scope (no global UUIDs in Phase 4).** Asset identity is the content-relative
   `AssetPath` (plus asset type). Unity-style editor GUIDs are deliberately not introduced yet: there is
   no editor, scene serialization, or import pipeline consuming them. The identity stays encapsulated
   behind `AssetPath`/`AssetManager` so an editor/serialization phase can add an asset database
   (`AssetId`/GUID manifest mapping to paths) without changing loaders or runtime call sites.

## Consequences

- Duplicate loads of the same asset type/path share one decode/GPU upload; last-handle disposal gives
  deterministic eviction and GPU cleanup.
- `Engine.Assets` now depends on `Engine.Graphics` contracts only; the cache and handle logic is
  testable with fake loaders/assets and requires no window or GL context.
- Reference-counting obligations: a leaked handle delays disposal until manager disposal; callers must
  not use handles after disposal. These rules are documented and tested.
- `TextureLoader` is synchronous and requires a current graphics context on the calling thread; async
  loading, hot reload and asset packs remain future work.
- Existing `ImageLoader`/`ImageData`/`AssetLoadException` contracts stay valid and unchanged.
- Path-based identity is sufficient for runtime caching; editor-style GUIDs/UUIDs are deferred to a
  future serialization/editor ADR, which will define import/rename handling and stable IDs.
