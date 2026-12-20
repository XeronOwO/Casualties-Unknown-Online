using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Native instant, lockpick and keypad success set health to zero synchronously.
/// Keep the exact live target for this invocation, including when the minigame closes.
/// </summary>
internal static class OpenablePatches
{
	private static List<Item>? _rolling;

	internal static void ObserveDrop(Item item) => _rolling?.Add(item);

	internal static IEnumerable<CodeInstruction> RedirectOpen(IEnumerable<CodeInstruction> instructions)
	{
		var code = instructions.ToList();
		var setter = AccessTools.PropertySetter(typeof(BuildingEntity), nameof(BuildingEntity.health));
		var write = code.Single(op => op.Calls(setter));
		write.opcode = OpCodes.Call;
		write.operand = AccessTools.Method(typeof(OpenablePatches), nameof(Open));
		return code;
	}

	private static void Open(BuildingEntity entity, float health)
	{
		if (health != 0f || entity.health < 0.5f || entity.indestructible || CallContext.IsReplayedRemoteFact
			|| PatchBridge.Impl is not { IsSessionActive: true } bridge || BuildingEntityLookup.StableAddress(entity) is not { } target)
		{
			entity.health = health;
			return;
		}

		// Awake identifies the copies. Their condition, velocity and floating flag are final
		// only after CheckDamage returns, still before any Item.Start can announce a spawn.
		var previous = _rolling;
		var drops = _rolling = [];
		try
		{
			entity.health = health;
		}
		finally
		{
			_rolling = previous;
		}
		bridge.OnBuildingEntityOpened(target, drops);
	}

	[HarmonyPatch(typeof(Openable), "OnUse")]
	internal static class OpenableOnUsePatch
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => RedirectOpen(instructions);
	}

	[HarmonyPatch(typeof(LockpingMinigame), "Update")]
	internal static class LockpingMinigamePatch
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => RedirectOpen(instructions);
	}

	[HarmonyPatch(typeof(KeypadMinigame), "Update")]
	internal static class KeypadMinigamePatch
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => RedirectOpen(instructions);
	}

	[HarmonyPatch(typeof(KeypadMinigame), nameof(KeypadMinigame.CheckCasts))]
	internal static class KeypadTonePatch
	{
		internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var play = AccessTools.Method(typeof(Sound), nameof(Sound.Play),
				[typeof(string), typeof(Vector2), typeof(bool), typeof(bool), typeof(Transform), typeof(float), typeof(float), typeof(bool), typeof(bool)]);
			var report = AccessTools.Method(typeof(KeypadTonePatch), nameof(Report));
			// Observe both native plays, including clear on an already empty display.
			foreach (var op in instructions)
			{
				yield return op;
				if (op.Calls(play))
				{
					yield return new CodeInstruction(OpCodes.Dup);
					yield return new CodeInstruction(OpCodes.Ldarg_0);
					yield return new CodeInstruction(OpCodes.Call, report);
				}
			}
		}

		private static void Report(AudioSource source, KeypadMinigame game)
		{
			if (PatchBridge.Impl is { IsSessionActive: true } bridge && source != null && source.clip != null
				&& game.toDestroy != null && Decode(source.clip.name) is { } tone)
			{
				bridge.OnTrapTriggered(EntityEventKind.KeypadPressed, game.toDestroy.transform.position, tone);
			}
		}

		internal static byte? Decode(string clip) => clip is ['b', 'e', 'e', 'p', >= '0' and <= '9']
			? (byte)(clip[4] - '0') : null;
	}
}
