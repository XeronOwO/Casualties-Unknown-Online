namespace CasualtiesUnknownOnline.GameState.Domains.Players;

/// <summary>Host-local: finish a confirmed connection replacement after moving its inventory.</summary>
public sealed record RebindPlayerCommand(
	OperationId OperationId,
	ActorId Actor,
	RunEpoch RunEpoch,
	AuthorityKind Authority,
	ulong PreviousSteamId,
	ulong SteamId) : GameCommand(OperationId, Actor, RunEpoch, Authority, []);
