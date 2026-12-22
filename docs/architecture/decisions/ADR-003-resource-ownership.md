# ADR-003: Resource Ownership and Deterministic GPU Disposal

- **Status:** Accepted
- **Date:** 2026-12-23
- **Owner approval:** Approved (project bootstrap decisions)

## Context

GPU resources (buffers, shaders, textures, VAOs, framebuffers) are valid only while their OpenGL context exists and is current on the calling thread. Incorrect ordering or cross-thread use causes leaks, crashes or undefined behavior that is hard to debug. The engine is also single-threaded initially and must stay learnable and deterministic.

## Problem

Who owns the OpenGL context, on which thread may GPU operations run, and how are GPU resources deterministically released before context destruction?

## Considered alternatives

1. **Implicit / GC-driven cleanup (finalizers or collectors)** — non-deterministic; a finalizer may run after the context is gone or on the wrong thread. Unacceptable for GPU resources.
2. **Multiple contexts / asynchronous resource creation across threads** — enables parallelism but adds synchronization, context sharing and upload queues that are far beyond Milestone 1 needs and easy to get wrong.
3. **Single owning thread and context with explicit `IDisposable` ownership and ordered teardown** — simple, predictable, teaches correct resource lifetime, and preserves a clean future path for more advanced schemes via ADRs.

## Decision

1. **Context ownership:** the OpenGL context is created and owned by the platform/window integration (`Engine.Platform` + Silk.NET windowing). It is made current on the main/rendering thread for the lifetime of the graphics backend.
2. **Threading:** all OpenGL calls and all GPU resource creation/destruction happen on the thread that owns the current context. No OpenGL call is assumed thread-safe. Single rendering thread for Milestone 1; asynchronous GPU uploads and multiple contexts are out of scope and require a future ADR.
3. **Resource ownership:** every GPU resource has exactly one owner; creation and disposal happen through `Engine.Graphics` contracts implemented in `Engine.Graphics.OpenGL`. Raw GL handles never appear in public engine APIs.
4. **Deterministic disposal:** resources implement `IDisposable`. Disposal order is: stop systems → dispose GPU resources while context is still current → dispose graphics backend → destroy window/context. Shutdown is idempotent-safe and runs on both normal exit and error paths.
5. **CPU vs GPU separation:** CPU-side descriptions/data are owned separately from GPU-side handles; the backend controls GPU lifetime.
6. **Failure handling:** shader compile/link errors and framebuffer incompleteness are reported with diagnostics rather than silently ignored.

## Consequences

- Resource lifetime is predictable and testable; leaks and post-context disposals are avoided by construction.
- The lifecycle order in `docs/architecture/lifecycle.md` is mandatory and must be visible in code.
- Parallel GPU work is explicitly deferred; any attempt to introduce it requires a new ADR and owner approval.
- Modules must receive dependencies via explicit injection rather than global state, so ownership remains traceable.
- Graphics integration tests need a real desktop environment and valid OpenGL context; unit tests focus on deterministic logic (state tracking, resource bookkeeping, time, math).
