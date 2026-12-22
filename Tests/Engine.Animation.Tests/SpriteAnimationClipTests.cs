using Engine.Animation;
using Engine.Graphics;

namespace Engine.Animation.Tests;

public class SpriteAnimationClipTests
{
    private static readonly TextureRegion Frame0 = new(0, 0, 16, 16);
    private static readonly TextureRegion Frame1 = new(16, 0, 16, 16);

    [Theory]
    [InlineData(0f)]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Frame_InvalidDuration_Throws(float duration)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpriteAnimationFrame(Frame0, duration));
    }

    [Fact]
    public void Frame_ExposesValues()
    {
        var frame = new SpriteAnimationFrame(Frame0, 0.25f);

        Assert.Equal(Frame0, frame.Region);
        Assert.Equal(0.25f, frame.Duration);
    }

    [Fact]
    public void Clip_NullFrames_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new SpriteAnimationClip(null!));
    }

    [Fact]
    public void Clip_EmptyFrames_Throws()
    {
        Assert.Throws<ArgumentException>(() => new SpriteAnimationClip([]));
    }

    [Fact]
    public void Clip_InvalidFrameDurationInList_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            new SpriteAnimationClip([new SpriteAnimationFrame(Frame0, 0.5f), default]));
    }

    [Fact]
    public void Clip_ComputesTotalDurationAndLoopDefault()
    {
        var frames = new[]
        {
            new SpriteAnimationFrame(Frame0, 0.25f),
            new SpriteAnimationFrame(Frame1, 0.75f),
        };

        var clip = new SpriteAnimationClip(frames);

        Assert.Equal(2, clip.FrameCount);
        Assert.Equal(1f, clip.TotalDuration, 5);
        Assert.False(clip.Loop);
        Assert.Equal(Frame0, clip.Frames[0].Region);
        Assert.Equal(Frame1, clip.Frames[1].Region);

        var looping = new SpriteAnimationClip(frames, loop: true);
        Assert.True(looping.Loop);
    }

    [Fact]
    public void Clip_FramesCollectionIsReadOnlyCopy()
    {
        var frames = new List<SpriteAnimationFrame> { new(Frame0, 0.5f) };
        var clip = new SpriteAnimationClip(frames);

        frames.Add(new SpriteAnimationFrame(Frame1, 0.5f));

        Assert.Equal(1, clip.FrameCount);
        Assert.Equal(0.5f, clip.TotalDuration, 5);
    }
}
