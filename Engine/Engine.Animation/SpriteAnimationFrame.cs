using Engine.Graphics;

namespace Engine.Animation;

/// <summary>One frame of a sprite animation clip: a texture region shown for a duration.</summary>
public readonly record struct SpriteAnimationFrame
{
    /// <summary>Creates a validated animation frame.</summary>
    /// <param name="region">Pixel-space texture region displayed by this frame.</param>
    /// <param name="duration">Frame duration in seconds; must be finite and greater than zero.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="duration"/> is not finite or not positive.</exception>
    public SpriteAnimationFrame(TextureRegion region, float duration)
    {
        if (!float.IsFinite(duration) || duration <= 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(duration),
                duration,
                "Frame duration must be finite and greater than zero.");
        }

        Region = region;
        Duration = duration;
    }

    /// <summary>Gets the texture region displayed by this frame.</summary>
    public TextureRegion Region { get; }

    /// <summary>Gets the frame duration in seconds.</summary>
    public float Duration { get; }
}
