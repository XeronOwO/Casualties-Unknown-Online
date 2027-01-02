using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Entities;
using CasualtiesUnknownOnline.GameState.Domains.Fluids;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Protocol.Wire;
using System;

namespace CasualtiesUnknownOnline.Application.Kernel;

/// <summary>
/// Pure wire mappings for non-item kernel domains. Kept separate from
/// the item/wire mapper so that mapper stays under the
/// architecture line gate.
/// </summary>
public static class KernelDomainWireMapper
{
	public static WireRunState ToWireRun(RunState run) =>
		new()
		{
			RunId = run.RunId,
			WorldSeed = run.Seed.Number,
			GenerationSeason = run.Seed.Season,
			GeneratorVersion = run.Seed.Version,
			RandomState = run.RandomState,
			BiomeOverride = run.BiomeOverride,
			BiomeDepth = run.BiomeDepth,
			TotalTraveled = run.TotalTraveled,
			LoadedRun = run.LoadedRun,
			LayerIndex = run.LayerIndex,
			RunSettings = [.. (run.RunSettings ?? []).Select(ToWireRunSetting)],
			LootRarityMultiplier = run.LootRarityMultiplier,
			TrapRarityMultiplier = run.TrapRarityMultiplier,
			Ending = (byte)run.Ending,
			EndlessLoops = run.EndlessLoops,
			IsMercRun = run.IsMercRun,
			ModifierIndex = run.Modifier?.Index,
			PreserveDryLiquids = run.Modifier?.PreserveDryLiquids ?? false,
			ModifierInitializationState = run.Modifier?.InitializationState,
			MercenaryActivator = run.MercenaryActivator,
			MercenaryEndingPlayers = [.. run.MercenaryEndingPlayers],
			SkySample = run.SkySample,
			ModifierChanges = [.. run.ModifierChanges.Select(c => new WireLayerModifierChange
			{
				Index = c.Index,
				Enabled = c.Enabled,
				Revision = c.Revision,
				Seed = c.Seed,
				Width = c.Water?.Width ?? 0,
				Height = c.Water?.Height ?? 0,
				AddedWater = c.Water?.Added,
			})],
		};

	public static RunState FromWireRun(WireRunState run) =>
		new(
			run.RunId,
			run.RandomState,
			(byte)run.BiomeOverride,
			(byte)run.BiomeDepth,
			run.TotalTraveled,
			run.LoadedRun,
			run.RunSettings.Count == 0 ? null : [.. run.RunSettings.Select(FromWireRunSetting)],
			run.LayerIndex,
			// A sender that predates the field means the game's own starting
			// multiplier, which is exactly the value it generated with.
			run.LootRarityMultiplier ?? RunRarityMultipliers.Neutral,
			run.TrapRarityMultiplier ?? RunRarityMultipliers.Neutral,
			// A sender that predates the ending sends 0, which is RunEnding.None —
			// the same state the run row would carry before an ending resolved.
			(RunEnding)run.Ending,
			run.EndlessLoops,
			run.IsMercRun,
			(run.ModifierIndex, run.ModifierInitializationState) switch
			{
				(null, null) when !run.PreserveDryLiquids => null,
				(int index, byte[] state) when !run.PreserveDryLiquids || index == LayerModifierDraw.Dry =>
					new LayerModifierDraw(index, state) { PreserveDryLiquids = run.PreserveDryLiquids },
				_ => throw new InvalidOperationException("Incomplete layer modifier draw"),
			},
			run.MercenaryActivator)
		{
			Seed = new WorldSeed(run.WorldSeed, run.GenerationSeason, run.GeneratorVersion),
			MercenaryEndingPlayers = [.. run.MercenaryEndingPlayers],
			SkySample = run.SkySample,
			ModifierChanges = [.. run.ModifierChanges.Select(c => new LayerModifierChange(c.Index, c.Enabled, c.Revision, c.Seed,
				c.AddedWater is null ? null : new LayerFlood(c.Width, c.Height, c.AddedWater)))],
		};

	private static WireRunSetting ToWireRunSetting(RunSetting setting) =>
		new()
		{
			Key = setting.Key,
			Kind = (int)setting.Kind,
			IntValue = setting.IntValue,
			FloatValue = setting.FloatValue,
			BoolValue = setting.BoolValue,
			StringValue = setting.StringValue,
		};

	private static RunSetting FromWireRunSetting(WireRunSetting setting) =>
		new(
			setting.Key,
			(RunSettingKind)setting.Kind,
			setting.IntValue,
			setting.FloatValue,
			setting.BoolValue,
			setting.StringValue);

