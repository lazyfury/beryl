namespace Engine.Audio;

/// <summary>
/// Backend-agnostic audio device. All members must be called on the thread that owns the device;
/// sources created by the device must be disposed before the device is disposed.
/// </summary>
public interface IAudioDevice : IDisposable
{
    /// <summary>Gets whether <see cref="Initialize"/> has completed successfully.</summary>
    bool IsInitialized { get; }

    /// <summary>Gets information about the initialized backend/device. Valid after <see cref="Initialize"/>.</summary>
    AudioDeviceInfo Info { get; }

    /// <summary>
    /// Opens the default audio device/context. Throws <see cref="AudioException"/> with diagnostics
    /// when no device or backend runtime is available.
    /// </summary>
    void Initialize();

    /// <summary>
    /// Creates a playback source for <paramref name="clip"/>. The caller owns the returned source
    /// and must dispose it before disposing the device.
    /// </summary>
    /// <param name="clip">Clip to play.</param>
    /// <returns>A new audio source.</returns>
    IAudioSource CreateSource(AudioClip clip);
}
