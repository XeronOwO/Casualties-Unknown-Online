namespace CasualtiesUnknownOnline.GameState.Domains.World;

public sealed record ChangeLayerModifierCommand(OperationId OperationId, ActorId Actor, RunEpoch RunEpoch,
	int LayerIndex, LayerModifierChange Change) : GameCommand(OperationId, Actor, RunEpoch, AuthorityKind.HostOnly, []);
