namespace CasualtiesUnknownOnline.GameState.Domains.World;

/// <summary>The host chooses which surface cutscene this run plays.</summary>
public sealed record DecideRunEndingCommand(OperationId OperationId, ActorId Actor, RunEpoch RunEpoch, RunEnding Ending)
	: GameCommand(OperationId, Actor, RunEpoch, AuthorityKind.HostOnly, []);