	public static WireEntityPosition ToWireEntityPosition(EntityPosition position) =>
		new()
		{
			X = position.X,
			Y = position.Y,
			CreatorId = position.CreatorId,
			CreationSequence = position.CreationSequence,
			Placement = position.Placement is { } placement ? new WireVector2 { X = placement.X, Y = placement.Y } : null,
			PrefabId = position.PrefabId,
		};

	public static EntityPosition FromWireEntityPosition(WireEntityPosition position) =>
		new(position.X, position.Y)
		{
			CreatorId = position.CreatorId,
			CreationSequence = position.CreationSequence,
			Placement = position.Placement is { } placement ? (placement.X, placement.Y) : null,
			PrefabId = position.PrefabId,
		};

	public static WireWorldEntityState ToWireWorldEntityState(WorldEntityState? state) =>
		new()
		{
			Consumptions = [.. (state?.Consumptions ?? []).Select(ToWireTrapConsumption)],
			BuildingHealth = [.. (state?.BuildingHealth ?? []).Select(ToWireBuildingEntityHealth)],
			OpenedEntities = [.. (state?.OpenedEntities ?? []).Select(ToWireOpenedEntity)],
			TrapStates = [.. (state?.TrapStates ?? []).Select(ToWireTrapStateFact)],
			PlacedNativeStructures = [.. (state?.PlacedNativeStructures ?? []).Select(ToWirePlacedNativeStructure)],
		};

	public static WorldEntityState FromWireWorldEntityState(WireWorldEntityState? state) =>
		state is null
			? WorldEntityState.Empty
			: new WorldEntityState(
				[.. state.Consumptions.Select(FromWireTrapConsumption)],
				[.. state.BuildingHealth.Select(FromWireBuildingEntityHealth)],
				[.. state.OpenedEntities.Select(FromWireOpenedEntity)],
				[.. state.TrapStates.Select(FromWireTrapStateFact)])
			{
				PlacedNativeStructures = [.. state.PlacedNativeStructures.Select(FromWirePlacedNativeStructure)],
			};

	// The fact mappings are public because the save layer writes the same world-
	// entity facts as typed rows (§3.4) — one mapping shared with the wire path
	// keeps a restored world identical to a late-joiner checkpoint.

	public static WireTrapConsumption ToWireTrapConsumption(TrapConsumptionFact fact) =>
		new()
		{
			Position = ToWireEntityPosition(fact.Position),
			Kind = fact.Kind,
			Extra = fact.Extra,
			TriggeredAtMs = fact.TriggeredAtMs,
			Exchange = ToWireExchange(fact.Exchange),
		};

	public static WirePlacedNativeStructure ToWirePlacedNativeStructure(PlacedNativeStructureFact fact) =>
		new()
		{
			StructureId = fact.StructureId,
			OriginX = fact.OriginX,
			OriginY = fact.OriginY,
			CreatorSteamId = fact.CreatorSteamId,
		};

	public static PlacedNativeStructureFact FromWirePlacedNativeStructure(WirePlacedNativeStructure fact) =>
		new(fact.StructureId, fact.OriginX, fact.OriginY, fact.CreatorSteamId);

	public static WireEvent ToWirePlacedNativeStructureEvent(PlacedNativeStructureEvent structure) =>
		new()
		{
			Kind = WireEventKind.PlacedNativeStructure,
			PlacedNativeStructure = ToWirePlacedNativeStructure(structure.Structure),
		};

	public static PlacedNativeStructureEvent FromWirePlacedNativeStructureEvent(WireEvent @event) =>
		new(FromWirePlacedNativeStructure(@event.PlacedNativeStructure
			?? throw new InvalidOperationException("PlacedNativeStructure event lacks placement data")));

	public static TrapConsumptionFact FromWireTrapConsumption(WireTrapConsumption fact) =>
		new(FromWireEntityPosition(fact.Position), fact.Kind, fact.Extra, fact.TriggeredAtMs) { Exchange = FromWireExchange(fact.Exchange) };

	internal static WireCrystalExchange? ToWireExchange(CrystalExchange? swap) => swap is null ? null : new()
	{
		Other = ToWireEntityPosition(swap.Other),
		X = swap.X,
		Y = swap.Y,
		Angle = swap.Angle,
		OtherX = swap.OtherX,
		OtherY = swap.OtherY,
		OtherAngle = swap.OtherAngle,
	};

	internal static CrystalExchange? FromWireExchange(WireCrystalExchange? swap) => swap is null ? null : new(
		FromWireEntityPosition(swap.Other ?? throw new InvalidOperationException("Missing crystal exchange target.")),
		swap.X, swap.Y, swap.Angle, swap.OtherX, swap.OtherY, swap.OtherAngle);

