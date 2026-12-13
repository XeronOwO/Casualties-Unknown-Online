namespace CasualtiesUnknownOnline.GameState.Domains.World;

/// <summary>Only the solo adapter may attest a native use without a network inventory.</summary>
public sealed record ActivateMercenaryRunCommand(OperationId OperationId, ActorId Actor, RunEpoch RunEpoch,
	AuthorityKind Authority, int LayerIndex, ulong ScannerId) : GameCommand(OperationId, Actor, RunEpoch, Authority, []);
