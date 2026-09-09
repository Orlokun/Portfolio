namespace Orlo.Games;

/// <summary>
/// A small game hosted on the site. Implement this, register it in <see cref="GameCatalog"/>,
/// and it becomes playable at <c>/games/play/{id}</c> and embeddable in any post.
/// </summary>
/// <remarks>
/// The host drives the instance from the browser's animation frames: <see cref="Initialize"/>
/// once, then <see cref="Update"/> and <see cref="Render"/> once per frame. Keep
/// <see cref="Render"/> free of game logic — it can be skipped or repeated independently of
/// updates, so anything that changes state belongs in <see cref="Update"/>.
/// </remarks>
public interface IGame
{
    /// <summary>Called once before the first frame, and again on restart.</summary>
    void Initialize(GameContext context);

    /// <summary>Advances the simulation by <see cref="GameTime.Delta"/> seconds.</summary>
    void Update(GameTime time, InputState input);

    /// <summary>Draws the current state. Called after <see cref="Update"/>.</summary>
    void Render(Canvas2D canvas);
}

/// <summary>Surface information and shared services handed to a game at start-up.</summary>
public sealed class GameContext
{
    /// <summary>
    /// Logical surface size in CSS pixels. Both track the element, so a game that reads them
    /// every frame stays correct when the window is resized or the device rotates.
    /// </summary>
    public double Width { get; internal set; }
    public double Height { get; internal set; }

    /// <summary>Shared source of randomness, so games do not each seed their own.</summary>
    public Random Random { get; } = new();
}
