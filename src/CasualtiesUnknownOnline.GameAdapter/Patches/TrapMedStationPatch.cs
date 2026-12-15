using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Only the entering body's owner can request the one shared treatment.</summary>
[HarmonyPatch(typeof(MedStationScript), "OnTriggerEnter2D")]
internal static class TrapMedStationPatch
{
	private static bool Prefix(MedStationScript __instance, Collider2D collision)
	{
		if (PatchBridge.Impl?.IsSessionActive != true)
		{
			return true;
		}
		if (!Traverse.Create(__instance).Field("didHeal").GetValue<bool>() && PlayerCamera.main != null && collision.TryGetComponent<Body>(out var body)
			&& body == PlayerCamera.main.body && __instance.TryGetComponent<BuildingEntity>(out var building))
		{
			PatchBridge.Impl.OnTrapTriggered(EntityEventKind.MedStationHealed, GeneratedBuildingMount.PositionOf(building), 0);
		}
		return false;
	}
}
