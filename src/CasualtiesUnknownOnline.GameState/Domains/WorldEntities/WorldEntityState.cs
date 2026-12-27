using System.Collections.Generic;
using System.Linq;

namespace CasualtiesUnknownOnline.GameState.Domains.WorldEntities;

/// <summary>
/// The authoritative world-entity fact table for traps, building entities and
/// native structure placements. It is an immutable snapshot; domain reducers
/// produce new snapshots so the kernel can swap atomically after invariant validation.
/// </summary>
public sealed record WorldEntityState(
	IReadOnlyList<TrapConsumptionFact> Consumptions,
	IReadOnlyList<BuildingEntityHealthFact> BuildingHealth,
	IReadOnlyList<OpenedEntityFact> OpenedEntities,
	IReadOnlyList<TrapStateFact> TrapStates)
{
	public static readonly WorldEntityState Empty = new([], [], [], []);
	private const int MaxTrapRowsPerTable = 65_536;
	private const int MaxOpenedEntities = 4096;
	public const int MaxPlacedNativeStructures = 4096;

	/// <summary>Structure placements that belong to this layer and must be rebuilt after Continue.</summary>
	public IReadOnlyList<PlacedNativeStructureFact> PlacedNativeStructures { get; init; } = [];

	public bool CanOpen(EntityPosition target) => target.IsBuildingAddress() && OpenedEntities.Count < MaxOpenedEntities
		&& !OpenedEntities.Any(o => o.Position == target)
		&& !BuildingHealth.Any(h => h.Position == target && h.Health <= 0f);

	public bool HasConsumption(EntityPosition position, int kind) =>
		Consumptions.Any(c => c.Position == position && c.Kind == kind);

	/// <summary>Check the same admission rules before observing irreversible native effects and again at commit.</summary>
	internal bool CanConsume(EntityPosition position, int kind) =>
		Consumptions.Count < MaxTrapRowsPerTable && !HasConsumption(position, kind);

	public bool CanTriggerOnce(EntityPosition position, int kind, TrapPhase next)
	{
		var current = TrapStates.FirstOrDefault(s => s.Position == position && s.Kind == kind);
		return CanConsume(position, kind) && (current is null ? HasStateCapacity : current.PaidAmount == 0f && Allows(current.Phase, next));
	}

	internal bool HasStateCapacity => TrapStates.Count < MaxTrapRowsPerTable;

	internal static bool Allows(TrapPhase current, TrapPhase next) =>
		current == next || (current, next) switch
		{
			(TrapPhase.Armed, TrapPhase.Warning or TrapPhase.Triggered or TrapPhase.Disabled) => true,
			(TrapPhase.Warning, TrapPhase.Triggered or TrapPhase.Disabled) => true,
			(TrapPhase.Triggered, TrapPhase.Cooldown or TrapPhase.Disabled) => true,
			(TrapPhase.Cooldown, TrapPhase.Armed or TrapPhase.Disabled) => true,
			_ => false,
		};

	public WorldEntityState WithConsumption(TrapConsumptionFact fact) =>
		this with
		{
			Consumptions = [.. Consumptions.Where(c => c.Position != fact.Position || c.Kind != fact.Kind), fact],
		};

	public WorldEntityState WithBuildingHealth(BuildingEntityHealthFact fact) =>
		OpenedEntities.Any(o => o.Position == fact.Position) ? this : this with
		{
			BuildingHealth = [.. BuildingHealth.Where(h => h.Position != fact.Position), fact],
		};

	public WorldEntityState WithOpened(OpenedEntityFact fact) =>
		OpenedEntities.Any(o => o.Position == fact.Position)
			? this
			: this with
			{
				OpenedEntities = [.. OpenedEntities, fact],
				// An open is terminal. A prior partial hit must not revive the crate during restore.
				BuildingHealth = BuildingHealth.Count == 0 ? BuildingHealth : [.. BuildingHealth.Where(h => h.Position != fact.Position)],
			};

	public WorldEntityState WithTrapState(TrapStateFact fact) =>
		this with
		{
			TrapStates = [.. TrapStates.Where(s => s.Position != fact.Position || s.Kind != fact.Kind), fact],
		};

	public bool CanRecordNativeStructure(PlacedNativeStructureFact fact) =>
		!string.IsNullOrWhiteSpace(fact.StructureId)
		&& fact.CreatorSteamId != 0
		&& (PlacedNativeStructures.Any(current => current.StructureId == fact.StructureId
			&& current.OriginX == fact.OriginX && current.OriginY == fact.OriginY)
			|| PlacedNativeStructures.Count < MaxPlacedNativeStructures);

	public WorldEntityState WithPlacedNativeStructure(PlacedNativeStructureFact fact) =>
		this with
		{
			PlacedNativeStructures =
			[
				.. PlacedNativeStructures.Where(current => current.StructureId != fact.StructureId
					|| current.OriginX != fact.OriginX || current.OriginY != fact.OriginY),
				fact,
			],
		};
}
