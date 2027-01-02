using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Protocol.Wire;
using System;

namespace CasualtiesUnknownOnline.Application.Kernel;

/// <summary>
/// Pure conversions between player-interaction kernel result payloads and the
/// Protocol wire DTOs. Kept separate from <see cref="KernelWireMapper"/> so the
/// interaction result mapping can grow without pushing the core mapper over the
/// architecture line gate.
/// </summary>
public static class KernelPlayerInteractionWireMapper
{
	public static WirePlayerInteraction ToWire(PlayerInventoryTransferEvent e) =>
		new()
		{
			FromSteamId = e.FromSteamId,
			ToSteamId = e.ToSteamId,
			ItemIdentity = ToWireIdentity(e.Item.Identity),
			ItemData = ToWireData(e.Item.Data),
			ItemContents = [.. e.Item.Children.Select(ToWireItem)],
			TargetParentItemId = e.TargetParentItemId,
			Destination = (int)e.Destination,
			ExactDestination = e.ExactDestination,
			Returned = e.Returned,
			OccupantId = e.OccupantId,
			SuppressContainerSound = e.SuppressContainerSound,
		};

	public static WirePlayerInteraction ToWire(PlayerHealResultEvent e) =>
		new()
		{
			FromSteamId = e.HealerSteamId,
			OperatorSteamId = e.OperatorSteamId,
			ToSteamId = e.TargetSteamId,
			ItemInstanceId = e.ItemInstanceId,
			ItemDestroyed = e.ItemDestroyed,
			ItemConditionAfter = e.ItemConditionAfter,
			HealedLimbIndex = e.HealedLimbIndex,
			Health = e.Health is null ? null : ToWireHealth(e.Health),
			Limbs = [.. e.Limbs.Select(ToWireLimb)],
		};

	public static WirePlayerInteraction ToWire(PlayerItemUseResultEvent e)
	{
		var wire = new WirePlayerInteraction
		{
			FromSteamId = e.UserSteamId,
			OperatorSteamId = e.OperatorSteamId,
			ToSteamId = e.TargetSteamId,
			ItemInstanceId = e.ItemInstanceId,
			ItemDestroyed = e.ItemDestroyed,
			Health = e.Health is null ? null : ToWireHealth(e.Health),
			Limbs = [.. e.Limbs.Select(ToWireLimb)],
			AppliedDose = [.. e.AppliedDose.Select(s => new WireLiquidStack
			{
				LiquidId = s.LiquidId,
				Amount = s.Amount,
			})],
			DrinkDose = [.. e.DrinkDose.Select(s => new WireLiquidStack
			{
				LiquidId = s.LiquidId,
				Amount = s.Amount,
			})],
			LimbIndex = e.LimbIndex,
			TargetEatsTheItem = e.TargetEatsTheItem,
			TargetRunsLimbAction = e.TargetRunsLimbAction,
			BecameLimbComponent = e.BecameLimbComponent,
			BloodVolumeAfterDraw = e.BloodVolumeAfterDraw,
			FleshRebuilder = e.FleshRebuilder is { } treatment ? ToWireRebuilderUse(treatment) : null,
		};

		if (e.ItemAfter is { } after)
		{
			wire.ItemAfterIdentity = ToWireIdentity(after.Identity);
			wire.ItemAfterData = ToWireData(after.Data);
			wire.ItemAfterContents = [.. after.Children.Select(ToWireItem)];
		}

		if (e.WornItem is { } worn)
		{
			wire.WornItemIdentity = ToWireIdentity(worn.Identity);
			wire.WornItemData = ToWireData(worn.Data);
			wire.WornItemContents = [.. worn.Children.Select(ToWireItem)];
		}

		return wire;
	}

	public static PlayerInventoryTransferEvent FromWireInventoryTransfer(WirePlayerInteraction p) =>
		new(
			p.FromSteamId,
			p.ToSteamId,
			FromWireItem(p.ItemIdentity, p.ItemData, p.ItemContents) ?? throw new InvalidOperationException("inventory transfer event lacks item payload"),
			p.TargetParentItemId,
			// An undefined value reads as the pre-existing body-slot destination: the safe default every older
			// producer's zero already means, rather than a silently different rung.
			Enum.IsDefined(typeof(PlayerInventoryDestination), p.Destination)
				? (PlayerInventoryDestination)p.Destination
				: PlayerInventoryDestination.BodySlot,
			p.ExactDestination,
			p.Returned,
			p.OccupantId,
			p.SuppressContainerSound);

