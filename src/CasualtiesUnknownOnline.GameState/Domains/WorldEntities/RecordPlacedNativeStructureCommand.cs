namespace CasualtiesUnknownOnline.GameState.Domains.WorldEntities;

/// <summary>Host-only command that records a successfully placed native structure.</summary>
public sealed record RecordPlacedNativeStructureCommand(
	OperationId OperationId,
	ActorId Actor,
	RunEpoch RunEpoch,
	AuthorityKind Authority,
	string StructureId,
	int OriginX,
	int OriginY) : GameCommand(OperationId, Actor, RunEpoch, Authority, []);
