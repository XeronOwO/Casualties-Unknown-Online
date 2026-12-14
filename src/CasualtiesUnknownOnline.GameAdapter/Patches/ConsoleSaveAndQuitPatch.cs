using System;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// The console saves from the current layer by decrementing depth before writing a
/// single-player file. CUO stores the live depth and defers the leave to the pump.
/// </summary>
[HarmonyPatch(typeof(ConsoleScript), nameof(ConsoleScript.RegisterAllCommands))]
internal static class ConsoleSaveAndQuitPatch
{
	private static readonly Lazy<Action<ConsoleScript>> CheckForCheats = new(() =>
		AccessTools.MethodDelegate<Action<ConsoleScript>>(AccessTools.Method(typeof(ConsoleScript), "CheckForCheats")));
	private static Command? _wrapped;

	private static void Postfix(ConsoleScript __instance)
	{
		var command = ConsoleScript.SearchExact("saveandquit");
		if (command is null || ReferenceEquals(command, _wrapped))
		{
			return;
		}

		var native = command.action;
		command.action = args =>
		{
			var world = WorldGeneration.world;
			if (PatchBridge.Impl is null || PlayerCamera.main == null || world == null || world.biomeDepth >= 9)
			{
				native(args); // Keep the game's no-world and final-layer refusals.
				return;
			}

			CheckForCheats.Value(__instance);
			PlayerCamera.main.ToMainMenu();
		};
		_wrapped = command;
	}
}
