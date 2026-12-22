using System.Numerics;

namespace Engine.Input;

/// <summary>
/// Read-only snapshot of input state for the current frame, exposed to game code.
/// Query methods and properties reflect the most recent <see cref="IInputSystem.Update"/> call;
/// before the first update, all keys/buttons are released and deltas are zero.
/// </summary>
public interface IInputState
{
    /// <summary>Gets whether <paramref name="key"/> is held down in the current frame.</summary>
    /// <param name="key">Key to query.</param>
    bool IsKeyDown(Key key);

    /// <summary>Gets whether <paramref name="key"/> transitioned from up to down in this frame.</summary>
    /// <param name="key">Key to query.</param>
    bool WasKeyPressed(Key key);

    /// <summary>Gets whether <paramref name="key"/> transitioned from down to up in this frame.</summary>
    /// <param name="key">Key to query.</param>
    bool WasKeyReleased(Key key);

    /// <summary>Gets whether <paramref name="button"/> is held down in the current frame.</summary>
    /// <param name="button">Mouse button to query.</param>
    bool IsMouseButtonDown(MouseButton button);

    /// <summary>Gets whether <paramref name="button"/> transitioned from up to down in this frame.</summary>
    /// <param name="button">Mouse button to query.</param>
    bool WasMouseButtonPressed(MouseButton button);

    /// <summary>Gets whether <paramref name="button"/> transitioned from down to up in this frame.</summary>
    /// <param name="button">Mouse button to query.</param>
    bool WasMouseButtonReleased(MouseButton button);

    /// <summary>
    /// Gets the mouse position in logical client pixels, top-left origin, +Y down, as of the
    /// current frame.
    /// </summary>
    Vector2 MousePosition { get; }

    /// <summary>
    /// Gets the mouse movement since the previous frame snapshot. Zero on the first frame.
    /// </summary>
    Vector2 MouseDelta { get; }

    /// <summary>
    /// Gets the wheel movement for the current frame. Positive Y means scrolling up / away from
    /// the user; the value is reset to zero on the next update unless new wheel events arrive.
    /// </summary>
    Vector2 ScrollDelta { get; }
}
