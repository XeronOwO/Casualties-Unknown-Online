using System;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>
/// Converts the native enemy health value to the replicated domain. Native
/// overkill can leave a finite negative value during its death transition;
/// the shared state represents that as zero. Non-finite values remain invalid
/// so the kernel's validation still exposes corrupted state.
/// </summary>
internal static class EnemyNativeHealth
{
	// Restoring or displaying a present roster row is an absolute write. The
	// public health setter runs CheckDamage, including death and loot effects.
	internal static void ApplyPresent(BuildingEntity entity, float health) => Native.Health(entity) = health;

	private static class Native
	{
		internal static readonly AccessTools.FieldRef<BuildingEntity, float> Health =
			AccessTools.FieldRefAccess<BuildingEntity, float>("_health");
	}

	internal static float ToSynchronizedValue(float value) =>
		float.IsNaN(value) || float.IsInfinity(value) ? value : Math.Max(0f, value);
}
