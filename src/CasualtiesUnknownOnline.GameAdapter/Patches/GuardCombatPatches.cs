using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.Character;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Only the host advances the guard's AI, reload, attack and death drop logic.</summary>
[HarmonyPatch(typeof(GuardScript), "Update")]
internal static class GuardCombatPatches
{
	private static (Vector2 Position, Vector2 Velocity, bool CanFire)? _aim;

	private static bool Prefix(GuardScript __instance, out (bool Swing, float? Threat) __state)
	{
		__state = (__instance.doingMelee, null);
		if (PatchBridge.Impl is not { IsSessionActive: true } session)
		{
			return true;
		}

		if (!session.IsHostMode || PlayerCamera.main == null || PlayerCamera.main.body == null)
		{
			return false;
		}
		if (__instance.GetComponent<BuildingEntity>().health <= 0f)
		{
			return true;
		}
		_aim = PatchBridge.EnemyCombat?.ResolveGuardAim(__instance);
		if (_aim.HasValue && !GuardPresentation.InEarshot(__instance))
		{
			__state.Threat = PlayerCamera.main.threatMusicTime;
		}
		return _aim.HasValue;
	}

	private static void Postfix(GuardScript __instance, (bool Swing, float? Threat) __state)
	{
		if (_aim.HasValue && !__state.Swing && __instance.doingMelee)
		{
			PatchBridge.EnemyCombat?.OnGuardAction(__instance, null);
		}
	}

	private static void Finalizer((bool Swing, float? Threat) __state)
	{
		_aim = null;
		if (__state.Threat is { } previous && PlayerCamera.main != null)
		{
			PlayerCamera.main.threatMusicTime = previous;
		}
	}

	// The player may be outside the host camera and have no active render clone.
	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		var code = instructions.ToList();
		var body = AccessTools.PropertyGetter(typeof(GuardScript), "body");
		CeilingTurretPatches.ReplaceChain(code, 6, AccessTools.Method(typeof(GuardCombatPatches), nameof(Position)), body,
			AccessTools.PropertyGetter(typeof(Component), nameof(Component.transform)),
			AccessTools.PropertyGetter(typeof(Transform), nameof(Transform.position)));
		CeilingTurretPatches.ReplaceChain(code, 1, AccessTools.Method(typeof(GuardCombatPatches), nameof(VelocityX)), body,
			AccessTools.Field(typeof(Body), nameof(Body.lastTimeStepVelocity)), AccessTools.Field(typeof(Vector2), nameof(Vector2.x)));
		CeilingTurretPatches.ReplaceChain(code, 2, AccessTools.Method(typeof(GuardCombatPatches), nameof(Conscious)), body,
			AccessTools.PropertyGetter(typeof(Body), nameof(Body.conscious)));
		return code;
	}

	private static Vector3 Position(GuardScript guard) => _aim is { } aim ? (Vector3)aim.Position : PlayerCamera.main.body.transform.position;
	private static float VelocityX(GuardScript guard) => _aim?.Velocity.x ?? PlayerCamera.main.body.lastTimeStepVelocity.x;
	private static bool Conscious(GuardScript guard) => _aim?.CanFire ?? PlayerCamera.main.body.conscious;
}
