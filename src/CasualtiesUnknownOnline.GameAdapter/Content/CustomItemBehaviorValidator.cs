using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.GameAdapter.Content;

/// <summary>
/// Validates the advanced behavior DTOs on a <see cref="IModItemDefinition"/>
/// before the Game Adapter accepts it. The checks only cover authored numeric
/// contracts that could produce invalid runtime state (negative capacities,
/// NaN light values, zero-shot guns); game state that is later changed by the
/// base template remains the base prefab's responsibility.
/// </summary>
internal static class CustomItemBehaviorValidator
{
	internal static bool Validate(
		string modId,
		string id,
		IModItemDefinition definition,
		ILogger log)
	{
		var valid = true;

		if (definition.Container is { } container)
		{
			valid &= ValidateContainer(modId, id, container, log);
		}

		if (definition.Battery is { } battery)
		{
			valid &= ValidateBattery(modId, id, battery, log);
		}

		if (definition.Light is { } light)
		{
			valid &= ValidateLight(modId, id, light, log);
		}

		if (definition.Tool is { } tool)
		{
			valid &= ValidateTool(modId, id, tool, log);
		}

		if (definition.Gun is { } gun)
		{
			valid &= ValidateGun(modId, id, gun, log);
		}

		if (definition.Wearable is { } wearable)
		{
			valid &= ValidateWearable(modId, id, wearable, log);
		}

		if (definition.Visual is { } visual)
		{
			valid &= ValidateVisual(modId, id, visual, log);
		}

		if (definition is IModLiquidVessel vessel
			&& (IsInvalidNonNegative(vessel.LiquidCapacity)
				|| IsInvalidNonNegative(vessel.InitialLiquidAmount)
				|| vessel.InitialLiquidAmount > vessel.LiquidCapacity
				|| (vessel.InitialLiquidAmount > 0f) != !string.IsNullOrEmpty(vessel.InitialLiquidId)
				|| (vessel.InitialLiquidAmount > 0f && !ModContentPolicy.TryReference(vessel.InitialLiquidId, out _))
				|| (vessel.AutoFill && vessel.LiquidCapacity == 0f)
				|| !ModVesselUse.IsValid(definition, vessel)))
		{
			log.LogWarning("[ItemContent] {ModId}/{Id} has invalid liquid capacity, initial contents or vessel actions.", modId, id);
			valid = false;
		}

		valid &= ValidateItemFields(modId, id, definition, log);

		return valid;
	}

	/// <summary>
	/// The flat members a definition carries beside its behaviour slices: the two
	/// authored numbers the game's own flow cannot survive, and the decay condition
	/// bits, whose vocabulary is the game's own and excludes the bit the framework
	/// owns.
	/// </summary>
	private static bool ValidateItemFields(
		string modId,
		string id,
		IModItemDefinition definition,
		ILogger log)
	{
		if (definition.RecognitionMinimum < 0)
		{
			log.LogWarning(
				"[ItemContent] {ModId}/{Id} has a negative RecognitionMinimum {Minimum} — refused.",
				modId, id, definition.RecognitionMinimum);
			return false;
		}

		if (float.IsNaN(definition.SlotRotation) || float.IsInfinity(definition.SlotRotation))
		{
			log.LogWarning(
				"[ItemContent] {ModId}/{Id} has a non-finite SlotRotation {Rotation} — refused.",
				modId, id, definition.SlotRotation);
			return false;
		}

		if (float.IsNaN(definition.JumpHeightMultiplierChange)
			|| float.IsInfinity(definition.JumpHeightMultiplierChange)
			|| definition.JumpHeightMultiplierChange <= -1f)
		{
			log.LogWarning(
				"[ItemContent] {ModId}/{Id} has invalid JumpHeightMultiplierChange {Change} — refused (the game multiplies jump height by value + 1, so the factor is zero or negative at or below -1).",
				modId, id, definition.JumpHeightMultiplierChange);
			return false;
		}

		if ((definition.DecayConditions & ~ModItemDecayCondition.All) != 0)
		{
			log.LogWarning(
				"[ItemContent] {ModId}/{Id} declares DecayConditions {Conditions} outside {Allowed} — refused (the battery bit belongs to the Battery slice, whose component the game's own decay tick drains at Item.cs:198-201).",
				modId, id, definition.DecayConditions, ModItemDecayCondition.All);
			return false;
		}

		return true;
	}

