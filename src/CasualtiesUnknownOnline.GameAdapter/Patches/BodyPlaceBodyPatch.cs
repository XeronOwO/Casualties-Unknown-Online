using CasualtiesUnknownOnline.GameAdapter.WorldGen;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

[HarmonyPatch(typeof(Body), nameof(Body.PlaceBody))]
internal static class BodyPlaceBodyPatch
{
	private static void Postfix(Body __instance) => GeneratedTrapHeight.NotePlacedBody(__instance, __instance.transform.position.y);
}
