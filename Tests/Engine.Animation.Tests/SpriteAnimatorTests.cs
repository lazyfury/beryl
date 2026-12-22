using Engine.Animation;
using Engine.Graphics;

namespace Engine.Animation.Tests;

public class SpriteAnimatorTests
{
    private static readonly TextureRegion Region0 = new(0, 0, 16, 16);
    private static readonly TextureRegion Region1 = new(16, 0, 16, 16);
    private static readonly TextureRegion Region2 = new(32, 0, 16, 16);

    private static SpriteAnimationClip CreateClip(bool loop = false, params float[] durations)
    {
        var regions = new[] { Region0, Region1, Region2 };
        var frames = durations
            .Select((duration, index) => new SpriteAnimationFrame(regions[index], duration))
            .ToArray();
        return new SpriteAnimationClip(frames, loop);
    }

    [Fact]
    public void Defaults_AreStoppedWithoutClip()
    {
        var animator = new SpriteAnimator();

        Assert.Null(animator.Clip);
        Assert.Equal(1f, animator.Speed);
        Assert.False(animator.IsPlaying);
        Assert.Equal(0f, animator.CurrentTime);
        Assert.Equal(0, animator.CurrentFrameIndex);
        Assert.Null(animator.CurrentRegion);
    }

    [Fact]
    public void Play_NullClip_Throws()
    {
        var animator = new SpriteAnimator();

        Assert.Throws<ArgumentNullException>(() => animator.Play(null!));
    }

    [Fact]
    public void Play_StartsFromFirstFrame()
    {
        var animator = new SpriteAnimator();
        var clip = CreateClip(false, 0.5f, 0.5f);

        animator.Play(clip);

        Assert.Same(clip, animator.Clip);
        Assert.True(animator.IsPlaying);
        Assert.Equal(0f, animator.CurrentTime);
        Assert.Equal(0, animator.CurrentFrameIndex);
        Assert.Equal(Region0, animator.CurrentRegion);
    }

    [Fact]
    public void Advance_NonLooping_SelectsFramesByIntervalAndStopsAtEnd()
    {
        var animator = new SpriteAnimator();
        animator.Play(CreateClip(false, 0.5f, 0.5f, 1.0f));

        animator.Advance(0.25f);
        Assert.Equal(0, animator.CurrentFrameIndex);
        Assert.Equal(Region0, animator.CurrentRegion);
        Assert.True(animator.IsPlaying);

        animator.Advance(0.25f);
        Assert.Equal(0.5f, animator.CurrentTime, 5);
        Assert.Equal(1, animator.CurrentFrameIndex);
        Assert.Equal(Region1, animator.CurrentRegion);

        animator.Advance(0.5f);
        Assert.Equal(1.0f, animator.CurrentTime, 5);
        Assert.Equal(2, animator.CurrentFrameIndex);
        Assert.Equal(Region2, animator.CurrentRegion);
        Assert.True(animator.IsPlaying);

        animator.Advance(0.5f);
        Assert.Equal(1.5f, animator.CurrentTime, 5);
        Assert.Equal(2, animator.CurrentFrameIndex);

        animator.Advance(0.5f);
        Assert.Equal(2.0f, animator.CurrentTime, 5);
        Assert.Equal(2, animator.CurrentFrameIndex);
        Assert.Equal(Region2, animator.CurrentRegion);
        Assert.False(animator.IsPlaying);

        animator.Advance(1f);
        Assert.Equal(2.0f, animator.CurrentTime, 5);
        Assert.Equal(2, animator.CurrentFrameIndex);
    }

    [Fact]
    public void Advance_Looping_WrapsElapsedTime()
    {
        var animator = new SpriteAnimator();
        animator.Play(CreateClip(true, 0.5f, 0.5f));

        animator.Advance(0.75f);
        Assert.Equal(0.75f, animator.CurrentTime, 5);
        Assert.Equal(1, animator.CurrentFrameIndex);
        Assert.True(animator.IsPlaying);

        animator.Advance(0.5f);
        Assert.Equal(0.25f, animator.CurrentTime, 5);
        Assert.Equal(0, animator.CurrentFrameIndex);
        Assert.Equal(Region0, animator.CurrentRegion);

        animator.Advance(0.75f);
        Assert.Equal(0f, animator.CurrentTime, 5);
        Assert.Equal(0, animator.CurrentFrameIndex);
        Assert.True(animator.IsPlaying);
    }

    [Fact]
    public void Advance_ScalesBySpeed_AndZeroSpeedFreezes()
    {
        var animator = new SpriteAnimator { Speed = 2f };
        animator.Play(CreateClip(false, 1f, 1f));

        animator.Advance(0.25f);
        Assert.Equal(0.5f, animator.CurrentTime, 5);
        Assert.Equal(0, animator.CurrentFrameIndex);

        animator.Advance(0.25f);
        Assert.Equal(1f, animator.CurrentTime, 5);
        Assert.Equal(1, animator.CurrentFrameIndex);

        animator.Speed = 0f;
        animator.Advance(1f);
        Assert.Equal(1f, animator.CurrentTime, 5);
        Assert.Equal(1, animator.CurrentFrameIndex);
        Assert.True(animator.IsPlaying);
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Speed_InvalidValue_Throws(float speed)
    {
        var animator = new SpriteAnimator();

        Assert.Throws<ArgumentOutOfRangeException>(() => animator.Speed = speed);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-0.5f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Advance_InvalidDelta_IsNoOp(float delta)
    {
        var animator = new SpriteAnimator();
        animator.Play(CreateClip(false, 1f));

        animator.Advance(delta);

        Assert.Equal(0f, animator.CurrentTime);
        Assert.Equal(0, animator.CurrentFrameIndex);
        Assert.True(animator.IsPlaying);
    }

    [Fact]
    public void Advance_WhenStoppedOrWithoutClip_IsNoOp()
    {
        var animator = new SpriteAnimator();

        animator.Advance(1f);
        Assert.Equal(0f, animator.CurrentTime);
        Assert.Null(animator.CurrentRegion);

        animator.Play(CreateClip(false, 1f));
        animator.Stop();
        animator.Advance(1f);

        Assert.False(animator.IsPlaying);
        Assert.Equal(0f, animator.CurrentTime);
        Assert.Equal(0, animator.CurrentFrameIndex);
    }

    [Fact]
    public void Stop_ResetsPlaybackState()
    {
        var animator = new SpriteAnimator();
        animator.Play(CreateClip(false, 0.5f, 0.5f));
        animator.Advance(0.75f);
        Assert.Equal(1, animator.CurrentFrameIndex);

        animator.Stop();

        Assert.False(animator.IsPlaying);
        Assert.Equal(0f, animator.CurrentTime);
        Assert.Equal(0, animator.CurrentFrameIndex);
        Assert.Equal(Region0, animator.CurrentRegion);
    }

    [Fact]
    public void Play_ReplacesClipAndRestarts()
    {
        var animator = new SpriteAnimator();
        animator.Play(CreateClip(false, 0.5f, 0.5f));
        animator.Advance(0.75f);

        var second = CreateClip(false, 2f);
        animator.Play(second);

        Assert.Same(second, animator.Clip);
        Assert.Equal(0f, animator.CurrentTime);
        Assert.Equal(0, animator.CurrentFrameIndex);
        Assert.Equal(Region0, animator.CurrentRegion);
        Assert.True(animator.IsPlaying);
    }
}
