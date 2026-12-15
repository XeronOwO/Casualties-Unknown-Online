using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Mine pressed → MinePressed (transient one-way edge): OnCollisionEnter2D sets
/// `pressed = true` and plays the native 0.8 s press visual (MineScript.cs:44-51 —
/// mine sound + pressedSprite). Pure observation — the native method runs
/// untouched; the prefix captures the latch, the postfix detects the rise and
/// reports the event at its TRUE start, before the 0.8 s MineExploded fires.
/// Receivers set the same latch. Only the host runs the countdown.
/// </summary>
[HarmonyPatch(typeof(MineScript), "OnCollisionEnter2D")]
internal static class TrapMinePressPatch
{
	private static void Prefix(MineScript __instance, out bool __state) => __state = MineStateActions.IsPressed(__instance);

	private static void Postfix(MineScript __instance, bool __state, bool __runOriginal)
	{
		if (!__runOriginal || __state || !MineStateActions.IsPressed(__instance))
		{
			return; // not the false → true pressed transition
		}

		PatchBridge.Impl?.OnTrapTriggered(EntityEventKind.MinePressed, __instance.transform.position, 0);
	}
}
