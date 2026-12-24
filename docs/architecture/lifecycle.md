# Lifecycle, Ownership and Game Loop

This document defines the required startup/shutdown order, resource ownership rules, and frame phases. Code must make these relationships explicit — no hidden ordering assumptions.

## 1. Startup Order

1. **Create application** — the game/sandbox constructs its application object (which is also the composition root).
2. **Initialize platform/window** — `Engine.Platform` creates the desktop window and registers event handlers.
3. **Create graphics context** — the window integration creates and owns the OpenGL 3.3 Core Profile context. The context must be current on the thread that will use it.
4. **Initialize graphics backend** — `Engine.Graphics.OpenGL` binds to the active context (resolves GL entry points / validates version) and exposes a graphics device implementing `Engine.Graphics` contracts.
5. **Initialize engine systems** — the composition root constructs `EngineRuntime` with the
   initialized window, graphics device, application, `RuntimeOptions`, logger and optional
   `IInputSystem` (owned by the composition root). `Run()` creates the game loop and the
   application's `OnStart` initializes its resources (renderers, UI, assets, audio sources, demo
   scene) while the context is current.
6. **Start application** — transition to running state; `IApplication.OnStart` runs. Demos create
   their renderer/text/UI/lighting GPU resources here.
7. **Run game loop** — process events and frames until a quit request (window close or explicit exit).
8. **Stop game systems** — `IApplication.OnStop` runs if `OnStart` succeeded (even when a later loop
   phase throws); runtime releases loop state. Application/demo `Dispose` (renderers, UI/text, asset
   handles, audio sources, physics worlds) runs next while the context is still current.
9. **Dispose GPU resources** — all graphics resources owned by rendering/scene/backend are disposed while the context is current.
10. **Dispose graphics backend** — backend releases its own state.
11. **Destroy window/context** — platform destroys the context (if it owns it) and the window.
12. **Exit application** — final cleanup; unmanaged resources released.

Concrete construction order in `Sandbox/Sandbox.Game/Program.cs`: window → input source/input system
→ graphics device → asset manager/loaders → optional audio device → demo → `SandboxApplication`
(creates `Renderer2D`) → `EngineRuntime`, then `runtime.Run()` drives `OnStart` → game loop → `OnStop`;
disposal is listed in §1.1.

**Invariant:** no GPU resource is disposed or created after step 11 begins.

Shutdown must be idempotent-safe: a normal close, an exception in the loop, and an explicit exit request all go through the same orderly teardown path (steps 8–12).

### 1.1 Ownership split (Phase 1, ADR-004)

- The concrete Sandbox teardown order in `Sandbox/Sandbox.Game/Program.cs` is:
  `runtime.Dispose()` → `application.Dispose()` (demo resources + `Renderer2D`) → `audioDevice.Dispose()`
  → `assetManager.Dispose()` → `inputSource.Dispose()` → `device.Dispose()` → `window.Dispose()`, with
  each step in its own try/catch so all resources are attempted and failures aggregate into a non-zero
  exit code.
- **Composition root (`Sandbox.Game`)** performs steps 1–4 and 9–12 of the object lifecycle: it
  constructs and initializes the concrete window (`IPlatformWindow`) and graphics device
  (`IGraphicsDevice`), and disposes them in strict reverse order after the runtime finishes:
  `runtime.Dispose()` → `device.Dispose()` → `window.Dispose()`.
- **`Engine.Runtime`** performs steps 5–8: constructs/starts the game loop, invokes
  `IApplication.OnStart`/`OnStop` (`OnStop` runs when `OnStart` completed, including on later loop
  failure paths), and releases loop state. It never disposes the window, graphics device or application.
- **Composition root** also owns the input source (Phase 3), the `AssetManager` (Phase 4) and the audio
  device (Phase 7). Asset handles are released by their owning application objects before
  `AssetManager.Dispose()`; the manager releases any remaining cached assets (including GPU textures)
  before the device and window are disposed. Audio sources are disposed before the audio device.
- The runtime is explicitly driven: each frame it calls `IPlatformWindow.DoEvents()` for event
  processing, then the render/present phases call `IGraphicsDevice.Clear(...)` and
  `IGraphicsDevice.Present()`. Silk.NET's `Run` callback loop and automatic swapping are not used
  (`ShouldSwapAutomatically = false`, `VSync` still configurable).

## 2. Ownership Model

