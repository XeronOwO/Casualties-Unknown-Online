using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

internal static class NativeConsolePatches
{
	[HarmonyPatch(typeof(ConsoleScript), nameof(ConsoleScript.ToggleActiveState))]
	internal static class Toggle
	{
		private static void Postfix(ConsoleScript __instance)
		{
			if (PatchBridge.Impl is { IsSessionActive: true } && __instance.active)
			{
				PatchBridge.ConsoleInput?.ShowCommandHint();
			}
		}
	}

	// ExecuteCommand, key binds and repeated commands all converge here.
	[HarmonyPatch(typeof(ConsoleScript), "TryExecuteCommand")]
	internal static class Execute
	{
		private static bool Prefix(ConsoleScript __instance, string[] args, bool addToLog = true)
		{
			if (PatchBridge.Impl is not { IsSessionActive: true } || PatchBridge.ConsoleInput is not { } input
				|| args.Length == 0 || string.IsNullOrEmpty(args[0]))
			{
				return true;
			}

			input.RouteConsoleCommand(__instance, args, addToLog);
			return false;
		}
	}
}
