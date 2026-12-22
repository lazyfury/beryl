namespace Engine.Audio;

/// <summary>
/// Backend-agnostic audio playback source bound to one clip. Disposing the source releases its
/// backend buffer/voice; dispose sources before the owning device.
/// </summary>
public interface IAudioSource : IDisposable
{
    /// <summary>Gets whether the source is currently playing.</summary>
    bool IsPlaying { get; }

    /// <summary>Gets or sets the playback volume gain (finite, non-negative; 1 = unity).</summary>
    float Volume { get; set; }

    /// <summary>Gets or sets the playback pitch multiplier (finite, greater than zero; 1 = normal).</summary>
    float Pitch { get; set; }

    /// <summary>Gets or sets whether playback loops when the clip ends.</summary>
    bool Loop { get; set; }

    /// <summary>Starts or resumes playback.</summary>
    void Play();

    /// <summary>Pauses playback at the current position.</summary>
    void Pause();

    /// <summary>Stops playback and rewinds to the start.</summary>
    void Stop();
}