	public static WireBuildingEntityHealth ToWireBuildingEntityHealth(BuildingEntityHealthFact fact) =>
		new()
		{
			Position = ToWireEntityPosition(fact.Position),
			Health = fact.Health,
		};

	public static BuildingEntityHealthFact FromWireBuildingEntityHealth(WireBuildingEntityHealth fact) =>
		new(FromWireEntityPosition(fact.Position), fact.Health);

	public static WireOpenedEntity ToWireOpenedEntity(OpenedEntityFact fact) =>
		new() { Position = ToWireEntityPosition(fact.Position) };

	public static OpenedEntityFact FromWireOpenedEntity(WireOpenedEntity fact) =>
		new(FromWireEntityPosition(fact.Position));

	public static WireTrapState ToWireTrapStateFact(TrapStateFact fact) =>
		new()
		{
			Position = ToWireEntityPosition(fact.Position),
			Kind = fact.Kind,
			Phase = (int)fact.Phase,
			Extra = fact.Extra,
			TransitionedAtMs = fact.TransitionedAtMs,
			PaidAmount = fact.PaidAmount,
		};

	public static TrapStateFact FromWireTrapStateFact(WireTrapState fact) =>
		new(FromWireEntityPosition(fact.Position), fact.Kind, (TrapPhase)fact.Phase, fact.Extra, fact.TransitionedAtMs)
		{ PaidAmount = ReadPaidAmount(fact.PaidAmount) };

	private static float ReadPaidAmount(float amount) => amount >= 0f && !float.IsInfinity(amount)
		? amount : throw new InvalidOperationException("Invalid trap payment.");

	public static WirePlayerState ToWirePlayerState(PlayerState state) =>
		new()
		{
			SteamId = state.SteamId,
			Alive = state.Alive,
			Conscious = state.Conscious,
			CarrierOfSteamId = state.CarrierOfSteamId ?? 0,
			CarriedBySteamId = state.CarriedBySteamId ?? 0,
			Limbs = [.. (state.Limbs ?? []).Select(ToWirePlayerLimbState)],
			Body = state.Body is null ? null : ToWirePlayerBodyTerminalState(state.Body),
			Skills = state.Skills is null ? null : ToWirePlayerSkills(state.Skills),
			LastRebuilderTreatment = state.LastRebuilderTreatment is { } treatment ? KernelPlayerInteractionWireMapper.ToWireRebuilderUse(treatment) : null,
		};

	public static PlayerState FromWirePlayerState(WirePlayerState state) =>
		new(
			state.SteamId,
			state.Alive,
			state.Conscious,
			state.CarrierOfSteamId == 0 ? null : state.CarrierOfSteamId,
			state.CarriedBySteamId == 0 ? null : state.CarriedBySteamId,
			state.Limbs.Count == 0 ? null : [.. state.Limbs.Select(FromWirePlayerLimbState)],
			state.Body is null ? null : FromWirePlayerBodyTerminalState(state.Body),
			state.Skills is null ? null : FromWirePlayerSkills(state.Skills))
		{
			LastRebuilderTreatment = state.LastRebuilderTreatment is { } treatment ? KernelPlayerInteractionWireMapper.FromWireRebuilderUse(treatment) : null,
		};

	public static WirePlayerLimbState ToWirePlayerLimbState(PlayerLimbState limb) =>
		new()
		{
			Index = limb.Index,
			Broken = limb.Broken,
			Dismembered = limb.Dismembered,
			Dislocated = limb.Dislocated,
			Splinted = limb.Splinted,
			Infected = limb.Infected,
			BlockedBleeding = limb.BlockedBleeding,
			IsHead = limb.IsHead,
			IsVital = limb.IsVital,
		};

	public static PlayerLimbState FromWirePlayerLimbState(WirePlayerLimbState limb) =>
		new(
			limb.Index,
			limb.Broken,
			limb.Dismembered,
			limb.Dislocated,
			limb.Splinted,
			limb.Infected,
			limb.BlockedBleeding,
			limb.IsHead,
			limb.IsVital);

	public static WirePlayerBodyTerminalState ToWirePlayerBodyTerminalState(PlayerBodyTerminalState body) =>
		new()
		{
			Disfigured = body.Disfigured,
			EyeGone = body.EyeGone,
			BothEyesGone = body.BothEyesGone,
			HasPulmonaryEmbolism = body.HasPulmonaryEmbolism,
			TriedRollingLastStand = body.TriedRollingLastStand,
			SuccesfullyRolledLastStand = body.SuccesfullyRolledLastStand,
			UsedNeuralBooster = body.UsedNeuralBooster,
			FibrillationForced = body.FibrillationForced,
			MindwipeScriptPresent = body.MindwipeScriptPresent,
			MindwipeScriptActive = body.MindwipeScriptActive,
		};

