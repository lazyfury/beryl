# ADR-011: Audio Foundation via Wrapped Silk.NET.OpenAL Backend

- **Status:** Accepted (implemented in Phase 7)
- **Date:** 2026-12-23
- **Owner approval:** Approved

## Context

Phases 1–6 delivered core/runtime, window/OpenGL, scene, 2D rendering, input, assets, sprite animation
and 2D physics. Audio is the next planned domain system. AGENTS.md requires backend isolation (no
third-party/Silk types in public engine APIs; backends behind engine contracts), explicit module
boundaries and acyclic references, deterministic resource ownership, cross-platform desktop support,
and avoiding unnecessary third-party packages. The project already uses Silk.NET 2.23.0 for windowing,
input and OpenGL; `Silk.NET.OpenAL 2.23.0` (MIT, same version family) is available and was verified to
open the system OpenAL device on macOS (OpenAL 1.1, Apple Computer Inc. / Software).

`Silk.NET.OpenAL` is a managed binding over the platform's native OpenAL runtime: macOS ships the
OpenAL framework, while Windows/Linux require an OpenAL runtime (e.g., OpenAL Soft). Steam does not
install OpenAL automatically; shipping games bundle OpenAL Soft with the game (Windows `OpenAL32.dll`
next to the executable, Linux `libopenal.so.1` with a configured library search path, macOS framework
or bundled dylib) or use an install script. OpenAL Soft is LGPL (v2 family; dynamic linking plus
license/source notice). This distribution step is deferred to a future packaging/release phase; Phase 7
uses the system OpenAL runtime with graceful silent fallback when unavailable. Writing custom
P/Invoke bindings would add maintenance without benefit; higher-level libraries such as NAudio are
not cross-platform-friendly, ManagedBass brings native licensing/deployment concerns, and OpenTK audio
would add another large dependency family.

## Problem

How should audio playback be exposed to game code without leaking OpenAL/Silk types, where should the
backend live relative to `Engine.Audio`, how should audio clip data be loaded and owned, and what
subset of audio functionality belongs in the first audio phase?

## Considered alternatives

**A. Hand-written OpenAL P/Invoke in `Engine.Audio`.** No package, but re-invents bindings, hurts
portability and violates the preference to wrap mature libraries. Rejected.

**B. Expose `Silk.NET.OpenAL` types directly to game code.** Least code, but leaks backend types into
engine/game API and prevents future backend replacement or fake testing. Rejected.

**C. `Engine.Audio` contracts + `Engine.Audio.OpenAL` backend wrapping `Silk.NET.OpenAL 2.23.0`
(chosen).** Mirrors `Engine.Graphics` / `Engine.Graphics.OpenGL`. Engine-facing contracts expose only
engine types; OpenAL implementation is isolated in a backend project; WAV loader plugs into the
existing `AssetManager` via `IAssetLoader<AudioClip>`.

**D. Use a high-level engine library (ManagedBass/NAudio/SoundFlow).** Faster features, but native
licensing/deployment or platform limitations and larger dependency surface than the current milestone
needs. Rejected.

## Decision

1. **Package.** Pin `Silk.NET.OpenAL 2.23.0` in `Directory.Packages.props` (aligned with the other
   Silk.NET packages) and reference it only from `Engine.Audio.OpenAL`. License MIT; no native
   binaries are shipped by the package—native OpenAL must be present at runtime.
2. **Modules and edges.**
   - `Engine.Audio` (contracts + clip data + WAV loader) references `Engine.Assets` only, for
     `IAssetLoader<T>`/`AssetLoadException`. No Silk/OpenAL, Platform, Core, Rendering, Graphics or
     Scene references.
   - `Engine.Audio.OpenAL` references `Engine.Audio` + `Silk.NET.OpenAL`.
   - `Sandbox.Game` references both audio projects; `Tests/Engine.Audio.Tests` references
     `Engine.Audio` and `Engine.Assets`. No `Engine.Runtime → Engine.Audio` edge in Phase 7.
