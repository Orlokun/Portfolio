namespace Orlo.Games;

/// <summary>
/// Keys a game can read. The order is significant: it doubles as the wire format between
/// JavaScript and .NET. On start-up the host sends <see cref="GameKeys.Codes"/> to the browser,
/// which then reports pressed keys as indexes into that table — so a key can be added here
/// without touching the JavaScript, and the two sides cannot drift apart.
/// </summary>
public enum GameKey
{
    None = -1,
    Left = 0,
    Right,
    Up,
    Down,
    A,
    D,
    W,
    S,
    Q,
    E,
    R,
    Z,
    X,
    C,
    P,
    Space,
    Enter,
    Escape,
    Shift,
    Control,
    Tab,
    Backspace,
    Digit1,
    Digit2,
    Digit3,
    Digit4,
}

public static class GameKeys
{
    /// <summary>
    /// DOM <c>KeyboardEvent.code</c> values, indexed by <see cref="GameKey"/>.
    /// Kept in the same order as the enum.
    /// </summary>
    public static readonly string[] Codes =
    [
        "ArrowLeft", "ArrowRight", "ArrowUp", "ArrowDown",
        "KeyA", "KeyD", "KeyW", "KeyS", "KeyQ", "KeyE", "KeyR", "KeyZ", "KeyX", "KeyC", "KeyP",
        "Space", "Enter", "Escape", "ShiftLeft", "ControlLeft", "Tab", "Backspace",
        "Digit1", "Digit2", "Digit3", "Digit4",
    ];
}
