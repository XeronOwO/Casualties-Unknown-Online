using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Both clients can observe a press. Only the host advances the native timer
/// or runs the destruction callback. Members receive the resulting event even
/// when the mine has already disappeared from their scene.
/// </summary>
internal static class TrapMineExplosionPatch
{
	private static bool Simulates => PatchBridge.Impl is not { IsSessionActive: true, IsHostMode: false };

	[HarmonyPatch(typeof(MineScript), "Update")]
	internal static class UpdatePatch
	{
		private static bool Prefix(MineScript __instance, out bool __state)
		{
			__state = MineStateActions.IsExploded(__instance);
			return Simulates;
		}

		private static void Postfix(MineScript __instance, bool __state, bool __runOriginal)
		{
			if (!__runOriginal || __state || !MineStateActions.IsExploded(__instance))
			{
				return; // not the pressed → exploded transition
			}

			PatchBridge.Impl?.OnTrapTriggered(EntityEventKind.MineExploded, __instance.transform.position, 0);
		}
	}

	[HarmonyPatch(typeof(MineScript), "OnDestroy")]
	internal static class DestroyPatch
	{
		private static bool Prefix() => Simulates;

		private static void Postfix(MineScript __instance, bool __runOriginal)
		{
			var build = __instance.build;
			if (build == null || !ChainedBlastPolicy.ShouldReport(__runOriginal, build.health, MineStateActions.IsExploded(__instance)))
			{
				return;
			}

			PatchBridge.Impl?.OnTrapTriggered(EntityEventKind.MineExploded, __instance.transform.position, 0);
		}
	}
}
