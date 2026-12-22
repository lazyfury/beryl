# Sandbox Capability Demos

Phase 8+ feature work is paused while the engine's current capabilities are exercised through
self-contained demos in `Sandbox/Sandbox.Game/Demos`.

## Running

```bash
dotnet run --project Sandbox/Sandbox.Game -- --demo=showcase
dotnet run --project Sandbox/Sandbox.Game -- --demo=physics
dotnet run --project Sandbox/Sandbox.Game -- --demo=stress
```

Smoke-test any demo (no window interaction, deterministic exit):

```bash
dotnet run --project Sandbox/Sandbox.Game -- --demo=physics --exit-after-frames=60
```

Demos are selected at startup with `--demo=<name>` (default `showcase`). All demos run on the same
engine runtime/window/input/asset/audio stack and exit with code 0 on smoke runs.

| Demo | Focus | Controls |
| --- | --- | --- |
| `showcase` | Full current feature mix: textures, spritesheet animation, transform hierarchy, static quads, physics floor/crate/ball, audio tone | WASD/arrows pan camera, mouse wheel zoom, Space play tone, Escape quit |
| `physics` | Walled arena: kinematic player box pushes dynamic crate stack + bouncing balls; Space spawns alternating crate/ball (with tone) and despawns old spawns to exercise physics body cleanup | WASD/arrows move kinematic player, Space spawn body + tone, Escape quit |
| `stress` | Rendering/animation throughput: 2500 moving colored quads + 300 spritesheet-animated sprites (2800 entities, two texture batches); logs average frame time every 30 frames | WASD/arrows pan camera, mouse wheel zoom, Escape quit |

## Capability Evaluation Results (macOS, Apple M4, .NET 10)

Automated checks:

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 187 passed, 0 failed (all prior engine tests unchanged).
- Smoke runs (`--exit-after-frames=60`) for `showcase`, `physics`, `stress`: exit code 0, ordered
  teardown, OpenAL device initialized and tone loaded.
- Stress demo logs: 2800 entities rendered at ~7.9–8.3 ms average frame delta (~120–127 FPS logged with
  VSync enabled; client-side delta, not a GPU profiler).
- Visual checks via macOS window screenshots:
  - `physics`: crate stack settled with rotation, balls bounced/rested on floor, walls/floor/player
    visible;
  - `stress`: dense grid of 2500 colored quads plus 300 animated spritesheet sprites rendered without
    corruption; varied animation frames visible.

What works well:

- Scene/entity/component model handles 2800 entities (spawn, transform updates, renderer iteration).
- `Renderer2D` batches 2500 colored quads and 300 spritesheet quads without manual batch management.
- `AssetManager` + `TextureAsset`/`AudioClip` loaders + `TextureRegion`/`SpriteAnimationSystem` work
  together across demos.
- `PhysicsSystem` wrapping Aether handles stacking, restitution/friction, multiple colliders, rotation
  sync, kinematic bodies (demo setup), and runtime entity creation/removal paths.
- Input/camera and optional audio device wiring share one composition-root path across demos.

Gaps / friction found while building demos:

1. **No on-screen text/HUD**: instructions, entity counts and stress FPS can only be logged to console;
   no font/text rendering pipeline yet.
2. **No screen-to-world mouse helper**: `IInputState.MousePosition` is logical pixels while rendering
   uses camera/framebuffer space; click-picking/spawning at cursor would need an engine helper (demos
   spawn via keyboard instead).
3. **No collision/trigger events**: sounds/score/despawn reactions cannot be triggered by physics
   contacts yet (Space-triggered tone is input-driven).
4. **No scene serialization/reset/prefabs**: each demo is hardcoded C#; no save/load or runtime scene
   switching beyond `--demo=`.
5. **No render stats/diagnostics API**: stress logging measures frame delta only; engine does not expose
   draw-call/quad/batch counters.
6. **Audio is minimal**: single source per clip, no buffer sharing/pooling, no music streaming or
   mixer; audible retrigger is limited to one voice.
7. **Input/platform polish**: no mouse capture/cursor modes, no gamepad, no UI to pick demos without
   restarting.
8. **Cross-platform runtime still unverified**: only macOS runtime was exercised; OpenAL Soft
   bundling for Windows/Linux remains a packaging task.

Manual interactive checks still pending (macOS automation permission prevents synthetic input):

- Physics demo: WASD/arrows move the kinematic player and push crates/balls; Space spawns bodies + tone.
- Stress demo: camera pan/zoom while 2800 entities animate.
- Audio: audible tone on Space in `showcase`/`physics`.

Next steps will be chosen after reviewing these results (candidate directions: 3D rendering foundation,
scene serialization/editor prerequisites, text/UI rendering + render diagnostics, or audio/physics
extensions).
