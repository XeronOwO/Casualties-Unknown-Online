using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameState.Domains.Entities;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Extend the native proximity check and observe only its item health write.</summary>
[HarmonyPatch(typeof(SpiderHandler), "OnCollisionEnter2D")]
internal static class EnemyItemHitPatch
{
	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		var code = instructions.ToList();
		var distance = AccessTools.Method(typeof(Vector2), nameof(Vector2.Distance));
		var setter = AccessTools.PropertySetter(typeof(BuildingEntity), nameof(BuildingEntity.health));
		var query = code.FindIndex(op => op.Calls(distance));
		var writes = code.FindAll(op => op.Calls(setter));
		// The other health write is fall damage, before the native item branch.
		if (query < 0 || query + 1 >= code.Count || !code[query + 1].LoadsConstant(EnemyCombatPolicy.ItemContactRange)
			|| code.Count(op => op.Calls(distance)) != 1 || writes.Count != 2
			|| code.IndexOf(writes[0]) >= query || code.IndexOf(writes[1]) <= query)
		{
			throw new InvalidOperationException("The native enemy item contact branch changed.");
		}

		code[query].operand = AccessTools.Method(typeof(EnemyItemHitPatch), nameof(PlayerDistance));
		writes[1].opcode = OpCodes.Call;
		writes[1].operand = AccessTools.Method(typeof(EnemyItemHitPatch), nameof(ApplyItemHealth));
		return code;
	}

	private static float PlayerDistance(Vector2 origin, Vector2 local)
	{
		var distance = Vector2.Distance(origin, local);
		return PatchBridge.Impl is { IsSessionActive: true, IsHostMode: true } && PatchBridge.EnemyCombat is { } combat
			? combat.ItemContactDistance(origin, distance) : distance;
	}

	private static void ApplyItemHealth(BuildingEntity entity, float health)
	{
		var before = entity.health;
		entity.health = health;
		if (PatchBridge.Impl is { IsSessionActive: true, IsHostMode: true } bridge && before > entity.health)
		{
			bridge.OnBuildingEntityDamaged(entity, before - entity.health, playHitSound: false);
		}
	}
}
