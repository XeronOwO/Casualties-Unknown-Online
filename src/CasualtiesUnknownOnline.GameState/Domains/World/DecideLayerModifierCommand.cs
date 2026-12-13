namespace CasualtiesUnknownOnline.GameState.Domains.World;

public sealed record DecideLayerModifierCommand(OperationId OperationId, ActorId Actor, RunEpoch RunEpoch,
	int LayerIndex, LayerModifierDraw Draw) : GameCommand(OperationId, Actor, RunEpoch, AuthorityKind.HostOnly, []);
