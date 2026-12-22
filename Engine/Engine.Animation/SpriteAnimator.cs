using Engine.Graphics;
using Engine.Scene;

namespace Engine.Animation;

/// <summary>
/// Component holding sprite animation playback state (clip, speed, elapsed time, current frame).
/// Components are passive: advance playback by calling <see cref="Advance"/> or by running
/// <see cref="SpriteAnimationSystem"/>; this component never drives the game loop.
/// </summary>
public sealed class SpriteAnimator : Component
{
    private SpriteAnimationClip? _clip;
    private float _speed = 1f;
    private float _currentTime;
    private int _currentFrameIndex;

    /// <summary>Gets the current clip, or <see langword="null"/> when no clip has been played.</summary>
    public SpriteAnimationClip? Clip => _clip;

    /// <summary>
    /// Gets or sets the playback speed multiplier. Must be finite and non-negative; 0 freezes
    /// progression while keeping the play state.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite or is negative.</exception>
    public float Speed
    {
        get => _speed;
        set
        {
            if (!float.IsFinite(value) || value < 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    value,
                    "Animation speed must be finite and non-negative.");
            }

            _speed = value;
        }
    }

    /// <summary>Gets whether playback is currently active.</summary>
    public bool IsPlaying { get; private set; }

    /// <summary>Gets the elapsed clip time in seconds (clamped to total duration for non-looping clips).</summary>
    public float CurrentTime => _currentTime;

    /// <summary>Gets the index of the frame currently displayed.</summary>
    public int CurrentFrameIndex => _currentFrameIndex;

    /// <summary>Gets the current frame's texture region, or <see langword="null"/> when no clip is assigned.</summary>
    public TextureRegion? CurrentRegion =>
        _clip is null ? null : _clip.Frames[_currentFrameIndex].Region;

    /// <summary>Starts playing <paramref name="clip"/> from the first frame.</summary>
    /// <param name="clip">Clip to play; must not be <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="clip"/> is <see langword="null"/>.</exception>
    public void Play(SpriteAnimationClip clip)
    {
        ArgumentNullException.ThrowIfNull(clip);

        _clip = clip;
        _currentTime = 0f;
        _currentFrameIndex = 0;
        IsPlaying = true;
    }

    /// <summary>Stops playback and resets elapsed time and frame index to the first frame.</summary>
    public void Stop()
    {
        IsPlaying = false;
        _currentTime = 0f;
        _currentFrameIndex = 0;
    }

    /// <summary>
    /// Advances playback by <paramref name="deltaSeconds"/> scaled by <see cref="Speed"/>.
    /// Non-positive/non-finite deltas, stopped animators, and animators without a clip are no-ops.
    /// Looping clips wrap elapsed time; non-looping clips clamp to the last frame and stop.
    /// </summary>
    /// <param name="deltaSeconds">Elapsed time in seconds.</param>
    public void Advance(float deltaSeconds)
    {
        if (!IsPlaying || _clip is null || !float.IsFinite(deltaSeconds) || deltaSeconds <= 0f || _speed == 0f)
        {
            return;
        }

        var time = _currentTime + (deltaSeconds * _speed);

        if (_clip.Loop)
        {
            time %= _clip.TotalDuration;

            if (time < 0f)
            {
                time += _clip.TotalDuration;
            }

            _currentTime = time;
            _currentFrameIndex = FindFrameIndex(_clip, time);
            return;
        }

        if (time >= _clip.TotalDuration)
        {
            _currentTime = _clip.TotalDuration;
            _currentFrameIndex = _clip.FrameCount - 1;
            IsPlaying = false;
            return;
        }

        _currentTime = time;
        _currentFrameIndex = FindFrameIndex(_clip, time);
    }

    private static int FindFrameIndex(SpriteAnimationClip clip, float time)
    {
        var frameEnd = 0f;

        for (var index = 0; index < clip.FrameCount; index++)
        {
            frameEnd += clip.Frames[index].Duration;

            if (time < frameEnd)
            {
                return index;
            }
        }

        // Elapsed time equal to the total duration lands on the last frame.
        return clip.FrameCount - 1;
    }
}
