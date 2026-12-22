namespace Engine.Audio;

/// <summary>
/// Immutable 16-bit PCM audio clip. Samples are interleaved signed 16-bit frames; supports mono or
/// stereo. Clips are CPU-side data and can be cached by the asset manager.
/// </summary>
public sealed class AudioClip
{
    /// <summary>Creates a validated PCM16 audio clip, copying the sample data.</summary>
    /// <param name="samples">Interleaved signed 16-bit samples; length must be a positive multiple of <paramref name="channelCount"/>.</param>
    /// <param name="sampleRate">Sample rate in frames per second; must be positive.</param>
    /// <param name="channelCount">Number of interleaved channels (1 = mono, 2 = stereo).</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the sample rate is not positive or the channel count is not 1 or 2.</exception>
    /// <exception cref="ArgumentException">Thrown when the sample buffer is empty or its length is not a multiple of the channel count.</exception>
    public AudioClip(ReadOnlyMemory<short> samples, int sampleRate, int channelCount)
    {
        if (sampleRate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "Sample rate must be greater than zero.");
        }

        if (channelCount is not (1 or 2))
        {
            throw new ArgumentOutOfRangeException(nameof(channelCount), channelCount, "Channel count must be 1 (mono) or 2 (stereo).");
        }

        if (samples.IsEmpty)
        {
            throw new ArgumentException("An audio clip must contain at least one sample frame.", nameof(samples));
        }

        if (samples.Length % channelCount != 0)
        {
            throw new ArgumentException(
                $"Interleaved sample count {samples.Length} is not a multiple of the channel count {channelCount}.",
                nameof(samples));
        }

        Samples = samples.ToArray();
        SampleRate = sampleRate;
        ChannelCount = channelCount;
        SampleFrameCount = Samples.Length / channelCount;
        Duration = TimeSpan.FromSeconds((double)SampleFrameCount / sampleRate);
    }

    /// <summary>Gets the interleaved signed 16-bit PCM samples.</summary>
    public ReadOnlyMemory<short> Samples { get; }

    /// <summary>Gets the sample rate in frames per second.</summary>
    public int SampleRate { get; }

    /// <summary>Gets the interleaved channel count (1 = mono, 2 = stereo).</summary>
    public int ChannelCount { get; }

    /// <summary>Gets the number of sample frames (one sample per channel per frame).</summary>
    public int SampleFrameCount { get; }

    /// <summary>Gets the clip duration computed from frames and sample rate.</summary>
    public TimeSpan Duration { get; }
}
