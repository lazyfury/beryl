# Phase 7 Plan — Audio Foundation via Silk.NET.OpenAL (Wrapped)

**Status: Implemented** — automated checks, smoke run, programmatic OpenAL playback verification and
no visual regression verified; owner acceptance pending.

Phase 7 follows Phase 6 (2D physics via wrapped Aether.Physics2D; accepted). It adds a small,
backend-agnostic audio layer for playing PCM audio clips, implemented on top of
**`Silk.NET.OpenAL 2.23.0`** (MIT, same pinned Silk.NET version family) behind engine-owned contracts.

Rules from [`AGENTS.md`](../AGENTS.md) and ADRs 001–010 apply unchanged. The audio decisions are
recorded in [ADR-011](architecture/decisions/ADR-011-audio-foundations.md) (Accepted — owner approved,
implemented).

## 1. Scope

In scope:

- Add pinned package **`Silk.NET.OpenAL 2.23.0`** to `Directory.Packages.props`; reference it only
  from the new `Engine.Audio.OpenAL` backend project.
- New `Engine.Audio` project (contracts + CPU clip data + WAV loader; references `Engine.Assets` for
  `IAssetLoader<T>`/`AssetLoadException`; no Silk/native dependencies):
  - `AudioClip`: immutable 16-bit PCM clip (`ReadOnlyMemory<short>` interleaved samples, `SampleRate`,
    `ChannelCount` 1 or 2, computed `SampleFrameCount`, `Duration`); validates positive sample rate,
    valid channels and interleaved length.
  - `AudioDeviceInfo` record (backend, version, vendor, renderer) reported after initialization.
  - `AudioException` for backend/device failures.
  - `IAudioDevice : IDisposable`: `IsInitialized`, `Info`, `Initialize()`, `CreateSource(AudioClip)`.
  - `IAudioSource : IDisposable`: `IsPlaying`, `Volume` (finite, `>= 0`), `Pitch` (finite, `> 0`),
    `Loop`, `Play()`, `Pause()`, `Stop()`.
  - `WavLoader : IAssetLoader<AudioClip>`: decodes uncompressed PCM WAV (16-bit, mono/stereo, RIFF/WAVE
    chunk parsing) into `AudioClip`; rejects unsupported/truncated files with `AssetLoadException`.
- New `Engine.Audio.OpenAL` project (references `Engine.Audio` + package `Silk.NET.OpenAL`):
  - `OpenALAudioDevice : IAudioDevice`: loads OpenAL/ALC APIs, opens default device and context, queries
    `Info`, creates `OpenALAudioSource` instances; deterministic context/device cleanup in `Dispose`.
  - `OpenALAudioSource : IAudioSource`: creates an OpenAL buffer from the clip and a source, wires
    plays/pause/stop, volume/pitch/loop properties, `IsPlaying` state query; disposes source then
    buffer; rejects use after source/device disposal.
  - Graceful failure: `Initialize()` throws `AudioException` with diagnostics when no device/context is
    available; callers (composition root) may choose to continue without audio.
- Sandbox demo: add a generated short PCM WAV asset (`Assets/Audio/sandbox-tone.wav`, mono 16-bit,
  ~0.4 s); register `WavLoader` with `AssetManager`; create/initialize `OpenALAudioDevice` in the
  composition root (log device info or warning fallback); load clip via `AssetHandle<AudioClip>`;
  create an `IAudioSource`; play on Space press (and log controls); dispose source, handle, device in
  strict teardown order. Existing visual/input/animation/physics demo, smoke mode and headless
  behavior remain intact.
- Tests: new `Tests/Engine.Audio.Tests` covering `AudioClip` validation, WAV loader (valid mono/stereo,
  extra chunk skipping, error cases), and public-API/backend isolation (no Silk/OpenAL types in
  `Engine.Audio`). Real-device OpenAL verification happens via Sandbox runtime on macOS (unit tests do
  not require an audio device).
- Documentation: ADR-011, module dependencies (new projects/edges/package), lifecycle ownership/
  teardown note, overview/README/AGENTS.

Out of scope (unchanged from roadmap):

- Streaming music, async loading, mixing buses/master volume UI, voice pooling/priority/stealing,
  spatial/3D audio, effects/filters, recording, MP3/OGG/FLAC decoders (WAV PCM only), hot reload,
  audio capture, editor audio panels, runtime audio system/hook (no `Runtime → Audio` edge in Phase 7).
