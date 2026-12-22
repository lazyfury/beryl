using System.Numerics;

namespace Engine.Input;

/// <summary>
/// Backend-specific source of raw polled input state. Implementations translate platform events
/// into engine types; they must never leak backend types into public contracts.
/// All members must be called on the thread that owns the platform window.
/// </summary>
public interface IInputSource : IDisposable
{
    /// <summary>Gets whether <paramref name="key"/> is currently held down.</summary>
    /// <param name="key">Key to query.</param>
    bool IsKeyDown(Key key);

    /// <summary>Gets whether <paramref name="button"/> is currently held down.</summary>
    /// <param name="button">Mouse button to query.</param>
    bool IsMouseButtonDown(MouseButton button);

    /// <summary>
    /// Gets the current mouse position in logical client pixels, with origin at the top-left of
    /// the client area and +Y pointing down.
    /// </summary>
    Vector2 MousePosition { get; }

    /// <summary>
    /// Gets the wheel movement accumulated since the last <see cref="ResetFrameState"/> call.
    /// X is horizontal and Y is vertical; positive Y means scrolling up / away from the user.
    /// </summary>
    Vector2 ScrollDelta { get; }

    /// <summary>
    /// Clears per-frame accumulated state (scroll delta). Called once per frame by the input
    /// system after it has captured the frame snapshot. Held key/button state is not cleared.
    /// </summary>
    void ResetFrameState();
}