	private static bool ValidateContainer(
		string modId,
		string id,
		IModItemContainer container,
		ILogger log)
	{
		if (IsInvalidNonNegative(container.Capacity)
			|| IsInvalidNonNegative(container.MaxWeightPerItem)
			|| IsInvalidNonNegative(container.EncumbranceReduction))
		{
			log.LogWarning(
				"[ItemContent] {ModId}/{Id} has an invalid Container numeric value — refused.",
				modId, id);
			return false;
		}

		return true;
	}

	private static bool ValidateBattery(
		string modId,
		string id,
		IModItemBattery battery,
		ILogger log)
	{
		if (float.IsNaN(battery.StartCharge)
			|| float.IsInfinity(battery.StartCharge)
			|| battery.StartCharge < -1f)
		{
			log.LogWarning(
				"[ItemContent] {ModId}/{Id} has invalid Battery.StartCharge {StartCharge} — refused.",
				modId, id, battery.StartCharge);
			return false;
		}

		return true;
	}

	private static bool ValidateLight(
		string modId,
		string id,
		IModItemLight light,
		ILogger log)
	{
		if (IsInvalidNonNegative(light.Intensity)
			|| IsInvalidNonNegative(light.FalloffIntensity)
			|| IsInvalidNonNegative(light.OuterRadius)
			|| IsInvalidNonNegative(light.InnerRadius)
			|| IsInvalidNonNegative(light.OuterAngle)
			|| IsInvalidNonNegative(light.InnerAngle)
			|| IsInvalidColor(light.ColorR)
			|| IsInvalidColor(light.ColorG)
			|| IsInvalidColor(light.ColorB)
			|| IsInvalidColor(light.ColorA))
		{
			log.LogWarning(
				"[ItemContent] {ModId}/{Id} has an invalid Light numeric value — refused.",
				modId, id);
			return false;
		}

		return true;
	}

	private static bool ValidateTool(
		string modId,
		string id,
		IModItemTool tool,
		ILogger log)
	{
		if (IsInvalidNonNegative(tool.Damage)
			|| IsInvalidNonNegative(tool.StructuralDamage)
			|| IsInvalidNonNegative(tool.AttackCooldownMultiplier)
			|| IsInvalidNonNegative(tool.Distance)
			|| IsInvalidNonNegative(tool.KnockBack)
			|| IsInvalidNonNegative(tool.Cooldown)
			|| IsInvalidNonNegative(tool.StaminaUse)
			|| IsInvalidNonNegative(tool.Volume)
			|| IsInvalidNonNegative(tool.RotateAmount)
			|| IsInvalidNonNegative(tool.ConditionLossOnHit))
		{
			log.LogWarning(
				"[ItemContent] {ModId}/{Id} has an invalid Tool numeric value — refused.",
				modId, id);
			return false;
		}

		return true;
	}

	private static bool ValidateGun(
		string modId,
		string id,
		IModItemGun gun,
		ILogger log)
	{
		if (gun.MagCapacity is < 0)
		{
			log.LogWarning(
				"[ItemContent] {ModId}/{Id} has invalid Gun.MagCapacity {MagCapacity} — refused.",
				modId, id, gun.MagCapacity);
			return false;
		}

		if (gun.ShotsPerFire is < 1)
		{
			log.LogWarning(
				"[ItemContent] {ModId}/{Id} has invalid Gun.ShotsPerFire {ShotsPerFire} — refused.",
				modId, id, gun.ShotsPerFire);
			return false;
		}

		if (IsInvalidNullableNonNegative(gun.KnockBack)
			|| IsInvalidNullableNonNegative(gun.StructureDamage)
			|| IsInvalidNullableNonNegative(gun.AnimalDamage)
			|| IsInvalidNullableNonNegative(gun.Loudness)
			|| IsInvalidNullableNonNegative(gun.DesiredGasTime)
			|| IsInvalidNullableNonNegative(gun.VerticalSpread)
			|| IsInvalidNullableNonNegative(gun.ConditionLossPerShot))
		{
			log.LogWarning(
				"[ItemContent] {ModId}/{Id} has an invalid Gun numeric value — refused.",
				modId, id);
			return false;
		}

		return true;
	}