- Sharing one OpenAL buffer across multiple sources for the same clip (per-source buffer in Phase 7;
  deferred alongside an `AudioSystem` voice/buffer cache).
- Custom audio backend or native P/Invoke implementation; Silk.NET.OpenAL wrapper is used.

## 2. Architecture (owner approved)

See [ADR-011](architecture/decisions/ADR-011-audio-foundations.md). Summary of the decisions:

1. **Package and backend split:** pin `Silk.NET.OpenAL 2.23.0` (MIT, same version as other Silk.NET
   packages) and wrap it in `Engine.Audio.OpenAL`, mirroring `Engine.Graphics` /
   `Engine.Graphics.OpenGL`. Public contracts live in `Engine.Audio` and expose no `Silk.NET.OpenAL`
   types; switching/adding a backend later only touches `Engine.Audio.OpenAL`.
2. **Native OpenAL dependency:** Silk.NET.OpenAL binds to the platform's native OpenAL runtime.
   Verified on macOS (system OpenAL framework; device opens and reports `1.1 / Apple Computer Inc. /
   Software` via a temporary test). Windows/Linux require OpenAL runtime libraries (e.g., OpenAL
   Soft); this must be documented and is a deployment consideration. Audio initialization failure
   is handled gracefully (logged warning, engine continues without sound).
3. **Projects/edges:**
   - `Engine.Audio` → `Engine.Assets` (WAV loader implements `IAssetLoader<AudioClip>`, uses
     `AssetLoadException`) — no Silk/Platform/Core/Rendering/Graphics references.
   - `Engine.Audio.OpenAL` → `Engine.Audio` + package `Silk.NET.OpenAL`.
   - `Sandbox.Game` → `Engine.Audio`, `Engine.Audio.OpenAL`.
   - `Tests/Engine.Audio.Tests` → `Engine.Audio`, `Engine.Assets`.
   - `Engine.Audio` stays free of `nkast`/Silk types in public APIs; other engine modules stay
     audio-free.
4. **Resource model (Phase 7):** `AudioClip` is immutable CPU PCM data (not `IDisposable`, cacheable by
   `AssetManager` like any asset). `IAudioSource` owns the backend buffer + playback voice created via
   `IAudioDevice.CreateSource(clip)`; sources are disposed before the device. Per-source buffer upload
   keeps ownership simple; buffer sharing/voice pools are deferred.
5. **Lifecycle:** composition root owns `OpenALAudioDevice` and initializes it (catching `AudioException`
   for optional audio); the application owns its `IAudioSource`/asset handle and disposes them in its
   `Dispose`; the device is disposed after the application and before/at window teardown. Frame loop
   needs no audio update in Phase 7; playback runs on the audio device thread managed by OpenAL.
6. **Asset loading:** WAV files are loaded via `AssetManager`/`WavLoader` using content-relative
   `AssetPath` (no global UUIDs; path identity per ADR-008). Only uncompressed PCM 16-bit WAV is
   supported; unsupported formats throw `AssetLoadException` with diagnostics.
7. **Sandbox usage:** Space triggers the loaded tone (restart source); startup log prints control hint
   and audio device info (or warning if unavailable). Smoke mode still exits 0 with or without an audio
   device.

## 3. Milestone 7 Waves

| Wave | Work package | Key deliverables | Status |
| --- | --- | --- | --- |
| 1 | Architecture/contracts | Finalize/approve ADR-011; pin `Silk.NET.OpenAL 2.23.0`; create `Engine.Audio` (`AudioClip`, `AudioDeviceInfo`, `AudioException`, `IAudioDevice`, `IAudioSource`, `WavLoader`) and update docs | Done |
| 2 | Clip + WAV loader + tests | Implement `AudioClip` and RIFF/WAVE PCM16 decoder (`WavLoader`); add `Tests/Engine.Audio.Tests` for clip/WAV validation and error cases | Done |
| 3 | OpenAL backend | Create `Engine.Audio.OpenAL` (`OpenALAudioDevice`, `OpenALAudioSource`); device/context open+validation+dispose, buffer/source creation, playback/property state, disposal guards | Done |
| 4 | Sandbox demo + asset | Generate `Assets/Audio/sandbox-tone.wav`, copy to output; register `WavLoader`; init audio device with graceful fallback; load clip via `AssetManager`; Space plays; strict teardown | Done |
| 5 | QA | Build 0 warnings, full test run, dependency/API audit (no Silk types in `Engine.Audio`; package only in `Engine.Audio.OpenAL`), smoke run with audio init log, visual no-regression, manual sound verification, docs status | Partial — automated + programmatic playback checks done; owner manual listen/acceptance pending |