| Resource | Owner | Lifetime / Rules |
| --- | --- | --- |
| Window | `Engine.Platform` (platform window implementation) | Created in step 2, destroyed in step 11. |
| OpenGL context | Platform/window integration | Created in step 3, current for steps 4–10, destroyed in step 11. |
| Graphics device / backend state | `Engine.Graphics.OpenGL` | Created in step 4, disposed in step 10. |
| GPU resources (buffers, shaders, textures, VAOs, framebuffers) | Created and disposed by their owning graphics objects; CPU-side descriptions belong to the caller | Created/disposed between steps 4 and 9 while context is current. |
| Runtime services / game loop | `Engine.Runtime` (`EngineRuntime`) | Created in step 5, stopped in step 8; coordinates lifecycle only, does not own renderers. |
| Renderers (`Renderer2D`, `Renderer3D`, `Lighting2DRenderer`), `TextRenderer`, `UISystem` | Application/demo (composition-root side) | Created during `OnStart` while context is current; disposed in application `Dispose` before device/context teardown. |
| Scene entities and components | `Engine.Scene` via composition root/application | Updated in loop; `Scene` has no `IDisposable`; component-owned GPU resources (textures/meshes) are released by their owners before device disposal. |
| Input source (`IInputSource`, wraps the Silk input context) | Composition root | Created after window init, advanced by the runtime through `IInputSystem.Update()`; disposed before the window/context is destroyed. |
| Asset cache, handles and texture assets (`AssetManager`, `AssetHandle<T>`, `TextureAsset`) | Composition root creates `AssetManager`; handle owners release handles; manager owns cached assets | Created after device init; handles disposed before manager, manager disposed before input source/device/window while the context is current. |
| Physics system/worlds (`PhysicsSystem`) | Application (or composition root) | CPU-only; stepped in `OnFixedUpdate`; `Dispose` clears tracked worlds before the application exits. |
| Audio device and sources (`IAudioDevice`, `IAudioSource`) | Composition root owns the device; application owns its sources/asset handles | Device initialized after loaders are registered (optional; silent fallback if unavailable); sources disposed before device; device disposed after application before asset/window teardown. |
| Text/UI resources (`TextRenderer` atlas textures, `UISystem`, `FontFace` assets) | Application owns `TextRenderer`/`UISystem`; `AssetManager` owns `FontFace` via handles | `TextRenderer` atlas textures disposed while context current, before device/context; UI elements reference fonts/textures kept alive by their owners; font asset released through its handle. |
| Application/game state | Sandbox or game application | Orchestrates the lifecycle; owns the composition root. |

Rules:

- The table lists the type-level owners; in Phase 1 the sandbox composition root is the party that
  constructs, initializes, and disposes the window and graphics device in the order above.
- Exactly one owner per resource; no shared disposal.
- Modules receive dependencies through constructors (explicit ownership/injection), not global statics.
- `IDisposable` is used for deterministic cleanup; finalizers are not a substitute.
- Order of disposal is reverse of creation where dependencies exist.

## 3. Shutdown Order and Error Paths

- Reverse of startup for steps 8–12.
- If initialization fails partway (e.g., no OpenGL 3.3 support), teardown still runs for the resources already created, in reverse order.
- The loop catches or reports fatal errors, requests stop, and still executes teardown before rethrowing/exiting with a non-zero code.
- Disposal must tolerate partially initialized state (a null/uninitialized resource is a no-op).

## 4. Frame Phases

`Engine.Core.GameLoop` drives the phases through the `IGameLoopHost` contract implemented by
`Engine.Runtime`. Each iteration of the game loop runs in this order:

1. **Event processing** — `IPlatformWindow.DoEvents()` polls/dispatches window and input events (resize, close, keyboard/mouse), then the runtime advances the injected input system exactly once (`IInputSystem.Update()`, Phase 3 / ADR-007) so the frame's fixed and variable updates observe one consistent input snapshot. A close/stop request observed here stops the loop before fixed update/render for that frame. (A stop requested during `OnUpdate`, e.g. Escape or the smoke-test frame limit, still lets the current frame render/present and then stops.)
2. **Fixed update** — advance simulation in fixed increments (`fixedDeltaTime`, e.g. 1/60 s) using an accumulator after clamping frame elapsed time to `MaxFrameDelta`. Applications invoke fixed-step systems here, for example `PhysicsSystem.Step(scene, dt)` (Phase 6):
   - `accumulator += elapsedTime`
   - while `accumulator >= fixedDeltaTime` and `steps < maxCatchUpSteps`: run fixed update, `accumulator -= fixedDeltaTime`
   - If the catch-up cap is reached with backlog remaining (`accumulator >= fixedDeltaTime`), `GameLoop` discards the remaining accumulator to avoid a runaway spiral.
3. **Variable update** — run `IApplication.OnUpdate(GameTime)` with elapsed frame time, total time, fixed-step count and interpolation alpha (for non-simulation logic). The application may advance eager systems here, for example `SpriteAnimationSystem.Update(scene, dt)` (Phase 5); animators remain passive data/components.
4. **Render** — clear the framebuffer (`RuntimeOptions.ClearColor`), then invoke `IApplication.OnRender(GameTime)`. The Sandbox world pass uses `Renderer2D` (`Begin(camera)` with culling, `DrawSprites(scene)`, demo world hook such as (`TextRenderer.DrawWorldLabels`, 2D lighting composite), `End`); the screen pass uses `Renderer2D.BeginScreen` for UI viewports via `UISystem.Draw` (each viewport clips with scissor). 3D demos draw meshes with `Renderer3D` in `OnRender3D`. Rendering may interpolate between previous/current fixed states using the accumulator remainder.
5. **Present** — swap buffers on the window/context (`IGraphicsDevice.Present`).

Simulation correctness must not depend on rendering frame rate.

## 5. Time

- `Engine.Core` owns time measurement and exposes elapsed frame time, fixed delta, and frame/interpolation data to systems.
- Time calculations must be unit-testable without a real window or clock (inject or abstract the time source).
- `GameLoop` accepts the time source and timing configuration so fixed-step behavior can be tested deterministically.

## 6. Milestone 1 Lifecycle Scope

Milestone 1 must demonstrate steps 1–12 with:

- a desktop window,
- an explicitly requested OpenGL 3.3 Core context,
- a working game loop with event processing,
- a configurable clear color rendered and presented each frame,
- clean exit on window close,
- GPU/backend resources released before the context is destroyed.

The runtime-driven explicit loop and the composition-root ownership split are recorded in
[ADR-004](decisions/ADR-004-runtime-composition-and-loop.md).
