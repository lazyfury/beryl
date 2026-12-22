using System.Collections.ObjectModel;

namespace Engine.Animation;

/// <summary>
/// Ordered sequence of sprite animation frames. Frames cover contiguous time intervals
/// <c>[start, end)</c>; the clip is immutable after construction.
/// </summary>
public sealed class SpriteAnimationClip
{
    private readonly ReadOnlyCollection<SpriteAnimationFrame> _frames;

    /// <summary>Creates a sprite animation clip.</summary>
    /// <param name="frames">Non-empty ordered frames; each frame duration must be finite and positive.</param>
    /// <param name="loop">Whether playback wraps to the first frame after the total duration.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="frames"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when the frame list is empty or contains invalid durations.</exception>
    public SpriteAnimationClip(IReadOnlyList<SpriteAnimationFrame> frames, bool loop = false)
    {
        ArgumentNullException.ThrowIfNull(frames);

        if (frames.Count == 0)
        {
            throw new ArgumentException("An animation clip must contain at least one frame.", nameof(frames));
        }

        var copy = new SpriteAnimationFrame[frames.Count];
        var totalDuration = 0f;

        for (var index = 0; index < frames.Count; index++)
        {
            var frame = frames[index];

            if (!float.IsFinite(frame.Duration) || frame.Duration <= 0f)
            {
                throw new ArgumentException(
                    $"Frame {index} has an invalid duration ({frame.Duration}); durations must be finite and greater than zero.",
                    nameof(frames));
            }

            totalDuration += frame.Duration;

            if (!float.IsFinite(totalDuration))
            {
                throw new ArgumentException("The clip's total duration is not finite.", nameof(frames));
            }

            copy[index] = frame;
        }

        _frames = Array.AsReadOnly(copy);
        Loop = loop;
        TotalDuration = totalDuration;
    }

    /// <summary>Gets the ordered frames of this clip.</summary>
    public IReadOnlyList<SpriteAnimationFrame> Frames => _frames;

    /// <summary>Gets the number of frames in this clip.</summary>
    public int FrameCount => _frames.Count;

    /// <summary>Gets the total clip duration in seconds.</summary>
    public float TotalDuration { get; }

    /// <summary>Gets whether the clip loops when playback reaches <see cref="TotalDuration"/>.</summary>
    public bool Loop { get; }
}
