using System.Numerics;
using Engine.Input;
using Silk.NET.Input;
using Silk.NET.Windowing;
using SilkKey = Silk.NET.Input.Key;
using SilkMouseButton = Silk.NET.Input.MouseButton;
using EngineKey = Engine.Input.Key;
using EngineMouseButton = Engine.Input.MouseButton;

namespace Engine.Platform;

/// <summary>
/// Silk.NET implementation of <see cref="IInputSource"/>. Translates platform input devices into
/// engine key/button enums and aggregates connected keyboards/mice. All members must be called on
/// the thread that owns the window; the wrapped <see cref="IInputContext"/> is disposed with this
/// source and must be disposed before the window is disposed.
/// </summary>
internal sealed class SilkInputSource : IInputSource
{
    private static readonly (SilkKey Silk, EngineKey Engine)[] KeyMappings =
    [
        (SilkKey.Space, EngineKey.Space),
        (SilkKey.Apostrophe, EngineKey.Apostrophe),
        (SilkKey.Comma, EngineKey.Comma),
        (SilkKey.Minus, EngineKey.Minus),
        (SilkKey.Period, EngineKey.Period),
        (SilkKey.Slash, EngineKey.Slash),
        (SilkKey.Number0, EngineKey.Number0),
        (SilkKey.Number1, EngineKey.Number1),
        (SilkKey.Number2, EngineKey.Number2),
        (SilkKey.Number3, EngineKey.Number3),
        (SilkKey.Number4, EngineKey.Number4),
        (SilkKey.Number5, EngineKey.Number5),
        (SilkKey.Number6, EngineKey.Number6),
        (SilkKey.Number7, EngineKey.Number7),
        (SilkKey.Number8, EngineKey.Number8),
        (SilkKey.Number9, EngineKey.Number9),
        (SilkKey.Semicolon, EngineKey.Semicolon),
        (SilkKey.Equal, EngineKey.Equal),
        (SilkKey.A, EngineKey.A),
        (SilkKey.B, EngineKey.B),
        (SilkKey.C, EngineKey.C),
        (SilkKey.D, EngineKey.D),
        (SilkKey.E, EngineKey.E),
        (SilkKey.F, EngineKey.F),
        (SilkKey.G, EngineKey.G),
        (SilkKey.H, EngineKey.H),
        (SilkKey.I, EngineKey.I),
        (SilkKey.J, EngineKey.J),
        (SilkKey.K, EngineKey.K),
        (SilkKey.L, EngineKey.L),
        (SilkKey.M, EngineKey.M),
        (SilkKey.N, EngineKey.N),
        (SilkKey.O, EngineKey.O),
        (SilkKey.P, EngineKey.P),
        (SilkKey.Q, EngineKey.Q),
        (SilkKey.R, EngineKey.R),
        (SilkKey.S, EngineKey.S),
        (SilkKey.T, EngineKey.T),
        (SilkKey.U, EngineKey.U),
        (SilkKey.V, EngineKey.V),
        (SilkKey.W, EngineKey.W),
        (SilkKey.X, EngineKey.X),
        (SilkKey.Y, EngineKey.Y),
        (SilkKey.Z, EngineKey.Z),
        (SilkKey.LeftBracket, EngineKey.LeftBracket),
        (SilkKey.BackSlash, EngineKey.Backslash),
        (SilkKey.RightBracket, EngineKey.RightBracket),
        (SilkKey.GraveAccent, EngineKey.GraveAccent),
        (SilkKey.Escape, EngineKey.Escape),
        (SilkKey.Enter, EngineKey.Enter),
        (SilkKey.Tab, EngineKey.Tab),
        (SilkKey.Backspace, EngineKey.Backspace),
        (SilkKey.Insert, EngineKey.Insert),
        (SilkKey.Delete, EngineKey.Delete),
        (SilkKey.Right, EngineKey.Right),
        (SilkKey.Left, EngineKey.Left),
        (SilkKey.Down, EngineKey.Down),
        (SilkKey.Up, EngineKey.Up),
        (SilkKey.PageUp, EngineKey.PageUp),
        (SilkKey.PageDown, EngineKey.PageDown),
        (SilkKey.Home, EngineKey.Home),
        (SilkKey.End, EngineKey.End),
        (SilkKey.CapsLock, EngineKey.CapsLock),
        (SilkKey.ScrollLock, EngineKey.ScrollLock),
        (SilkKey.NumLock, EngineKey.NumLock),
        (SilkKey.PrintScreen, EngineKey.PrintScreen),
        (SilkKey.Pause, EngineKey.Pause),
        (SilkKey.F1, EngineKey.F1),
        (SilkKey.F2, EngineKey.F2),
        (SilkKey.F3, EngineKey.F3),
        (SilkKey.F4, EngineKey.F4),
        (SilkKey.F5, EngineKey.F5),
        (SilkKey.F6, EngineKey.F6),
        (SilkKey.F7, EngineKey.F7),
        (SilkKey.F8, EngineKey.F8),
        (SilkKey.F9, EngineKey.F9),
        (SilkKey.F10, EngineKey.F10),
        (SilkKey.F11, EngineKey.F11),
        (SilkKey.F12, EngineKey.F12),
        (SilkKey.Keypad0, EngineKey.Keypad0),
        (SilkKey.Keypad1, EngineKey.Keypad1),
        (SilkKey.Keypad2, EngineKey.Keypad2),
        (SilkKey.Keypad3, EngineKey.Keypad3),
        (SilkKey.Keypad4, EngineKey.Keypad4),
        (SilkKey.Keypad5, EngineKey.Keypad5),
        (SilkKey.Keypad6, EngineKey.Keypad6),
        (SilkKey.Keypad7, EngineKey.Keypad7),
        (SilkKey.Keypad8, EngineKey.Keypad8),
        (SilkKey.Keypad9, EngineKey.Keypad9),
        (SilkKey.KeypadDecimal, EngineKey.KeypadDecimal),
        (SilkKey.KeypadDivide, EngineKey.KeypadDivide),
        (SilkKey.KeypadMultiply, EngineKey.KeypadMultiply),
        (SilkKey.KeypadSubtract, EngineKey.KeypadSubtract),
        (SilkKey.KeypadAdd, EngineKey.KeypadAdd),
        (SilkKey.KeypadEnter, EngineKey.KeypadEnter),
        (SilkKey.KeypadEqual, EngineKey.KeypadEqual),
        (SilkKey.ShiftLeft, EngineKey.ShiftLeft),
        (SilkKey.ControlLeft, EngineKey.ControlLeft),
        (SilkKey.AltLeft, EngineKey.AltLeft),
        (SilkKey.SuperLeft, EngineKey.SuperLeft),
        (SilkKey.ShiftRight, EngineKey.ShiftRight),
        (SilkKey.ControlRight, EngineKey.ControlRight),
        (SilkKey.AltRight, EngineKey.AltRight),
        (SilkKey.SuperRight, EngineKey.SuperRight),
        (SilkKey.Menu, EngineKey.Menu),
    ];

