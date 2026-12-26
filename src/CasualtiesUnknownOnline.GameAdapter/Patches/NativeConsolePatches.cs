using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

internal static class NativeConsolePatches
{
	// Keep the fixed native table intact for solo play and alias collision checks.
	// The native editor looks up rows, Tab and a completed word separately.
	[HarmonyPatch(typeof(ConsoleScript), nameof(ConsoleScript.Search))]
	internal static class Suggestions
	{
		private static void Postfix(List<Command> __result)
		{
			if (PatchBridge.Impl is { IsSessionActive: true })
			{
				__result.RemoveAll(static command => NativeConsoleInput.IsRetiredCommand(command.name));
			}
		}
	}

	[HarmonyPatch(typeof(ConsoleScript), nameof(ConsoleScript.SearchFirst))]
	internal static class Complete
	{
		private static void Postfix(string input, ref Command? __result)
		{
			if (__result != null && PatchBridge.Impl is { IsSessionActive: true }
				&& NativeConsoleInput.IsRetiredCommand(__result.name))
			{
				var matches = ConsoleScript.Search(input);
				__result = matches.Count > 0 ? matches[0] : null;
			}
		}
	}

	[HarmonyPatch(typeof(ConsoleScript), nameof(ConsoleScript.HandleDescriptionText))]
	internal static class Description
	{
		private static bool Prefix(ConsoleScript __instance, string[] args)
		{
			if (args.Length <= 1 || PatchBridge.Impl is not { IsSessionActive: true }
				|| !NativeConsoleInput.IsRetiredCommand(args[0]))
			{
				return true;
			}

			__instance.descriptionText.text = "";
			return false;
		}
	}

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

	// CheckForCheats raises Alert, which otherwise opens the editor and submits a synthetic log command.
	[HarmonyPatch(typeof(ConsoleScript), nameof(ConsoleScript.Alert))]
	internal static class Alert
	{
		private static bool Prefix()
		{
			if (CallContext.Current != CallContext.Origin.NativeGameplayCommand || PatchBridge.ConsoleInput is not { } input)
			{
				return true;
			}

			input.ShowAchievementWarning();
			return false;
		}
	}

	[HarmonyPatch(typeof(ConsoleScript), "LogToConsole")]
	internal static class Output
	{
		private static bool Prefix(ref string text)
		{
			if (CallContext.Current == CallContext.Origin.NativeGameplayCommand)
			{
				return false;
			}

			if (CallContext.Current == CallContext.Origin.NativeConsoleUtility && !string.IsNullOrWhiteSpace(text))
			{
				text = PatchBridge.ConsoleInput?.FormatNativeReply(text) ?? text;
			}

			return true;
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

			if (ConsoleScript.SearchExact(args[0]) is { } native
				&& (!native.custom || IsConfiguredNativeAlias(__instance, native))
				&& input.ShouldRunNativeLocalCommand(args[0], native.custom))
			{
				return true;
			}

			input.RouteConsoleCommand(__instance, args, addToLog);
			return false;
		}

		// Scope only the utility delegate. The native catch block emits failures after this scope
		// has unwound, and nested CUO replies enter their own mirror scope.
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var invoke = AccessTools.Method(typeof(Command.Action), nameof(Command.Action.Invoke));
			var calls = 0;
			foreach (var instruction in instructions)
			{
				if (instruction.Calls(invoke))
				{
					instruction.opcode = OpCodes.Call;
					instruction.operand = AccessTools.Method(typeof(Execute), nameof(InvokeUtility));
					calls++;
				}

				yield return instruction;
			}

			if (calls != 1)
			{
				throw new InvalidOperationException("Expected a single native console action dispatch.");
			}
		}

		private static void InvokeUtility(Command.Action action, string[] args)
		{
			if (PatchBridge.Impl is not { IsSessionActive: true })
			{
				action(args);
				return;
			}

			using var scope = CallContext.Enter(CallContext.Origin.NativeConsoleUtility);
			action(args);
		}

		private static bool IsConfiguredNativeAlias(ConsoleScript instance, Command? command)
		{
			if (command is not { custom: true } || instance.settings?.customCommands is not { } customCommands)
			{
				return false;
			}

			foreach (var definition in customCommands)
			{
				var separator = definition.IndexOf(' ');
				var name = separator < 0 ? definition : definition[..separator];
				if (name.Equals(command.name, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}

			return false;
		}
	}
}
