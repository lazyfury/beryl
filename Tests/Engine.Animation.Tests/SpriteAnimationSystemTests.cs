using Engine.Animation;
using Engine.Graphics;
using Engine.Rendering;
using Engine.Scene;
using SceneType = Engine.Scene.Scene;

namespace Engine.Animation.Tests;

public class SpriteAnimationSystemTests
{
    private static readonly TextureRegion Region0 = new(0, 0, 16, 16);
    private static readonly TextureRegion Region1 = new(16, 0, 16, 16);

    private static SpriteAnimationClip CreateClip(bool loop = false)
    {
        return new SpriteAnimationClip(
        [
            new SpriteAnimationFrame(Region0, 0.5f),
            new SpriteAnimationFrame(Region1, 0.5f),
        ], loop);
    }

    [Fact]
    public void Update_NullScene_Throws()
    {
        var system = new SpriteAnimationSystem();

        Assert.Throws<ArgumentNullException>(() => system.Update(null!, 0.1f));
    }

    [Fact]
    public void Update_AdvancesAnimatorAndAppliesRegionToSpriteRenderer()
    {
        var scene = new SceneType();
        var entity = scene.CreateEntity("Animated");
        var animator = entity.AddComponent<SpriteAnimator>();
        var sprite = entity.AddComponent<SpriteRenderer>();
        animator.Play(CreateClip());

        var system = new SpriteAnimationSystem();
        system.Update(scene, 0.6f);

        Assert.Equal(0.6f, animator.CurrentTime, 5);
        Assert.Equal(1, animator.CurrentFrameIndex);
        Assert.Equal(Region1, sprite.SourceRegion);
    }

    [Fact]
    public void Update_AnimatorWithoutSpriteRenderer_StillAdvances()
    {
        var scene = new SceneType();
        var entity = scene.CreateEntity("AnimatorOnly");
        var animator = entity.AddComponent<SpriteAnimator>();
        animator.Play(CreateClip());

        var system = new SpriteAnimationSystem();
        system.Update(scene, 0.25f);

        Assert.Equal(0.25f, animator.CurrentTime, 5);
        Assert.Equal(0, animator.CurrentFrameIndex);
    }

    [Fact]
    public void Update_SpriteRendererWithoutAnimator_IsUnchanged()
    {
        var scene = new SceneType();
        var entity = scene.CreateEntity("Static");
        var sprite = entity.AddComponent<SpriteRenderer>();
        var preset = new TextureRegion(0, 0, 8, 8);
        sprite.SourceRegion = preset;

        var system = new SpriteAnimationSystem();
        system.Update(scene, 1f);

        Assert.Equal(preset, sprite.SourceRegion);
    }

    [Fact]
    public void Update_AnimatorWithoutClip_LeavesSpriteRegionUnchanged()
    {
        var scene = new SceneType();
        var entity = scene.CreateEntity("NoClip");
        entity.AddComponent<SpriteAnimator>();
        var sprite = entity.AddComponent<SpriteRenderer>();
        var preset = new TextureRegion(0, 0, 8, 8);
        sprite.SourceRegion = preset;

        var system = new SpriteAnimationSystem();
        system.Update(scene, 1f);

        Assert.Equal(preset, sprite.SourceRegion);
    }

    [Fact]
    public void Update_ProcessesMultipleEntitiesInSceneOrder_AndAppliesFrameZeroWithoutDelta()
    {
        var scene = new SceneType();
        var first = scene.CreateEntity("First");
        var firstAnimator = first.AddComponent<SpriteAnimator>();
        var firstSprite = first.AddComponent<SpriteRenderer>();
        firstAnimator.Play(CreateClip(loop: true));

        var second = scene.CreateEntity("Second");
        var secondAnimator = second.AddComponent<SpriteAnimator>();
        var secondSprite = second.AddComponent<SpriteRenderer>();
        secondAnimator.Play(CreateClip(loop: true));

        var system = new SpriteAnimationSystem();
        system.Update(scene, 0f);

        Assert.Equal(Region0, firstSprite.SourceRegion);
        Assert.Equal(Region0, secondSprite.SourceRegion);
        Assert.Equal(0f, firstAnimator.CurrentTime);
        Assert.Equal(0f, secondAnimator.CurrentTime);
    }

    [Fact]
    public void Update_SkipsDestroyedEntities()
    {
        var scene = new SceneType();
        var destroyed = scene.CreateEntity("Destroyed");
        var destroyedAnimator = destroyed.AddComponent<SpriteAnimator>();
        destroyedAnimator.Play(CreateClip());
        scene.DestroyEntity(destroyed);

        var alive = scene.CreateEntity("Alive");
        var aliveAnimator = alive.AddComponent<SpriteAnimator>();
        var aliveSprite = alive.AddComponent<SpriteRenderer>();
        aliveAnimator.Play(CreateClip());

        var system = new SpriteAnimationSystem();
        system.Update(scene, 0.6f);

        Assert.Equal(0.6f, aliveAnimator.CurrentTime, 5);
        Assert.Equal(Region1, aliveSprite.SourceRegion);
        Assert.Equal(0f, destroyedAnimator.CurrentTime);
    }
}