## 4. Acceptance Criteria

Automated:

- `dotnet build`: 0 warnings, 0 errors (on macOS; package restored).
- `dotnet test`: existing 167 tests plus new `Engine.Audio.Tests` covering at least:
  - `AudioClip` validation: sample rate/channels/empty/pcm length mismatch; properties/duration computed
    correctly for mono and stereo;
  - `WavLoader` decodes valid 16-bit mono and stereo PCM WAV (correct sample rate, channels, samples);
  - `WavLoader` skips unknown/extra chunks (e.g., LIST/JUNK) and handles `data` before/after extras;
  - `WavLoader` rejects non-RIFF data, unsupported audio format/bits/channels, truncated header/data,
    empty data with `AssetLoadException`;
  - `WavLoader` integrates with `AssetManager` (`RegisterLoader`/`Load<AudioClip>` path, caching).
- Dependency audit: `Silk.NET.OpenAL` referenced only by `Engine.Audio.OpenAL`; `Engine.Audio` has no
  Silk/native references and exposes no Silk types; graph acyclic; no other new packages.
- Sandbox smoke run exits with code 0 whether audio initializes or not; log reports OpenAL device info
  or a clear warning, and teardown logs are ordered.

Manual (macOS first, Windows/Linux when available):

- Window starts with audio device info logged; pressing Space plays the tone audibly and repeated
  presses retrigger cleanly; no crash/leak on exit; existing visuals/input/animation/physics unchanged.
- On a machine without an OpenAL runtime/device, Sandbox logs a warning and still renders and exits 0
  (no unhandled exception).

## 5. Planned Module Edges and Package

| Edge / package | Reason | Status |
| --- | --- | --- |
| `Silk.NET.OpenAL 2.23.0` package in `Engine.Audio.OpenAL` | OpenAL backend bindings (MIT, same Silk version family) | Added (Phase 7) |
| `Engine.Audio` as separate project | Backend-agnostic clip/device/source contracts + WAV loader | Added (Phase 7) |
| `Engine.Audio → Engine.Assets` | `WavLoader : IAssetLoader<AudioClip>`; `AssetLoadException` | Added (Phase 7) |
| `Engine.Audio.OpenAL` as separate project | OpenAL implementation behind `IAudioDevice`/`IAudioSource` | Added (Phase 7) |
| `Engine.Audio.OpenAL → Engine.Audio` | Implements audio contracts | Added (Phase 7) |
| `Sandbox.Game → Engine.Audio`, `Engine.Audio.OpenAL` | Composition root wires device/loader and demo plays tone | Added (Phase 7) |
| `Tests/Engine.Audio.Tests → Engine.Audio, Engine.Assets` | Clip/WAV/asset-manager tests | Added (Phase 7) |

`Engine.Audio` must not reference `Engine.Platform`, `Engine.Core`, `Engine.Rendering`,
`Engine.Graphics`, `Engine.Scene`, OpenGL or Silk.NET; `Engine.Audio.OpenAL` references only
`Engine.Audio` plus the package. No new edges into `Engine.Runtime`.

## 6. Delivered (Phase 7)

- Package pinned: `Silk.NET.OpenAL 2.23.0` (MIT) in `Directory.Packages.props`; referenced only by
  `Engine.Audio.OpenAL`.
- `Engine.Audio` (refs `Engine.Assets` only): `AudioClip` (immutable PCM16 mono/stereo, validation,
  duration), `AudioDeviceInfo`, `AudioException`, `IAudioDevice`, `IAudioSource`, `WavLoader`
  (RIFF/WAVE PCM16 parser with unknown-chunk skipping/padding, clear `AssetLoadException` diagnostics).
- `Engine.Audio.OpenAL` (refs `Engine.Audio` + package, `AllowUnsafeBlocks`): `OpenALAudioDevice`
  (device/context open/validate/info/cleanup, `AudioException` on failure), `OpenALAudioSource`
  (buffer upload + source, gain/pitch/looping, play/pause/stop, `IsPlaying`, disposal guards).