	public static PlayerHealResultEvent FromWireHealResult(WirePlayerInteraction p) =>
		new(
			p.FromSteamId,
			p.ToSteamId,
			p.ItemInstanceId,
			p.ItemDestroyed,
			p.ItemConditionAfter,
			p.HealedLimbIndex,
			FromWireHealth(p.Health),
			[.. p.Limbs.Select(FromWireLimb)], p.OperatorSteamId);

	public static PlayerItemUseResultEvent FromWireItemUseResult(WirePlayerInteraction p) =>
		new(
			p.FromSteamId,
			p.ToSteamId,
			p.ItemInstanceId,
			p.ItemDestroyed,
			FromWireItem(p.ItemAfterIdentity, p.ItemAfterData, p.ItemAfterContents),
			FromWireItem(p.WornItemIdentity, p.WornItemData, p.WornItemContents),
			FromWireHealth(p.Health),
			[.. p.Limbs.Select(FromWireLimb)],
			[.. p.AppliedDose.Select(s => new PlayerInteractionLiquidStack(s.LiquidId, s.Amount))],
			p.LimbIndex,
			[.. p.DrinkDose.Select(s => new PlayerInteractionLiquidStack(s.LiquidId, s.Amount))],
			p.TargetEatsTheItem,
			p.TargetRunsLimbAction,
			p.BecameLimbComponent,
			p.BloodVolumeAfterDraw,
			p.FleshRebuilder is { } treatment ? FromWireRebuilderUse(treatment) : null, p.OperatorSteamId);

	internal static WireFleshRebuilderUse ToWireRebuilderUse(CommittedFleshRebuilderUse treatment) => new()
	{
		TreatmentId = treatment.TreatmentId,
		LayerIndex = treatment.LayerIndex,
		PatientDeaths = treatment.PatientDeaths,
		Effect = (int)treatment.Effect,
		HeadIndex = treatment.HeadIndex,
		RunEpoch = treatment.RunEpoch,
	};

	internal static CommittedFleshRebuilderUse FromWireRebuilderUse(WireFleshRebuilderUse treatment) =>
		new(treatment.TreatmentId, treatment.LayerIndex, treatment.PatientDeaths, (FleshRebuilderEffect)treatment.Effect, treatment.HeadIndex, treatment.RunEpoch);

	private static WireItemIdentity ToWireIdentity(ItemIdentity identity) =>
		new()
		{
			InstanceId = identity.InstanceId,
			DefinitionId = identity.DefinitionId,
		};

	private static WireItemData ToWireData(ItemData data) =>
		new()
		{
			Condition = data.Condition,
			Favourited = data.Favourited,
			SlotIndex = data.SlotIndex,
			Label = string.IsNullOrEmpty(data.Label) ? null : data.Label,
			ColorSwatch = data.ColorSwatch,
			Liquids = [.. data.Liquids.Select(l => new WireLiquidStack { LiquidId = l.LiquidId, Amount = l.Amount })],
			Components = [.. data.Components.Select(KernelComponentWireMapper.ToWire)],
		};

	private static PlayerInteractionItem? FromWireItem(
		WireItemIdentity? identity,
		WireItemData? data,
		IReadOnlyList<WirePlayerInteractionItem>? contents)
	{
		if (identity is null || data is null)
		{
			return null;
		}

		return new PlayerInteractionItem(
			new ItemIdentity(identity.InstanceId, identity.DefinitionId),
			FromWireData(data),
			contents is null ? null : [.. contents.Select(FromWireItem)]);
	}

	private static WirePlayerInteractionItem ToWireItem(PlayerInteractionItem item) =>
		new()
		{
			Identity = ToWireIdentity(item.Identity),
			Data = ToWireData(item.Data),
			Contents = [.. item.Children.Select(ToWireItem)],
		};

	private static PlayerInteractionItem FromWireItem(WirePlayerInteractionItem item) =>
		new(
			new ItemIdentity(item.Identity.InstanceId, item.Identity.DefinitionId),
			FromWireData(item.Data),
			[.. item.Contents.Select(FromWireItem)]);

	private static ItemData FromWireData(WireItemData data) =>
		new(
			data.Condition,
			data.Favourited,
			data.SlotIndex,
			[.. data.Liquids.Select(l => new ItemLiquidStack(l.LiquidId, l.Amount))],
			[.. data.Components.Select(KernelComponentWireMapper.FromWire)],
			data.Label ?? "",
			data.ColorSwatch);

