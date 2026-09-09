namespace Orlo.Games;

/// <summary>Everything the site needs to list and launch a game without instantiating it.</summary>
/// <param name="Id">URL segment, e.g. <c>breakout</c>.</param>
/// <param name="Title">Display name.</param>
/// <param name="Description">One-line summary for the games index.</param>
/// <param name="Controls">Short control hints shown beneath the canvas.</param>
/// <param name="Create">Factory for a fresh instance; called again on restart.</param>
public sealed record GameEntry(
    string Id,
    string Title,
    string Description,
    IReadOnlyList<string> Controls,
    Func<IGame> Create);

/// <summary>
/// The registry of playable games. Adding a game means adding one entry here — the games index
/// and the <c>/games/play/{id}</c> route both read from this list.
/// </summary>
public static class GameCatalog
{
    public static IReadOnlyList<GameEntry> All { get; } =
    [
        new GameEntry(
            Id: "breakout",
            Title: "Breakout",
            Description: "A brick breaker, and the reference implementation for the game host: "
                       + "keyboard and pointer input, continuous collision, and a fixed-step simulation.",
            Controls: ["← → or A / D to move", "Mouse to steer", "Space to launch", "R to restart"],
            Create: () => new Games.BreakoutGame()),
    ];

    /// <summary>Finds a game by its URL id, or null when nothing matches.</summary>
    public static GameEntry? Find(string? id) =>
        id is null ? null : All.FirstOrDefault(g => string.Equals(g.Id, id, StringComparison.OrdinalIgnoreCase));
}
