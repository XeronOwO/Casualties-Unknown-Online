using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Character;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Separates the native beam's shared world writes from each player's local contact.</summary>
internal static class LaserDronePatches
{
	private const float CloseRange = 10f;
	private const float ShotRange = 64f;

	private static bool Guest => PatchBridge.Impl is { IsSessionActive: true, IsHostMode: false };

	[HarmonyPatch(typeof(LaserDroneScript), nameof(LaserDroneScript.FireShot))]
	internal static class FireShotPatch
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var code = instructions.ToList();
			Replace(code, AccessTools.PropertySetter(typeof(BuildingEntity), nameof(BuildingEntity.health)), nameof(SetBuildingHealth));
			Replace(code, AccessTools.Method(typeof(WorldGeneration), nameof(WorldGeneration.DamageBlock),
				[typeof(Vector2), typeof(float), typeof(bool), typeof(bool)]), nameof(DamageTerrain));
			Replace(code, AccessTools.Method(typeof(GameObject), nameof(GameObject.SendMessage), [typeof(string), typeof(object)]), nameof(SendAnimalHit));
			Replace(code, AccessTools.Method(typeof(Rigidbody2D), nameof(Rigidbody2D.AddForceAtPosition),
				[typeof(Vector2), typeof(Vector2), typeof(ForceMode2D)]), nameof(ApplyImpulse));
			Replace(code, AccessTools.Method(typeof(WorldGeneration), nameof(WorldGeneration.CreateDamageNumber),
				[typeof(Vector2), typeof(int)]), nameof(ShowWorldDamage), count: 2);
			return code;
		}
	}

	[HarmonyPatch(typeof(LaserDroneScript), "Update")]
	internal static class UpdatePatch
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
			ReplaceBodyPosition(instructions, "Update", expected: 2);

		private static void Prefix(LaserDroneScript __instance, out (int Theme, float Time)? __state)
		{
			__state = null;
			if (__instance.open && NoClipFlight.Active && ResolveTarget(__instance) == null)
			{
				__instance.Close();
			}

			if (__instance.open && (Guest || HostReady()) && PlayerCamera.main is { } camera && camera.body != null
				&& (NoClipFlight.Active || ((Vector2)(camera.body.transform.position - __instance.transform.position)).sqrMagnitude > ShotRange * ShotRange))
			{
				__state = (camera.currentThreatTheme, camera.threatMusicTime);
			}
		}

		private static void Postfix(LaserDroneScript __instance, (int Theme, float Time)? __state)
		{
			if (__state is { } threat && PlayerCamera.main is { } camera)
			{
				camera.currentThreatTheme = threat.Theme;
				camera.threatMusicTime = threat.Time;
			}

			if (!__instance.hidden || __instance.open || !HostReady()
				|| (TargetPosition(__instance) - __instance.transform.position).sqrMagnitude >= CloseRange * CloseRange)
			{
				return;
			}

			__instance.Open();
		}
	}

	[HarmonyPatch(typeof(LaserDroneScript), "FixedUpdate")]
	internal static class FixedUpdatePatch
	{
		private static bool Prefix(LaserDroneScript __instance) =>
			!__instance.open || !NoClipFlight.Active || ResolveTarget(__instance) != null;

		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
			ReplaceBodyPosition(instructions, "FixedUpdate", expected: 1);
	}

	[HarmonyPatch(typeof(LaserDroneScript), "OnWillRenderObject")]
	internal static class RenderPatch
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
			ReplaceBodyPosition(instructions, "OnWillRenderObject", expected: 1);
	}

	private static List<CodeInstruction> ReplaceBodyPosition(IEnumerable<CodeInstruction> instructions, string method, int expected)
	{
		var code = instructions.ToList();
		var body = AccessTools.PropertyGetter(typeof(LaserDroneScript), "body");
		var transform = AccessTools.PropertyGetter(typeof(Component), nameof(Component.transform));
		var position = AccessTools.PropertyGetter(typeof(Transform), nameof(Transform.position));
		var lookups = 0;
		for (var i = 0; i + 2 < code.Count; i++)
		{
			if (!code[i].Calls(body) || !code[i + 1].Calls(transform) || !code[i + 2].Calls(position))
			{
				continue;
			}

			Redirect(code[i], nameof(TargetPosition));
			for (var j = i + 1; j <= i + 2; j++)
			{
				code[j].opcode = OpCodes.Nop;
				code[j].operand = null;
			}
			lookups++;
		}

		if (lookups != expected)
		{
			throw new InvalidOperationException($"Unexpected laser drone target lookup in {method}: {lookups}.");
		}

		return code;
	}

	private static bool HostReady() => PatchBridge.Impl is { IsHostMode: true, IsWaitingForReady: false }
		&& WorldGeneration.world != null && !WorldGeneration.world.generatingWorld
		&& PlayerCamera.main != null && PlayerCamera.main.body != null;

	// A closed drone only tests distance. Keep an absent target outside
	// both detection radii without pointing an open drone at a fake body.
	private static Vector3 TargetPosition(LaserDroneScript drone) =>
		ResolveTarget(drone) ?? drone.transform.position + Vector3.up * (ShotRange + 1f);

	private static Vector3? ResolveTarget(LaserDroneScript drone)
	{
		var local = PlayerCamera.main.body.transform.position;
		return HostReady() && PatchBridge.LaserDrone is { } port
			? port.SelectLaserDroneTarget(drone.transform.position, local, ShotRange)
			: NoClipFlight.Active ? null : local;
	}

	private static void SetBuildingHealth(BuildingEntity building, float health)
	{
		if (Guest)
		{
			return;
		}

		var before = building.health;
		building.health = health;
		if (PatchBridge.Impl is { IsHostMode: true } bridge && before > building.health)
		{
			bridge.OnBuildingEntityDamaged(building, before - building.health, playHitSound: false);
		}
	}

	private static void DamageTerrain(WorldGeneration world, Vector2 position, float damage, bool hitSound, bool bonusMetal)
	{
		if (!Guest)
		{
			world.DamageBlock(position, damage, hitSound, bonusMetal);
		}
	}

	private static void SendAnimalHit(GameObject animal, string message, object damage)
	{
		if (!Guest)
		{
			animal.SendMessage(message, damage);
		}
	}

	private static void ApplyImpulse(Rigidbody2D body, Vector2 force, Vector2 position, ForceMode2D mode)
	{
		if (!Guest || !body.TryGetComponent<BuildingEntity>(out _))
		{
			body.AddForceAtPosition(force, position, mode);
		}
	}

	private static void ShowWorldDamage(Vector2 position, int damage)
	{
		if (!Guest)
		{
			WorldGeneration.CreateDamageNumber(position, damage);
		}
	}

	private static void Replace(List<CodeInstruction> code, MethodInfo original, string replacement, int count = 1)
	{
		var calls = code.Where(instruction => instruction.Calls(original)).ToArray();
		if (calls.Length != count)
		{
			throw new InvalidOperationException($"Unexpected laser drone call count for {original.Name}: {calls.Length}.");
		}

		foreach (var call in calls)
		{
			Redirect(call, replacement);
		}
	}

	private static void Redirect(CodeInstruction instruction, string replacement)
	{
		instruction.opcode = OpCodes.Call;
		instruction.operand = AccessTools.Method(typeof(LaserDronePatches), replacement);
	}
}
