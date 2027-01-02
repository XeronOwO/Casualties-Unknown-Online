using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Run;
using CasualtiesUnknownOnline.GameAdapter.WorldGen;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

internal static class LabStoryPatches
{
	[HarmonyPatch(typeof(EndLabScript), "Start")]
	internal static class Supplies
	{
		private static void Postfix(EndLabScript __instance)
		{
			if (PatchBridge.Impl is { IsSessionActive: true })
			{
				LayerSupplySite.PrepareInjector(__instance.injector);
			}
		}
	}

	// A faster teammate may already have collected the last injector. The
	// escape coroutine must still enable surgery for the slower player.
	[HarmonyPatch(typeof(EndLabScript), nameof(EndLabScript.EscapeCoroutine), MethodType.Enumerator)]
	internal static class Highlight
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var code = new List<CodeInstruction>(instructions);
			var injector = AccessTools.Field(typeof(EndLabScript), nameof(EndLabScript.injector));
			var forceOn = AccessTools.Field(typeof(FreshItemDrop), nameof(FreshItemDrop.forceOn));
			var read = code.FindIndex(op => op.LoadsField(injector));
			if (read < 0 || read + 4 >= code.Count || !code[read + 4].StoresField(forceOn))
			{
				throw new InvalidOperationException("Cannot locate the laboratory injector highlight.");
			}

			code[read + 1] = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Highlight), nameof(Show)));
			code.RemoveRange(read + 2, 3);
			return code;
		}

		private static void Show(WaterContainerItem injector)
		{
			if (injector != null && injector.GetComponent<FreshItemDrop>() == null)
			{
				injector.gameObject.AddComponent<FreshItemDrop>().forceOn = true;
			}
		}
	}

	[HarmonyPatch(typeof(EndLabScript), nameof(EndLabScript.BeginEscapeSequence))]
	internal static class Escape
	{
		private static bool Prefix(EndLabScript __instance) => PatchBridge.Ending?.BeforeEscape(__instance) != false;
	}

	// Keep the native dialogue and door distance. Intercept the early item release in the same coroutine.
	[HarmonyPatch(typeof(EndLabScript), nameof(EndLabScript.ScientistCutscene), MethodType.Enumerator)]
	internal static class Dialogue
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var block = AccessTools.Field(typeof(PlayerCamera), nameof(PlayerCamera.blockItemUsage));
			var store = AccessTools.Method(typeof(Dialogue), nameof(SetBlock));
			var subject = AccessTools.Method(typeof(Talker), nameof(Talker.Talk), [typeof(List<string>), typeof(Limb), typeof(bool), typeof(bool)]);
			var dialogue = instructions.MethodReplacer(subject, AccessTools.Method(typeof(TalkerPatch), nameof(TalkerPatch.PlayStoryLine)));
			foreach (var code in dialogue.MethodReplacer(AccessTools.Method(typeof(Vector2), nameof(Vector2.Distance)),
				AccessTools.Method(typeof(Dialogue), nameof(DoorDistance))))
			{
				if (code.StoresField(block))
				{
					code.opcode = OpCodes.Call;
					code.operand = store;
				}

				yield return code;
			}
		}

		private static void SetBlock(PlayerCamera camera, bool native) =>
			camera.blockItemUsage = PatchBridge.Ending?.BlockLabItemUsage(native) ?? native;

		private static float DoorDistance(Vector2 player, Vector2 door)
		{
			var distance = Vector2.Distance(player, door);
			return PatchBridge.Ending?.LabDoorDistance(distance) ?? distance;
		}
	}

	// All four lab endings open their first full-screen note before the next physics tick.
	[HarmonyPatch(typeof(ScrollableText), nameof(ScrollableText.CreateText))]
	internal static class OpeningNote
	{
		private static void Prefix(bool cover)
		{
			var scene = WorldGeneration.world;
			if (cover && scene != null && scene.biomeDepth == 11 && scene.cutsceneActive
				&& PatchBridge.Impl is { IsSessionActive: true } && PlayerCamera.main != null && PlayerCamera.main.body != null)
			{
				StoryPlayback.Freeze(scene);
			}
		}
	}

	[HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.EndSequence))]
	internal static class Receipt
	{
		private static void Postfix(int type, ref IEnumerator __result)
		{
			if (type != 0 && PatchBridge.Impl is { IsSessionActive: true } && PatchBridge.Ending is { } ending)
			{
				__result = ending.WaitForStory(type, __result);
			}
		}
	}
}