3. **Clip model.** `AudioClip` is immutable CPU PCM: interleaved 16-bit samples
   (`ReadOnlyMemory<short>`), `SampleRate` (> 0), `ChannelCount` (1 or 2), validated interleaved length,
   computed frame count and `Duration`. Clips are not `IDisposable` and can be cached by
   `AssetManager`.
4. **Device/source contracts.**
   - `IAudioDevice : IDisposable` — `IsInitialized`, `AudioDeviceInfo Info`, `Initialize()`,
     `CreateSource(AudioClip clip)`. `Initialize()` throws `AudioException` with diagnostics if the
     default device/context cannot be opened.
   - `IAudioSource : IDisposable` — `IsPlaying`, `Volume` (finite, `>= 0`), `Pitch` (finite, `> 0`),
     `Loop`, `Play()`, `Pause()`, `Stop()`. Each source owns its backend buffer and voice created from
     one clip; per-source buffer upload is accepted for Phase 7 (buffer sharing/voice pools deferred).
   - `AudioDeviceInfo(Backend, Version, Vendor, Renderer)` and `AudioException` in `Engine.Audio`.
5. **WAV loading.** `WavLoader : IAssetLoader<AudioClip>` decodes uncompressed PCM 16-bit mono/stereo
   RIFF/WAVE files (chunk parsing skips unknown chunks), throwing `AssetLoadException` with
   diagnostics for non-RIFF, unsupported formats/bits/channels, truncated or empty data. Loaded through
   `AssetManager` with content-relative `AssetPath` identity (ADR-008; no UUIDs). Decoders for
   compressed/streaming formats are out of scope.
6. **OpenAL backend.** `OpenALAudioDevice` loads `AL`/`ALContext`, opens the default device and
   context, validates and records `AudioDeviceInfo`, and creates `OpenALAudioSource` instances
   (buffer via `BufferData` with `Mono16`/`Stereo16`, source via Gen/Buffer/Play/Pause/Stop, properties
   via gain/pitch/looping state). Disposal releases sources' resources and then device/context;
   operations after disposal throw clear `ObjectDisposedException`/`AudioException`.
7. **Lifecycle and graceful failure.** The composition root creates and initializes
   `OpenALAudioDevice`; if initialization throws `AudioException`, it logs a warning and continues
   without audio (rendering/smoke mode unaffected). The application owns its `IAudioSource` and asset
   handle and disposes them before the device; the device is disposed after the application (before
   window teardown). No frame-loop update is required for basic playback in Phase 7.
8. **Sandbox demo.** Add a generated PCM WAV tone (`Assets/Audio/sandbox-tone.wav`), register
   `WavLoader`, load via `AssetManager`, create a source when audio is available, and play on Space;
   log controls and audio device info; keep all existing visuals/input/animation/physics/smoke mode.

## Consequences

- Engine-facing audio API is small, backend-agnostic, and future-proof for an `AudioSystem` (mixing,
  voice pools, shared clip buffers, music streaming, 3D audio) without breaking `IAudioDevice`/
  `IAudioSource`.
- Public APIs contain no Silk/OpenAL types; the package and native calls stay confined to
  `Engine.Audio.OpenAL`, and tests can cover clip/WAV logic without an audio device.
- Adds a native runtime requirement for audio (OpenAL); macOS works via the system framework,
  Windows/Linux need an OpenAL runtime (e.g., OpenAL Soft). Steam does not provide it automatically;
  release builds should bundle OpenAL Soft per platform (LGPL notice/source obligations apply) or
  provide an installer, and verify native library loading paths. Audio initialization failure degrades
  gracefully to silent mode rather than failing the engine.
- Per-source OpenAL buffer allocation can waste memory under many voices; buffer cache/voice pooling
  is an explicit follow-up.
- Only 16-bit PCM WAV is supported in Phase 7; compressed formats, streaming, mixing and spatial audio
  remain future work. Automated tests cannot verify audible playback; manual macOS listening is required.