- `Sandbox.Game`: generated `Assets/Audio/sandbox-tone.wav` (44100 Hz mono, 0.40 s two-tone blip);
  `WavLoader` registered with `AssetManager`; `OpenALAudioDevice` initialized with graceful warning
  fallback; clip loaded via handle; source created when audio is available; Space retriggers tone;
  teardown disposes source/handle → audio device → asset manager → input → GPU device → window.
- `Tests/Engine.Audio.Tests` (20 tests): clip validation/copy/computed duration, WAV mono/stereo decode,
  unknown chunk/padding skipping, invalid headers/unsupported formats/channels/rates/bits/truncation,
  file load and missing file errors, `AssetManager` cache integration.

## 7. Verification

Automated (macOS, .NET SDK 10.0.405):

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`: 187 passed, 0 failed (Core 11, Mathematics 4, Scene 24, Rendering 20, Assets 39,
  Input 12, Animation 33, Physics 24, Audio 20).
- Sandbox smoke run `--exit-after-frames=60`: exit code 0; logs show
  `Audio backend initialized: OpenAL 1.1 | vendor: Apple Computer Inc. | renderer: Software`, clip
  loaded (`44100 Hz, 1 ch, 0.40 s`), 11 entities, ordered teardown.
- Programmatic OpenAL check (temporary .NET 10 console referencing `Engine.Audio.OpenAL`): device info
  `OpenAL 1.1 / Apple Computer Inc. / Software`; source `IsPlaying` false before play, true after
  `Play()`, false after `Pause()`/`Stop()`, clean disposal.
- Dependency audit: `Silk.NET.OpenAL` referenced only by `Engine.Audio.OpenAL`; `Engine.Audio` has no
  Silk/native references and exposes only engine types; `Engine.Audio → Engine.Assets` only; graph
  acyclic.

Manual / platform checks:

- Audible playback on Space needs owner listening confirmation on the macOS machine. Windows/Linux
  runtime audio and OpenAL runtime deployment remain unverified. Release builds should bundle OpenAL
  Soft per platform (see ADR-011); Phase 7 uses system OpenAL with silent fallback.

## 8. Risks and Notes

- **Native runtime requirement:** `Silk.NET.OpenAL` is managed bindings over native OpenAL; macOS ships
  the OpenAL framework, while Windows/Linux need an OpenAL runtime (e.g., OpenAL Soft) installed or
  shipped. Steam does not install OpenAL automatically; release builds should bundle OpenAL Soft per
  platform (Windows `OpenAL32.dll` beside the exe, Linux `libopenal.so.1` with native load path/rpath,
  macOS framework or bundled dylib; LGPL license/notice). This is deferred to a packaging phase.
  Documented; `Initialize()` failures surface as `AudioException`, and the Sandbox falls back to
  silent mode so rendering/smoke tests still pass. Windows/Linux runtime audio remains unverified.
- **NuGet availability:** package metadata/restore was verified via the NuGet v3 flat container and a
  temporary .NET 10 project (OpenAL device opened on this macOS machine: `1.1`, Apple, Software).
  A transient NuGet SSL failure occurred during fetch; retry/mirror or global-cache population may be
  needed (same note as earlier package incidents).
- **Per-source buffer duplication:** each `CreateSource(clip)` uploads its own OpenAL buffer in
  Phase 7; many simultaneous voices replaying one clip waste memory. Deferred buffer cache/AudioSystem
  can optimize without changing `IAudioSource`.
- **No automated playback assertions:** unit tests cannot assert audible output; they cover clip/WAV
  logic and contract isolation, while the OpenAL device is verified by Sandbox logs + manual listen.
- **Threading/device lifetime:** all OpenAL calls run on the main thread in Phase 7; sources must be
  disposed before the device; disposal guards throw clear `ObjectDisposedException`/`AudioException`.
- **Format scope:** only uncompressed PCM 16-bit mono/stereo WAV; compressed/streaming formats and
  music playback are future work.
- **Package pinning:** `Silk.NET.OpenAL 2.23.0` stays aligned with the other Silk.NET packages; all
  Silk packages must remain on the same version.

## 9. Change Control

- Introducing `Silk.NET.OpenAL 2.23.0`, the `Engine.Audio` and `Engine.Audio.OpenAL` projects, and
  their edges requires owner approval of ADR-011 before implementation.
- Existing module public APIs stay unchanged. `Engine.Audio` public contracts must not expose Silk.NET
  or native types; future audio systems (mixing, voices, 3D) layer on top of `IAudioDevice`.
