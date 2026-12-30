using System.Collections.Generic;

namespace CasualtiesUnknownOnline.GameState.Domains.Players;

/// <summary>
/// Host-only command that records one cross-player consumable/wearable use
/// result in the kernel journal. The durable item ownership/state and player
/// terminal mutations already ride their respective domains; this command
/// carries the post-use item/wearable and body snapshots so the user and target
/// projections apply the exact host-authoritative result.
/// </summary>
public sealed record RecordPlayerItemUseResultCommand(
	OperationId OperationId,
	ActorId Actor,
	RunEpoch RunEpoch,
	AuthorityKind Authority,
	ulong UserSteamId,
	ulong TargetSteamId,
	ulong ItemInstanceId,
	bool ItemDestroyed,
	PlayerInteractionItem? ItemAfter,
	PlayerInteractionItem? WornItem,
	PlayerInteractionHealth? Health,
	IReadOnlyList<PlayerInteractionLimb> Limbs,
	IReadOnlyList<PlayerInteractionLiquidStack> AppliedDose,
	int LimbIndex,
	IReadOnlyList<PlayerInteractionLiquidStack> DrinkDose,
	bool TargetEatsTheItem = false,
	bool TargetRunsLimbAction = false,
	bool BecameLimbComponent = false,
	float? BloodVolumeAfterDraw = null,
	ulong BagRevision = 0,
	CommittedFleshRebuilderUse? FleshRebuilder = null,
	ulong OperatorSteamId = 0) : GameCommand(OperationId, Actor, RunEpoch, Authority, []);
