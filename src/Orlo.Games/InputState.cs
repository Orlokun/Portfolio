namespace Orlo.Games;

/// <summary>
/// A snapshot of keyboard and pointer state for one frame. The host refreshes it in place
/// before each <see cref="IGame.Update"/>, so a game may hold onto the instance.
/// </summary>
public sealed class InputState
{
    private readonly HashSet<GameKey> _down = [];
    private readonly HashSet<GameKey> _previous = [];

    /// <summary>Pointer position in canvas coordinates.</summary>
    public double PointerX { get; private set; }
    public double PointerY { get; private set; }

    /// <summary>True while any pointer button is held.</summary>
    public bool PointerDown { get; private set; }

    /// <summary>True while the key is held.</summary>
    public bool IsDown(GameKey key) => _down.Contains(key);

    /// <summary>True only on the first frame of a press, for menus and one-shot actions.</summary>
    public bool WasPressed(GameKey key) => _down.Contains(key) && !_previous.Contains(key);

    /// <summary>-1, 0 or 1 from the arrow keys or A/D.</summary>
    public int HorizontalAxis =>
        (IsDown(GameKey.Left) || IsDown(GameKey.A) ? -1 : 0) +
        (IsDown(GameKey.Right) || IsDown(GameKey.D) ? 1 : 0);

    /// <summary>-1, 0 or 1 from the arrow keys or W/S, positive downwards to match canvas axes.</summary>
    public int VerticalAxis =>
        (IsDown(GameKey.Up) || IsDown(GameKey.W) ? -1 : 0) +
        (IsDown(GameKey.Down) || IsDown(GameKey.S) ? 1 : 0);

    /// <summary>
    /// Applies the frame's packed snapshot from the browser. The layout is
    /// <c>[pointerX, pointerY, buttons, ...pressed key indexes]</c>; see
    /// <see cref="GameKeys.Codes"/> for how the indexes are assigned.
    /// </summary>
    internal void Update(double[] packed, int keysOffset)
    {
        _previous.Clear();
        foreach (var key in _down) _previous.Add(key);
        _down.Clear();

        if (packed.Length < keysOffset) return;

        PointerX = packed[keysOffset - 3];
        PointerY = packed[keysOffset - 2];
        PointerDown = packed[keysOffset - 1] != 0;

        for (var i = keysOffset; i < packed.Length; i++)
        {
            var index = (int)packed[i];
            if (index >= 0 && index < GameKeys.Codes.Length) _down.Add((GameKey)index);
        }
    }

    /// <summary>Drops all held keys, so a game does not resume mid-press after losing focus.</summary>
    internal void Clear()
    {
        _down.Clear();
        _previous.Clear();
    }
}
