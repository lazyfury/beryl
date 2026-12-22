namespace Engine.Input;

/// <summary>
/// Backend-agnostic keyboard key. Values represent physical key positions rather than
/// printable characters; text input is out of scope for Phase 3.
/// </summary>
public enum Key
{
    /// <summary>Unknown or unmapped key.</summary>
    Unknown = 0,

    /// <summary>Space bar.</summary>
    Space,

    /// <summary>Apostrophe / quote key.</summary>
    Apostrophe,

    /// <summary>Comma key.</summary>
    Comma,

    /// <summary>Minus key.</summary>
    Minus,

    /// <summary>Period key.</summary>
    Period,

    /// <summary>Slash key.</summary>
    Slash,

    /// <summary>Digit 0 (top row).</summary>
    Number0,

    /// <summary>Digit 1 (top row).</summary>
    Number1,

    /// <summary>Digit 2 (top row).</summary>
    Number2,

    /// <summary>Digit 3 (top row).</summary>
    Number3,

    /// <summary>Digit 4 (top row).</summary>
    Number4,

    /// <summary>Digit 5 (top row).</summary>
    Number5,

    /// <summary>Digit 6 (top row).</summary>
    Number6,

    /// <summary>Digit 7 (top row).</summary>
    Number7,

    /// <summary>Digit 8 (top row).</summary>
    Number8,

    /// <summary>Digit 9 (top row).</summary>
    Number9,

    /// <summary>Semicolon key.</summary>
    Semicolon,

    /// <summary>Equal key.</summary>
    Equal,

    /// <summary>Letter A.</summary>
    A,

    /// <summary>Letter B.</summary>
    B,

    /// <summary>Letter C.</summary>
    C,

    /// <summary>Letter D.</summary>
    D,

    /// <summary>Letter E.</summary>
    E,

    /// <summary>Letter F.</summary>
    F,

    /// <summary>Letter G.</summary>
    G,

    /// <summary>Letter H.</summary>
    H,

    /// <summary>Letter I.</summary>
    I,

    /// <summary>Letter J.</summary>
    J,

    /// <summary>Letter K.</summary>
    K,

    /// <summary>Letter L.</summary>
    L,

    /// <summary>Letter M.</summary>
    M,

    /// <summary>Letter N.</summary>
    N,

    /// <summary>Letter O.</summary>
    O,

    /// <summary>Letter P.</summary>
    P,

    /// <summary>Letter Q.</summary>
    Q,

    /// <summary>Letter R.</summary>
    R,

    /// <summary>Letter S.</summary>
    S,

    /// <summary>Letter T.</summary>
    T,

    /// <summary>Letter U.</summary>
    U,

    /// <summary>Letter V.</summary>
    V,

    /// <summary>Letter W.</summary>
    W,

    /// <summary>Letter X.</summary>
    X,

    /// <summary>Letter Y.</summary>
    Y,

    /// <summary>Letter Z.</summary>
    Z,

    /// <summary>Left bracket key.</summary>
    LeftBracket,

    /// <summary>Backslash key.</summary>
    Backslash,

    /// <summary>Right bracket key.</summary>
    RightBracket,

    /// <summary>Grave accent key.</summary>
    GraveAccent,

    /// <summary>Escape key.</summary>
    Escape,

    /// <summary>Enter / return key.</summary>
    Enter,

    /// <summary>Tab key.</summary>
    Tab,

    /// <summary>Backspace key.</summary>
    Backspace,

    /// <summary>Insert key.</summary>
    Insert,

    /// <summary>Delete key.</summary>
    Delete,

    /// <summary>Right arrow key.</summary>
    Right,

    /// <summary>Left arrow key.</summary>
    Left,

    /// <summary>Down arrow key.</summary>
    Down,

    /// <summary>Up arrow key.</summary>
    Up,

    /// <summary>Page Up key.</summary>
    PageUp,

    /// <summary>Page Down key.</summary>
    PageDown,

    /// <summary>Home key.</summary>
    Home,

    /// <summary>End key.</summary>
    End,

    /// <summary>Caps Lock key.</summary>
    CapsLock,

    /// <summary>Scroll Lock key.</summary>
    ScrollLock,

    /// <summary>Num Lock key.</summary>
    NumLock,

    /// <summary>Print Screen key.</summary>
    PrintScreen,

    /// <summary>Pause key.</summary>
    Pause,

    /// <summary>Function key F1.</summary>
    F1,

    /// <summary>Function key F2.</summary>
    F2,

    /// <summary>Function key F3.</summary>
    F3,

    /// <summary>Function key F4.</summary>
    F4,

    /// <summary>Function key F5.</summary>
    F5,

    /// <summary>Function key F6.</summary>
    F6,

    /// <summary>Function key F7.</summary>
    F7,

    /// <summary>Function key F8.</summary>
    F8,

    /// <summary>Function key F9.</summary>
    F9,

    /// <summary>Function key F10.</summary>
    F10,

    /// <summary>Function key F11.</summary>
    F11,

    /// <summary>Function key F12.</summary>
    F12,

    /// <summary>Keypad 0.</summary>
    Keypad0,

    /// <summary>Keypad 1.</summary>
    Keypad1,

    /// <summary>Keypad 2.</summary>
    Keypad2,

    /// <summary>Keypad 3.</summary>
    Keypad3,

    /// <summary>Keypad 4.</summary>
    Keypad4,

    /// <summary>Keypad 5.</summary>
    Keypad5,

    /// <summary>Keypad 6.</summary>
    Keypad6,

    /// <summary>Keypad 7.</summary>
    Keypad7,

    /// <summary>Keypad 8.</summary>
    Keypad8,

    /// <summary>Keypad 9.</summary>
    Keypad9,

    /// <summary>Keypad decimal point.</summary>
    KeypadDecimal,

    /// <summary>Keypad divide.</summary>
    KeypadDivide,

    /// <summary>Keypad multiply.</summary>
    KeypadMultiply,

    /// <summary>Keypad subtract.</summary>
    KeypadSubtract,

    /// <summary>Keypad add.</summary>
    KeypadAdd,

    /// <summary>Keypad enter.</summary>
    KeypadEnter,

    /// <summary>Keypad equal.</summary>
    KeypadEqual,

    /// <summary>Left Shift modifier.</summary>
    ShiftLeft,

    /// <summary>Left Control modifier.</summary>
    ControlLeft,

    /// <summary>Left Alt modifier.</summary>
    AltLeft,

    /// <summary>Left Super / Command / Windows modifier.</summary>
    SuperLeft,

    /// <summary>Right Shift modifier.</summary>
    ShiftRight,

    /// <summary>Right Control modifier.</summary>
    ControlRight,

    /// <summary>Right Alt modifier.</summary>
    AltRight,

    /// <summary>Right Super / Command / Windows modifier.</summary>
    SuperRight,

    /// <summary>Menu / context key.</summary>
    Menu,
}