	private static WirePlayerInteractionHealth ToWireHealth(PlayerInteractionHealth health) =>
		new()
		{
			BloodVolume = health.BloodVolume,
			BloodOxygen = health.BloodOxygen,
			HeartRate = health.HeartRate,
			RespiratoryRate = health.RespiratoryRate,
			BloodPressure = health.BloodPressure,
			BloodVesselSize = health.BloodVesselSize,
			FibrillationProgress = health.FibrillationProgress,
			FibrillationForced = health.FibrillationForced,
			BloodViscosity = health.BloodViscosity,
			Adrenaline = health.Adrenaline,
			CurAdrenaline = health.CurAdrenaline,
			Hunger = health.Hunger,
			Thirst = health.Thirst,
			Stamina = health.Stamina,
			Energy = health.Energy,
			Happiness = health.Happiness,
			WeightOffset = health.WeightOffset,
			BrainHealth = health.BrainHealth,
			Consciousness = health.Consciousness,
			Alive = health.Alive,
			Conscious = health.Conscious,
			Shock = health.Shock,
			SicknessAmount = health.SicknessAmount,
			DesensitizedMult = health.DesensitizedMult,
			CorpsesSeen = health.CorpsesSeen,
			SepticShock = health.SepticShock,
			Disfigured = health.Disfigured,
			EyeGone = health.EyeGone,
			BothEyesGone = health.BothEyesGone,
			RadiationSickness = health.RadiationSickness,
			Caffeinated = health.Caffeinated,
			HearingLoss = health.HearingLoss,
			InternalBleeding = health.InternalBleeding,
			Hemothorax = health.Hemothorax,
			PainShock = health.PainShock,
			TraumaAmount = health.TraumaAmount,
			Wetness = health.Wetness,
			BadSleepAmount = health.BadSleepAmount,
			GoodSleepTime = health.GoodSleepTime,
			SnowAmount = health.SnowAmount,
			Immunity = health.Immunity,
			AntibioticImmunityTime = health.AntibioticImmunityTime,
			TriedRollingLastStand = health.TriedRollingLastStand,
			SuccesfullyRolledLastStand = health.SuccesfullyRolledLastStand,
			LastStandTime = health.LastStandTime,
			Dirtyness = health.Dirtyness,
			BrainGrowSickness = health.BrainGrowSickness,
			UsedNeuralBooster = health.UsedNeuralBooster,
			ClawHealth = health.ClawHealth,
			ClawRegrowTime = health.ClawRegrowTime,
			HasPulmonaryEmbolism = health.HasPulmonaryEmbolism,
			StrokeAmount = health.StrokeAmount,
			BloodPressureChangeFromMedicine = health.BloodPressureChangeFromMedicine,
			VenomTotal = health.VenomTotal,
			VenomCurrent = health.VenomCurrent,
			HeartRatePressureOffset = health.HeartRatePressureOffset,
			VenomFake = health.VenomFake,
			MaxSpeed = health.MaxSpeed,
			JumpSpeed = health.JumpSpeed,
			TemporarySlowdown = health.TemporarySlowdown,
			MoveForce = health.MoveForce,
			SlowdownAmount = health.SlowdownAmount,
			Temperature = health.Temperature,
			HorrifiedLevel = health.HorrifiedLevel,
			FocusedLevel = health.FocusedLevel,
			EyePanicTime = health.EyePanicTime,
			DisfiguredIndex = health.DisfiguredIndex,
			DisfiguredTimeFullSkin = health.DisfiguredTimeFullSkin,
			EyeTimeHealed = health.EyeTimeHealed,
			OpiateAmount = health.OpiateAmount,
			OpiateTolerance = health.OpiateTolerance,
			OpiateReception = health.OpiateReception,
			AntagonistAmount = health.AntagonistAmount,
			ActualOpiateReception = health.ActualOpiateReception,
			PermanentAddiction = health.PermanentAddiction,
			SleepingPillsAmount = health.SleepingPillsAmount,
			AntidepressantsAmount = health.AntidepressantsAmount,
			AntidepressantsCurrentAmount = health.AntidepressantsCurrentAmount,
			MindwipeScriptPresent = health.MindwipeScriptPresent,
			MindwipeScriptActive = health.MindwipeScriptActive,
		};