    private static readonly (SilkMouseButton Silk, EngineMouseButton Engine)[] ButtonMappings =
    [
        (SilkMouseButton.Left, EngineMouseButton.Left),
        (SilkMouseButton.Right, EngineMouseButton.Right),
        (SilkMouseButton.Middle, EngineMouseButton.Middle),
        (SilkMouseButton.Button4, EngineMouseButton.Button4),
        (SilkMouseButton.Button5, EngineMouseButton.Button5),
        (SilkMouseButton.Button6, EngineMouseButton.Button6),
        (SilkMouseButton.Button7, EngineMouseButton.Button7),
        (SilkMouseButton.Button8, EngineMouseButton.Button8),
    ];

    private static readonly Dictionary<EngineKey, SilkKey> KeyLookup =
        KeyMappings.ToDictionary(mapping => mapping.Engine, mapping => mapping.Silk);

    private static readonly Dictionary<EngineMouseButton, SilkMouseButton> ButtonLookup =
        ButtonMappings.ToDictionary(mapping => mapping.Engine, mapping => mapping.Silk);

    private readonly IWindow _window;
    private readonly IInputContext _input;
    private readonly List<IKeyboard> _keyboards = new();
    private readonly List<IMouse> _mice = new();

    private Vector2 _scrollDelta;
    private bool _isFocused = true;
    private bool _disposed;

