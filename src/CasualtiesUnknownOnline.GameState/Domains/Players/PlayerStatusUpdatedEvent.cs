namespace CasualtiesUnknownOnline.GameState.Domains.Players;

/// <summary>
/// A nonzero previous ID replaces this player's old connection in the same revision.
/// </summary>
public sealed record PlayerStatusUpdatedEvent(PlayerState State, ulong PreviousSteamId = 0) : PlayerEvent;