	private static PlayerInteractionHealth? FromWireHealth(WirePlayerInteractionHealth? health)
	{
		if (health is null)
		{
			return null;
		}

		return new PlayerInteractionHealth
		{
			BloodVolume = health.BloodVolume,
			BloodOxygen = health.BloodOxygen,
			HeartRate = health.HeartRate,
			RespiratoryRate = health.RespiratoryRate,
			BloodPressure = health.BloodPressure,
			BloodVesselSize = health.BloodVesselSize,
			FibrillationProgress = health.FibrillationProgress,
			FibrillationForced = health.FibrillationForced,
			BloodViscosity = health.BloodViscosity,
			Adrenaline = health.Adrenaline,
			CurAdrenaline = health.CurAdrenaline,
			Hunger = health.Hunger,
			Thirst = health.Thirst,
			Stamina = health.Stamina,
			Energy = health.Energy,
			Happiness = health.Happiness,
			WeightOffset = health.WeightOffset,
			BrainHealth = health.BrainHealth,
			Consciousness = health.Consciousness,
			Alive = health.Alive,
			Conscious = health.Conscious,
			Shock = health.Shock,
			SicknessAmount = health.SicknessAmount,
			DesensitizedMult = health.DesensitizedMult,
			CorpsesSeen = health.CorpsesSeen,
			SepticShock = health.SepticShock,
			Disfigured = health.Disfigured,
			EyeGone = health.EyeGone,
			BothEyesGone = health.BothEyesGone,
			RadiationSickness = health.RadiationSickness,
			Caffeinated = health.Caffeinated,
			HearingLoss = health.HearingLoss,
			InternalBleeding = health.InternalBleeding,
			Hemothorax = health.Hemothorax,
			PainShock = health.PainShock,
			TraumaAmount = health.TraumaAmount,
			Wetness = health.Wetness,
			BadSleepAmount = health.BadSleepAmount,
			GoodSleepTime = health.GoodSleepTime,
			SnowAmount = health.SnowAmount,
			Immunity = health.Immunity,
			AntibioticImmunityTime = health.AntibioticImmunityTime,
			TriedRollingLastStand = health.TriedRollingLastStand,
			SuccesfullyRolledLastStand = health.SuccesfullyRolledLastStand,
			LastStandTime = health.LastStandTime,
			Dirtyness = health.Dirtyness,
			BrainGrowSickness = health.BrainGrowSickness,
			UsedNeuralBooster = health.UsedNeuralBooster,
			ClawHealth = health.ClawHealth,
			ClawRegrowTime = health.ClawRegrowTime,
			HasPulmonaryEmbolism = health.HasPulmonaryEmbolism,
			StrokeAmount = health.StrokeAmount,
			BloodPressureChangeFromMedicine = health.BloodPressureChangeFromMedicine,
			VenomTotal = health.VenomTotal,
			VenomCurrent = health.VenomCurrent,
			HeartRatePressureOffset = health.HeartRatePressureOffset,
			VenomFake = health.VenomFake,
			MaxSpeed = health.MaxSpeed,
			JumpSpeed = health.JumpSpeed,
			TemporarySlowdown = health.TemporarySlowdown,
			MoveForce = health.MoveForce,
			SlowdownAmount = health.SlowdownAmount,
			Temperature = health.Temperature,
			HorrifiedLevel = health.HorrifiedLevel,
			FocusedLevel = health.FocusedLevel,
			EyePanicTime = health.EyePanicTime,
			DisfiguredIndex = health.DisfiguredIndex,
			DisfiguredTimeFullSkin = health.DisfiguredTimeFullSkin,
			EyeTimeHealed = health.EyeTimeHealed,
			OpiateAmount = health.OpiateAmount,
			OpiateTolerance = health.OpiateTolerance,
			OpiateReception = health.OpiateReception,
			AntagonistAmount = health.AntagonistAmount,
			ActualOpiateReception = health.ActualOpiateReception,
			PermanentAddiction = health.PermanentAddiction,
			SleepingPillsAmount = health.SleepingPillsAmount,
			AntidepressantsAmount = health.AntidepressantsAmount,
			AntidepressantsCurrentAmount = health.AntidepressantsCurrentAmount,
			MindwipeScriptPresent = health.MindwipeScriptPresent,
			MindwipeScriptActive = health.MindwipeScriptActive,
		};
	}

	public static WirePlayerInteractionLimb ToWireLimb(PlayerInteractionLimb limb) =>
		KernelLimbWireMapper.ToWire(limb);

	public static PlayerInteractionLimb FromWireLimb(WirePlayerInteractionLimb limb) =>
		KernelLimbWireMapper.FromWire(limb);
}