	public static PlayerBodyTerminalState FromWirePlayerBodyTerminalState(WirePlayerBodyTerminalState body) =>
		new(
			body.Disfigured,
			body.EyeGone,
			body.BothEyesGone,
			body.HasPulmonaryEmbolism,
			body.TriedRollingLastStand,
			body.SuccesfullyRolledLastStand,
			body.UsedNeuralBooster,
			body.FibrillationForced,
			body.MindwipeScriptPresent,
			body.MindwipeScriptActive);

	public static WirePlayerSkills ToWirePlayerSkills(PlayerSkillsState skills) =>
		new()
		{
			Strength = skills.Strength,
			Resistance = skills.Resistance,
			Intelligence = skills.Intelligence,
			ExpStrength = skills.ExpStrength,
			ExpResistance = skills.ExpResistance,
			ExpIntelligence = skills.ExpIntelligence,
		};

	public static PlayerSkillsState FromWirePlayerSkills(WirePlayerSkills skills) =>
		new(
			skills.Strength,
			skills.Resistance,
			skills.Intelligence,
			skills.ExpStrength,
			skills.ExpResistance,
			skills.ExpIntelligence);

	public static WireEntityId ToWireEntityId(EntityId id) =>
		new()
		{
			Epoch = id.Epoch,
			Counter = id.Counter,
			Generation = id.Generation,
		};

	public static EntityId FromWireEntityId(WireEntityId id) =>
		new(id.Epoch, id.Counter, id.Generation);

	public static WireEnemyState ToWireEnemyState(EnemyState state) =>
		new()
		{
			EntityId = ToWireEntityId(state.EntityId),
			PrefabId = state.PrefabId,
			Health = state.Health,
			RuntimeSpawned = state.RuntimeSpawned,
			Stunned = state.Stunned,
		};

	public static EnemyState FromWireEnemyState(WireEnemyState state) =>
		new(
			FromWireEntityId(state.EntityId),
			state.PrefabId,
			state.Health,
			state.RuntimeSpawned,
			state.Stunned);

	public static IReadOnlyList<WireEntityId> ToWireRemovedEnemyIds(IEnumerable<EntityId> removed) =>
		[.. removed.Select(ToWireEntityId)];

	public static IReadOnlyList<EntityId> FromWireRemovedEnemyIds(IEnumerable<WireEntityId> removed) =>
		[.. removed.Select(FromWireEntityId)];

	public static WireEvent ToWireTrapStateEvent(TrapStateChangedEvent state) =>
		new()
		{
			Kind = WireEventKind.TrapStateChanged,
			EntityPosition = ToWireEntityPosition(state.Position),
			EntityKind = state.Kind,
			Extra = state.Extra,
			TriggeredAtMs = state.TransitionedAtMs,
			TrapPhase = (int)state.Phase,
			TrapPaidAmount = state.PaidAmount,
		};

	public static TrapStateChangedEvent FromWireTrapStateEvent(WireEvent @event) =>
		new(
			FromWireEntityPosition(@event.EntityPosition ?? throw new InvalidOperationException("TrapStateChanged event lacks position")),
			@event.EntityKind,
			(TrapPhase)@event.TrapPhase,
			@event.Extra,
			@event.TriggeredAtMs)
		{ PaidAmount = ReadPaidAmount(@event.TrapPaidAmount) };

	public static RecordTrapStateCommand FromWireRecordTrapStateCommand(
		WireCommand command,
		OperationId operation,
		ActorId actor,
		RunEpoch epoch,
		AuthorityKind authority) =>
		new(
			operation,
			actor,
			epoch,
			authority,
			FromWireEntityPosition(command.EntityPosition ?? throw new InvalidOperationException("RecordTrapState command lacks position")),
			command.EntityKind,
			(TrapPhase)command.TrapPhase,
			command.Extra,
			command.TriggeredAtMs);

	public static WireFluidRegionState ToWireFluidRegionState(FluidRegionState state) =>
		new()
		{
			ChunkX = state.ChunkX,
			ChunkY = state.ChunkY,
			TotalAmount = state.TotalAmount,
			MainType = state.MainType,
			UpdatedAtMs = state.UpdatedAtMs,
		};

	public static FluidRegionState FromWireFluidRegionState(WireFluidRegionState state) =>
		new(
			state.ChunkX,
			state.ChunkY,
			state.TotalAmount,
			state.MainType,
			state.UpdatedAtMs);
}
