using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.World;
using HarmonyLib;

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
}
