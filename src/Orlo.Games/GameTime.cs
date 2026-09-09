namespace Orlo.Games;

/// <summary>Timing for a single frame.</summary>
/// <param name="Total">Seconds since the game started.</param>
/// <param name="Delta">
/// Seconds since the previous frame, clamped by the host so a backgrounded tab does not
/// resume with one enormous step that tunnels objects through each other.
/// </param>
public readonly record struct GameTime(double Total, double Delta);
