using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

internal static class EnemyTargetingPatches
{
	[HarmonyPatch(typeof(SpiderHandler), "Update")]
	internal static class SpiderHandlerTargetPatch
	{
		// A streamed player has a position but no physical contact. Give the native presence check,
		// retreat and chase the same optional point, leaving timing, randomness and sight checks intact.
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
		{
			var code = instructions.ToList();
			var query = AccessTools.Method(typeof(Physics2D), nameof(Physics2D.OverlapCircle), [typeof(Vector2), typeof(float), typeof(int)]);
			var exists = AccessTools.Method(typeof(Object), "op_Implicit", [typeof(Object)]);
			var transform = AccessTools.PropertyGetter(typeof(Component), nameof(Component.transform));
			var position = AccessTools.PropertyGetter(typeof(Transform), nameof(Transform.position));
			var site = code.FindIndex(op => op.Calls(query));
			if (site < 0 || site + 3 >= code.Count || code.Count(op => op.Calls(query)) != 1
				|| !code[site + 1].IsStloc() || !code[site + 2].IsLdloc() || !code[site + 3].Calls(exists))
			{
				throw new InvalidOperationException("The native enemy target query changed.");
			}

			var load = code[site + 2];
			var target = generator.DeclareLocal(typeof(Vector3?));
			var reads = 0;
			for (var i = site + 4; i + 2 < code.Count; i++)
			{
				if (code[i].opcode != load.opcode || !Equals(code[i].operand, load.operand))
				{
					continue;
				}

				if (!code[i + 1].Calls(transform) || !code[i + 2].Calls(position))
				{
					throw new InvalidOperationException("Unexpected use of the native enemy target.");
				}

				Replace(code[i], OpCodes.Ldloca, target);
				Replace(code[i + 1], OpCodes.Call, AccessTools.PropertyGetter(typeof(Vector3?), "Value"));
				Replace(code[i + 2], OpCodes.Nop, null);
				reads++;
			}

			if (reads != 2)
			{
				throw new InvalidOperationException("Expected both retreat and chase to read the native enemy target.");
			}

			code[site].operand = AccessTools.Method(typeof(SpiderHandlerTargetPatch), nameof(FindTarget));
			Replace(code[site + 1], OpCodes.Stloc, target);
			Replace(load, OpCodes.Ldloca, target);
			Replace(code[site + 3], OpCodes.Call, AccessTools.PropertyGetter(typeof(Vector3?), "HasValue"));

			// Only this Update call means the native chase cleared its sight test. Contact music stays local.
			var music = AccessTools.Method(typeof(SpiderHandler), nameof(SpiderHandler.PlayThreatMusic));
			Replace(code.Single(op => op.Calls(music)), OpCodes.Call, AccessTools.Method(typeof(SpiderHandlerTargetPatch), nameof(ChaseVisible)));
			return code;
		}

		private static void ChaseVisible(SpiderHandler spider)
		{
			if (PatchBridge.Impl is { IsSessionActive: true, IsHostMode: true } && PatchBridge.EnemyCombat is { } combat)
			{
				combat.OnSpiderChase(spider);
				return;
			}

			spider.PlayThreatMusic();
		}

		private static void Replace(CodeInstruction instruction, OpCode operation, object? operand)
		{
			instruction.opcode = operation;
			instruction.operand = operand;
		}

		private static Vector3? FindTarget(Vector2 origin, float radius, int mask)
		{
			var hit = Physics2D.OverlapCircle(origin, radius, mask);
			Vector3? native = hit != null ? hit.transform.position : null;
			return PatchBridge.Impl is { IsSessionActive: true, IsHostMode: true } && PatchBridge.EnemyCombat is { } combat
				? combat.ResolveSpiderTarget(origin, radius, native) : native;
		}
	}

	[HarmonyPatch(typeof(CrystalEnemy), "get_body")]
	internal static class CrystalEnemyBodyPatch
	{
		private static void Postfix(CrystalEnemy __instance, ref Body __result) =>
			PatchBridge.EnemyCombat?.OnCrystalEnemyBodyResolved(__instance, ref __result);
	}

	[HarmonyPatch(typeof(CrystalEnemy), "Lunge")]
	internal static class CrystalEnemyLungePatch
	{
		private static void Prefix(CrystalEnemy __instance, out object? __state) =>
			__state = PatchBridge.EnemyCombat?.OnCrystalLungeBegin(__instance);

		private static void Postfix(object? __state) =>
			PatchBridge.EnemyCombat?.OnCrystalLungeEnd(__state);
	}
}