    private SilkInputSource(IWindow window, IInputContext input)
    {
        _window = window;
        _input = input;
    }

    internal static SilkInputSource Create(IWindow window)
    {
        IInputContext input;
        try
        {
            input = window.CreateInput();
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException("Failed to create a Silk.NET input context for the window.", exception);
        }

        var source = new SilkInputSource(window, input);

        try
        {
            foreach (var keyboard in input.Keyboards)
            {
                source.AttachKeyboard(keyboard);
            }

            foreach (var mouse in input.Mice)
            {
                source.AttachMouse(mouse);
            }

            input.ConnectionChanged += source.HandleConnectionChanged;
            window.FocusChanged += source.HandleFocusChanged;
            return source;
        }
        catch
        {
            input.ConnectionChanged -= source.HandleConnectionChanged;
            window.FocusChanged -= source.HandleFocusChanged;
            input.Dispose();
            throw;
        }
    }

    public bool IsKeyDown(EngineKey key)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_isFocused || !KeyLookup.TryGetValue(key, out var silkKey))
        {
            return false;
        }

        foreach (var keyboard in _keyboards)
        {
            if (keyboard.IsConnected && keyboard.IsKeyPressed(silkKey))
            {
                return true;
            }
        }

        return false;
    }

    public bool IsMouseButtonDown(EngineMouseButton button)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_isFocused || !ButtonLookup.TryGetValue(button, out var silkButton))
        {
            return false;
        }

        foreach (var mouse in _mice)
        {
            if (mouse.IsConnected && mouse.IsButtonPressed(silkButton))
            {
                return true;
            }
        }

        return false;
    }

    public Vector2 MousePosition
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            foreach (var mouse in _mice)
            {
                if (mouse.IsConnected)
                {
                    return mouse.Position;
                }
            }

            return Vector2.Zero;
        }
    }

    public Vector2 ScrollDelta
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _scrollDelta;
        }
    }

    public void ResetFrameState()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _scrollDelta = Vector2.Zero;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _window.FocusChanged -= HandleFocusChanged;
        _input.ConnectionChanged -= HandleConnectionChanged;

        foreach (var mouse in _mice)
        {
            mouse.Scroll -= HandleScroll;
        }

        _mice.Clear();
        _keyboards.Clear();
        _scrollDelta = Vector2.Zero;

        _input.Dispose();
    }

    private void AttachKeyboard(IKeyboard keyboard)
    {
        if (!_keyboards.Contains(keyboard))
        {
            _keyboards.Add(keyboard);
        }
    }

    private void AttachMouse(IMouse mouse)
    {
        if (_mice.Contains(mouse))
        {
            return;
        }

        _mice.Add(mouse);
        mouse.Scroll += HandleScroll;
    }

    private void DetachMouse(IMouse mouse)
    {
        if (_mice.Remove(mouse))
        {
            mouse.Scroll -= HandleScroll;
        }
    }

    private void HandleConnectionChanged(IInputDevice device, bool connected)
    {
        if (device is IKeyboard keyboard)
        {
            if (connected)
            {
                AttachKeyboard(keyboard);
            }
            else
            {
                _keyboards.Remove(keyboard);
            }
        }
        else if (device is IMouse mouse)
        {
            if (connected)
            {
                AttachMouse(mouse);
            }
            else
            {
                DetachMouse(mouse);
            }
        }
    }

    private void HandleScroll(IMouse mouse, ScrollWheel wheel)
    {
        if (_disposed || !_isFocused)
        {
            return;
        }

        _scrollDelta += new Vector2(wheel.X, wheel.Y);
    }

    private void HandleFocusChanged(bool focused)
    {
        if (_disposed)
        {
            return;
        }

        _isFocused = focused;

        if (!focused)
        {
            // Clear held state implicitly via _isFocused gating and drop pending wheel input.
            _scrollDelta = Vector2.Zero;
        }
    }
}