	/// <summary>
	/// The wearable slice's authored numbers. Its PLACEMENT (the limb name and the
	/// slot id) is not validated here: a declaration the game cannot place is not
	/// refused — the mapping installs no wearable flag for it and the provider
	/// reports it, because the item itself is still a valid item.
	/// </summary>
	private static bool ValidateWearable(
		string modId,
		string id,
		IModItemWearable wearable,
		ILogger log)
	{
		if (IsInvalidNonNegative(wearable.Armor)
			|| IsInvalidNonNegative(wearable.Isolation)
			|| IsInvalidNonNegative(wearable.HitDurabilityLossMultiplier))
		{
			log.LogWarning(
				"[ItemContent] {ModId}/{Id} has an invalid Wearable numeric value — refused.",
				modId, id);
			return false;
		}

		return true;
	}

	private static bool ValidateVisual(
		string modId,
		string id,
		IModItemVisual visual,
		ILogger log)
	{
		if (IsInvalidFinite(visual.WornSpriteOffsetX)
			|| IsInvalidFinite(visual.WornSpriteOffsetY))
		{
			log.LogWarning(
				"[ItemContent] {ModId}/{Id} has an invalid Visual offset value — refused.",
				modId, id);
			return false;
		}

		foreach (var multi in ModDeclarationCollections.OrEmpty(visual.MultiWornSprites))
		{
			if (multi is null
				|| IsInvalidFinite(multi.OffsetX)
				|| IsInvalidFinite(multi.OffsetY))
			{
				log.LogWarning(
					"[ItemContent] {ModId}/{Id} has an invalid MultiWornSprites entry — refused.",
					modId, id);
				return false;
			}
		}

		if (!ValidateSpriteAnimation(modId, id, "base", visual.BaseSpriteAnimation, log)
			|| !ValidateSpriteAnimation(modId, id, "worn", visual.WornSpriteAnimation, log)
			|| !ValidateSpriteAnimation(modId, id, "liquid", visual.LiquidMaskAnimation, log))
		{
			return false;
		}

		return true;
	}

	private static bool ValidateSpriteAnimation(
		string modId,
		string id,
		string kind,
		IModItemSpriteAnimation? animation,
		ILogger log)
	{
		if (animation is null)
		{
			return true;
		}

		var framePaths = ModDeclarationCollections.OrEmpty(animation.FramePaths);
		if (framePaths.Count == 0
			|| float.IsNaN(animation.FramesPerSecond)
			|| float.IsInfinity(animation.FramesPerSecond)
			|| animation.FramesPerSecond <= 0f)
		{
			log.LogWarning(
				"[ItemContent] {ModId}/{Id} has an invalid {Kind} sprite animation — refused.",
				modId, id, kind);
			return false;
		}

		var hasFrame = false;
		foreach (var path in framePaths)
		{
			if (!string.IsNullOrWhiteSpace(path))
			{
				hasFrame = true;
				break;
			}
		}

		if (!hasFrame)
		{
			log.LogWarning(
				"[ItemContent] {ModId}/{Id} has an empty {Kind} sprite animation — refused.",
				modId, id, kind);
			return false;
		}

		return true;
	}

	private static bool IsInvalidNonNegative(float value) =>
		float.IsNaN(value) || float.IsInfinity(value) || value < 0f;

	private static bool IsInvalidFinite(float value) =>
		float.IsNaN(value) || float.IsInfinity(value);

	private static bool IsInvalidNullableNonNegative(float? value) =>
		value is { } number && IsInvalidNonNegative(number);

	private static bool IsInvalidColor(float value) =>
		float.IsNaN(value) || float.IsInfinity(value) || value < 0f || value > 1f;
}
