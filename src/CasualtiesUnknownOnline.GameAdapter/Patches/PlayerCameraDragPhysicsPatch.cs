using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// The native fixed step only damps the dragged item. A lodged shaft is still selectable
/// but cannot accept velocity writes until the pickup releases its support.
/// </summary>
[HarmonyPatch(typeof(PlayerCamera), "FixedUpdate")]
internal static class PlayerCameraDragPhysicsPatch
{
	[HarmonyPrefix]
	private static bool Prefix(PlayerCamera __instance)
	{
		var item = __instance.dragItem;
		return item == null || item.rb == null || item.rb.bodyType != RigidbodyType2D.Static;
	}
}
