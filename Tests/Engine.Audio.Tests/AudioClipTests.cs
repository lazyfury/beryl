using Engine.Audio;

namespace Engine.Audio.Tests;

public class AudioClipTests
{
    [Fact]
    public void MonoClip_ComputesFramesDuration_AndCopiesSamples()
    {
        var source = new short[] { 100, -100, 200 };

        var clip = new AudioClip(source, 1000, 1);

        Assert.Equal(3, clip.SampleFrameCount);
        Assert.Equal(1000, clip.SampleRate);
        Assert.Equal(1, clip.ChannelCount);
        Assert.Equal(TimeSpan.FromSeconds(0.003), clip.Duration);
        Assert.Equal(new short[] { 100, -100, 200 }, clip.Samples.ToArray());

        source[0] = 999;
        Assert.Equal(100, clip.Samples.Span[0]);
    }

    [Fact]
    public void StereoClip_ComputesFramesFromInterleavedSamples()
    {
        var clip = new AudioClip(new short[] { 1, 2, 3, 4, 5, 6 }, 48000, 2);

        Assert.Equal(3, clip.SampleFrameCount);
        Assert.Equal(2, clip.ChannelCount);
        Assert.Equal(TimeSpan.FromSeconds(3.0 / 48000.0), clip.Duration);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void InvalidSampleRate_Throws(int sampleRate)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioClip(new short[] { 1 }, sampleRate, 1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void InvalidChannelCount_Throws(int channels)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioClip(new short[] { 1, 2 }, 44100, channels));
    }

    [Fact]
    public void EmptySamples_Throws()
    {
        Assert.Throws<ArgumentException>(() => new AudioClip(ReadOnlyMemory<short>.Empty, 44100, 1));
    }

    [Fact]
    public void StereoSampleLengthNotMultipleOfChannels_Throws()
    {
        Assert.Throws<ArgumentException>(() => new AudioClip(new short[] { 1, 2, 3 }, 44100, 2));
    }
}
