using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

internal sealed class ItemSpec
{
	public string Id { get; set; } = "";
	public string Art { get; set; } = "";
	public string Category { get; set; } = "";
	public float Weight { get; set; }
	public int Value { get; set; }
	public int Recognition { get; set; }
	public float SlotRotation { get; set; }
	public bool Usable { get; set; }
	public bool UsableWithLMB { get; set; }
	public bool UsableOnLimb { get; set; }
	public bool DestroyAtZeroCondition { get; set; }
	public bool Combineable { get; set; }
	public bool ScaleWeightWithCondition { get; set; }
	public bool OnlyHoldInHands { get; set; }
	public bool Secret { get; set; }
	public bool AutoAttack { get; set; }
	public string Tags { get; set; } = "";
	public float LootWeight { get; set; }
	public float DecayMinutes { get; set; }
	public int Decay { get; set; }
	public float Capacity { get; set; }
	public string Mask { get; set; } = "";
	public string InitialLiquid { get; set; } = "";
	public bool AutoFill { get; set; }
	public string WornSprite { get; set; } = "";
	public float OffsetX { get; set; }
	public float OffsetY { get; set; }
	public Dictionary<string, string> LimbArt { get; set; } = [];
	public Dictionary<string, float> Qualities { get; set; } = [];
	public Power? Battery { get; set; }
	public Storage? Container { get; set; }
	public Clothing? Wearable { get; set; }

	internal ModItemDefinition Build(Func<string, string> text, bool showBelt)
	{
		var key = Catalog.Key("item", Id);
		return new ModItemDefinition
		{
			Id = Id,
			TemplateId = "bandage",
			SpawnComponents = Id switch
			{
				"antigravcoil" or "rechargebelt" or "mindrebootdevice" or "largegravbag" =>
					[typeof(PoweredEquipment).AssemblyQualifiedName!],
				"makeshiftbow" or "metalbow" or "titaniumbow" => [typeof(BowString).AssemblyQualifiedName!],
				"arrow" or "plasticarrow" => [typeof(ArrowFlight).AssemblyQualifiedName!],
				_ => []
			},
			DisplayName = text(key),
			Description = text(key + "dsc"),
			Category = Category,
			LiquidCapacity = Capacity,
			VesselActions = VesselActions.For(Id),
			InitialLiquidId = InitialLiquid,
			InitialLiquidAmount = InitialLiquid.Length > 0 ? Capacity : 0,
			AutoFill = AutoFill,
			Weight = Weight,
			Value = Value,
			RecognitionMinimum = Recognition,
			SlotRotation = SlotRotation,
			Usable = Usable,
			UsableWithLmb = UsableWithLMB,
			UsableOnLimb = UsableOnLimb,
			DestroyAtZeroCondition = DestroyAtZeroCondition,
			Combineable = Combineable,
			ScaleWeightWithCondition = ScaleWeightWithCondition,
			OnlyHoldInHands = OnlyHoldInHands,
			Secret = Secret,
			ReportsWear = Id == SurgeryActions.Kit || BowProfile.For(Id).Damage > 0,
			AutoAttack = AutoAttack,
			Tags = Tags,
			// Fixed source pools draw by entry count. Both source weights are exact
			// tenths, so the relative frequency remains 5:2 without extra rolls.
			SpawnFrequency = (int)Math.Round(LootWeight * 10),
			DropSources = LootWeight > 0 ? ModItemDropSource.Corpse | ModItemDropSource.AllTraders : ModItemDropSource.None,
			DecayMinutes = DecayMinutes,
			DecayConditions = (ModItemDecayCondition)Decay & ModItemDecayCondition.All,
			Visual = new ModItemVisual
			{
				BaseSpritePath = Catalog.WorldSprite(Art),
				LiquidMaskPath = Mask.Length == 0 ? "" : Catalog.WorldSprite(Mask),
				WornSpritePath = WornSprite.Length == 0 ? "" : Catalog.WorldSprite(WornSprite),
				WornSpriteOffsetX = OffsetX,
				WornSpriteOffsetY = OffsetY,
				MultiWornSprites = [.. LimbArt.Select(pair => new ModItemLimbWornSprite
				{
					LimbName = pair.Key,
					SpritePath = Catalog.WorldSprite(pair.Value)
				})]
			},
			Qualities = Catalog.Qualities(Qualities),
			Battery = Battery?.Build(),
			UsesFuel = Id is "rechargebelt" or "portablegrill",
			ChargesBatteries = Id == "rechargebelt",
			Container = Container?.Build(Id == "rechargebelt" ? showBelt : null),
			Wearable = Wearable?.Build()
		};
	}

	internal sealed class Power
	{
		public string Preset { get; set; } = "";
		public float Charge { get; set; }
		public bool Inserted { get; set; }

		internal ModItemBattery Build() => new()
		{
			Preset = Enum.Parse<ModBatteryPreset>(Preset),
			StartCharge = Charge,
			SpawnWithBattery = Inserted
		};
	}

	internal sealed class Storage
	{
		public float Capacity { get; set; }
		public float Limit { get; set; }
		public float Reduction { get; set; }
		public bool Visible { get; set; }
		public List<string> Tags { get; set; } = [];

		internal ModItemContainer Build(bool? show) => new()
		{
			Capacity = Capacity,
			MaxWeightPerItem = Limit,
			EncumbranceReduction = Reduction,
			ItemsVisible = show ?? Visible,
			TagRestriction = Tags
		};
	}

	internal sealed class Clothing
	{
		public string Limb { get; set; } = "";
		public string Slot { get; set; } = "";
		public bool Hold { get; set; }
		public int Offset { get; set; }
		public float Armor { get; set; }
		public float Isolation { get; set; }
		public float Loss { get; set; }

		internal ModItemWearable Build() => new()
		{
			Limb = Limb,
			SlotId = Slot,
			CanBeHeld = Hold,
			VisualOffset = Offset,
			Armor = Armor,
			Isolation = Isolation,
			HitDurabilityLossMultiplier = Loss
		};
	}
}
