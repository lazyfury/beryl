using System.Numerics;

namespace Engine.Input;

/// <summary>
/// Polled input state that snapshots an <see cref="IInputSource"/> once per frame and computes
/// deterministic edge transitions and mouse deltas. Does not own or dispose the source; the
/// composition root owns both and disposes the source before the platform window.
/// </summary>
public sealed class InputSystem : IInputSystem
{
    private static readonly Key[] AllKeys = Enum.GetValues<Key>();
    private static readonly MouseButton[] AllMouseButtons = Enum.GetValues<MouseButton>();

    private readonly IInputSource _source;

    private HashSet<Key> _keysDown = new();
    private HashSet<Key> _keysNext = new();
    private readonly HashSet<Key> _keysPressed = new();
    private readonly HashSet<Key> _keysReleased = new();

    private HashSet<MouseButton> _buttonsDown = new();
    private HashSet<MouseButton> _buttonsNext = new();
    private readonly HashSet<MouseButton> _buttonsPressed = new();
    private readonly HashSet<MouseButton> _buttonsReleased = new();

    private bool _hasMousePosition;
    private Vector2 _previousMousePosition;
    private Vector2 _mousePosition;
    private Vector2 _mouseDelta;
    private Vector2 _scrollDelta;

    /// <summary>Creates an input system backed by <paramref name="source"/>.</summary>
    /// <param name="source">Raw input source; must stay alive and be disposed by its owner.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is <see langword="null"/>.</exception>
    public InputSystem(IInputSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        _source = source;
    }

    /// <inheritdoc />
    public void Update()
    {
        _keysPressed.Clear();
        _keysReleased.Clear();
        _keysNext.Clear();

        foreach (var key in AllKeys)
        {
            var isDown = _source.IsKeyDown(key);
            var wasDown = _keysDown.Contains(key);

            if (isDown)
            {
                _keysNext.Add(key);
            }

            if (isDown && !wasDown)
            {
                _keysPressed.Add(key);
            }
            else if (!isDown && wasDown)
            {
                _keysReleased.Add(key);
            }
        }

        (_keysDown, _keysNext) = (_keysNext, _keysDown);

        _buttonsPressed.Clear();
        _buttonsReleased.Clear();
        _buttonsNext.Clear();

        foreach (var button in AllMouseButtons)
        {
            var isDown = _source.IsMouseButtonDown(button);
            var wasDown = _buttonsDown.Contains(button);

            if (isDown)
            {
                _buttonsNext.Add(button);
            }

            if (isDown && !wasDown)
            {
                _buttonsPressed.Add(button);
            }
            else if (!isDown && wasDown)
            {
                _buttonsReleased.Add(button);
            }
        }

        (_buttonsDown, _buttonsNext) = (_buttonsNext, _buttonsDown);

        var position = _source.MousePosition;
        _mouseDelta = _hasMousePosition ? position - _previousMousePosition : Vector2.Zero;
        _previousMousePosition = position;
        _mousePosition = position;
        _hasMousePosition = true;

        _scrollDelta = _source.ScrollDelta;
        _source.ResetFrameState();
    }

    /// <inheritdoc />
    public bool IsKeyDown(Key key) => _keysDown.Contains(key);

    /// <inheritdoc />
    public bool WasKeyPressed(Key key) => _keysPressed.Contains(key);

    /// <inheritdoc />
    public bool WasKeyReleased(Key key) => _keysReleased.Contains(key);

    /// <inheritdoc />
    public bool IsMouseButtonDown(MouseButton button) => _buttonsDown.Contains(button);

    /// <inheritdoc />
    public bool WasMouseButtonPressed(MouseButton button) => _buttonsPressed.Contains(button);

    /// <inheritdoc />
    public bool WasMouseButtonReleased(MouseButton button) => _buttonsReleased.Contains(button);

    /// <inheritdoc />
    public Vector2 MousePosition => _mousePosition;

    /// <inheritdoc />
    public Vector2 MouseDelta => _mouseDelta;

    /// <inheritdoc />
    public Vector2 ScrollDelta => _scrollDelta;
}
