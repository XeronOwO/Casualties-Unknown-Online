using System;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Runtime.GameAdapter;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>
/// One row of <c>world-entities.json</c> (§3.4). The kernel's world-entity
/// fact table holds five kinds of fact (trap consumption, building-entity
/// health, opened lockable entities, trap state machines and native structure
/// placements), so its save file is
/// a typed row list rather than one opaque blob: §6's salvage is per entry, and
/// a row that cannot be materialized is skipped by itself.
/// </summary>
public sealed class SaveWorldEntityRow
{
	/// <summary>The row kind: a world-entity state fact or a native structure placement.</summary>
	public string Kind { get; init; } = string.Empty;

	public WireTrapConsumption? TrapConsumption { get; init; }

	public WireBuildingEntityHealth? BuildingHealth { get; init; }

	public WireOpenedEntity? OpenedEntity { get; init; }

	public WireTrapState? TrapState { get; init; }

	public WirePlacedNativeStructure? PlacedNativeStructure { get; init; }

	public static SaveWorldEntityRow OfConsumption(TrapConsumptionFact fact) =>
		new() { Kind = TrapConsumptionKind, TrapConsumption = KernelDomainWireMapper.ToWireTrapConsumption(fact) };

	public static SaveWorldEntityRow OfBuildingHealth(BuildingEntityHealthFact fact) =>
		new() { Kind = BuildingHealthKind, BuildingHealth = KernelDomainWireMapper.ToWireBuildingEntityHealth(fact) };

	public static SaveWorldEntityRow OfOpenedEntity(OpenedEntityFact fact) =>
		new() { Kind = OpenedEntityKind, OpenedEntity = KernelDomainWireMapper.ToWireOpenedEntity(fact) };

	public static SaveWorldEntityRow OfTrapState(TrapStateFact fact) =>
		new() { Kind = TrapStateKind, TrapState = KernelDomainWireMapper.ToWireTrapStateFact(fact) };

	public static SaveWorldEntityRow OfPlacedNativeStructure(PlacedNativeStructureFact fact) =>
		new() { Kind = PlacedNativeStructureKind, PlacedNativeStructure = KernelDomainWireMapper.ToWirePlacedNativeStructure(fact) };

	internal TrapConsumptionFact ReadConsumption()
	{
		var fact = KernelDomainWireMapper.FromWireTrapConsumption(TrapConsumption!);
		return EntityEventProfiles.ValidConsumption(fact)
			? fact : throw new InvalidOperationException("Invalid one-shot mechanism consumption.");
	}

	internal TrapStateFact ReadTrapState()
	{
		var fact = KernelDomainWireMapper.FromWireTrapStateFact(TrapState!);
		return (fact.Position.CreationSequence == 0 || IsPlacedStructureAddress(fact.Position)) && EntityEventProfiles.ValidState(fact)
			? fact : throw new InvalidOperationException("Invalid generated mechanism state.");
	}

	internal OpenedEntityFact ReadOpenedEntity()
	{
		var fact = KernelDomainWireMapper.FromWireOpenedEntity(OpenedEntity!);
		return fact.Position.IsBuildingAddress()
			&& (fact.Position.Placement is not null || IsPlacedStructureAddress(fact.Position))
			? fact : throw new InvalidOperationException("Invalid generated openable identity.");
	}

	internal PlacedNativeStructureFact ReadPlacedNativeStructure()
	{
		var fact = KernelDomainWireMapper.FromWirePlacedNativeStructure(PlacedNativeStructure!);
		return !string.IsNullOrWhiteSpace(fact.StructureId) && fact.StructureId.Length <= 128 && fact.CreatorSteamId != 0
			? fact : throw new InvalidOperationException("Invalid native-structure placement.");
	}

	/// <summary>The row's identity for the damage report: the fact's position, or its kind when it has no position.</summary>
	public string Describe() => Kind switch
	{
		TrapConsumptionKind => $"trap-consumption at {Position(TrapConsumption?.Position)}",
		BuildingHealthKind => $"building-health at {Position(BuildingHealth?.Position)}",
		OpenedEntityKind => $"opened-entity at {Position(OpenedEntity?.Position)}",
		TrapStateKind => $"trap-state at {Position(TrapState?.Position)}",
		PlacedNativeStructureKind => $"native-structure {PlacedNativeStructure?.StructureId} at ({PlacedNativeStructure?.OriginX},{PlacedNativeStructure?.OriginY})",
		_ => $"<{Kind}>",
	};

	private static string Position(WireEntityPosition? position) =>
		position is null ? "<no position>" : $"({position.X},{position.Y})";

	public const string TrapConsumptionKind = "trap-consumption";
	public const string BuildingHealthKind = "building-health";
	public const string OpenedEntityKind = "opened-entity";
	public const string TrapStateKind = "trap-state";
	public const string PlacedNativeStructureKind = "placed-native-structure";

	internal static bool IsPlacedStructureAddress(EntityPosition position) =>
		position.CreationSequence != 0 && NativeStructureReplayAddressCodec.IsAddress(position.PrefabId);
}
