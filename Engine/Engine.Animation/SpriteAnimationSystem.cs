using Engine.Rendering;
using Engine.Scene;
using SceneType = Engine.Scene.Scene;

namespace Engine.Animation;

/// <summary>
/// Advances all <see cref="SpriteAnimator"/> components in a scene and copies each animator's
/// current texture region into the sibling <see cref="SpriteRenderer"/>. Iterates entities in
/// scene insertion order; the application (or a future scene scheduler) invokes
/// <see cref="Update"/> with elapsed frame time.
/// </summary>
public sealed class SpriteAnimationSystem
{
    /// <summary>
    /// Advances animation state for every live entity in <paramref name="scene"/> and updates
    /// sprite regions.
    /// </summary>
    /// <param name="scene">Scene whose entities are processed.</param>
    /// <param name="deltaSeconds">Elapsed time in seconds since the previous update.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scene"/> is <see langword="null"/>.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1822:Mark members as static",
        Justification = "Systems expose an instance Update API consistently and may hold state later.")]
    public void Update(SceneType scene, float deltaSeconds)
    {
        ArgumentNullException.ThrowIfNull(scene);

        var entities = scene.Entities;

        for (var entityIndex = 0; entityIndex < entities.Count; entityIndex++)
        {
            var entity = entities[entityIndex];

            if (entity.IsDestroyed)
            {
                continue;
            }

            if (!entity.TryGetComponent<SpriteAnimator>(out var animator) || animator is null)
            {
                continue;
            }

            animator.Advance(deltaSeconds);

            if (animator.Clip is null)
            {
                continue;
            }

            if (entity.TryGetComponent<SpriteRenderer>(out var sprite) && sprite is not null)
            {
                sprite.SourceRegion = animator.CurrentRegion;
            }
        }
    }
}
