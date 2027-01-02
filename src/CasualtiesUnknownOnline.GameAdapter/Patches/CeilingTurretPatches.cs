using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Runs the native tracking and shot once on the host and replays only local contact on guests.</summary>
internal static class CeilingTurretPatches
{
	private static Action<CeilingTurret>? _track;
	private static (Vector2 Position, Vector2 Velocity, bool CanFire)? _hostAim;

	private static bool Guest => PatchBridge.Impl is { IsSessionActive: true, IsHostMode: false };
	private static bool Host => PatchBridge.Impl is { IsSessionActive: true, IsHostMode: true };
	private static bool IsReplay => CallContext.IsWithin(CallContext.Origin.HostShotReplay);

	[HarmonyPatch(typeof(CeilingTurret), "Update")]
	internal static class UpdatePatch
	{
		private static void Postfix(CeilingTurret __instance)
		{
			if (PatchBridge.Impl is not { IsSessionActive: true, IsHostMode: true, IsWaitingForReady: false }
				|| !WorldReady() || PatchBridge.CeilingTurret?.ResolveCeilingTurretAim(__instance) is not { } aim)
			{
				return;
			}

			// Unity calls the render callback once per camera and omits it offscreen.
			// Run its native tracking from Update so every in-world target gets the same clock.
			var camera = PlayerCamera.main;
			var previousThreat = camera.threatMusicTime;
			var nearby = !NoClipFlight.Active && IsNearBody(__instance.transform.position);
			var previousAim = _hostAim;
			_hostAim = aim;
			try
			{
				(_track ??= AccessTools.MethodDelegate<Action<CeilingTurret>>(
					AccessTools.Method(typeof(CeilingTurret), "OnWillRenderObject")))(__instance);
			}
			finally
			{
				_hostAim = previousAim;
				if (!nearby)
				{
					camera.threatMusicTime = previousThreat;
				}
			}
		}
	}

	[HarmonyPatch(typeof(CeilingTurret), "OnWillRenderObject")]
	internal static class RenderPatch
	{
		private static bool Prefix() => WorldReady() && (Host ? _hostAim.HasValue : !NoClipFlight.Active);

		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var code = instructions.ToList();
			var body = AccessTools.PropertyGetter(typeof(CeilingTurret), "body");
			ReplaceChain(code, 3, AccessTools.Method(typeof(CeilingTurretPatches), nameof(AimPosition)), body,
				AccessTools.PropertyGetter(typeof(Component), nameof(Component.transform)),
				AccessTools.PropertyGetter(typeof(Transform), nameof(Transform.position)));
			ReplaceChain(code, 1, AccessTools.Method(typeof(CeilingTurretPatches), nameof(AimVelocity)), body,
				AccessTools.Field(typeof(Body), nameof(Body.rb)),
				AccessTools.PropertyGetter(typeof(Rigidbody2D), nameof(Rigidbody2D.velocity)));
			ReplaceChain(code, 1, AccessTools.Method(typeof(CeilingTurretPatches), nameof(AimCanFire)), body, AccessTools.PropertyGetter(typeof(Body), nameof(Body.conscious)));
			ReplaceCall(code, AccessTools.Method(typeof(Physics2D), nameof(Physics2D.LinecastAll),
				[typeof(Vector2), typeof(Vector2), typeof(int)]), nameof(ReadSight));
			ReplaceCall(code, AccessTools.Method(typeof(Sound), nameof(Sound.Play),
				[typeof(string), typeof(Vector2), typeof(bool), typeof(bool), typeof(Transform), typeof(float), typeof(float), typeof(bool), typeof(bool)]),
				nameof(PlayShotSound));
			ReplaceCall(code, AccessTools.Method(typeof(TurretScript), nameof(TurretScript.Shoot)), nameof(Fire));
			return code;
		}
	}

	[HarmonyPatch(typeof(TurretScript), nameof(TurretScript.Shoot))]
	internal static class ShootPatch
	{
		private static void Prefix(FireInfo info, out IDisposable? __state)
		{
			__state = null;
			GunFirePatch.Pellet(info);
			if (Host && !IsReplay && info.ignoreTrans != null && info.ignoreTrans.TryGetComponent<GuardScript>(out var guard))
			{
				PatchBridge.EnemyCombat?.OnGuardAction(guard, info);
				__state = CallContext.Enter(CallContext.Origin.WorldGunshot);
				return;
			}
			if (PatchBridge.Impl?.IsSessionActive == true && !IsReplay && info.ignoreTrans != null
				&& (info.ignoreTrans.TryGetComponent<GunmineScript>(out _) || info.ignoreTrans.TryGetComponent<TurretScript>(out _)))
			{
				__state = CallContext.Enter(CallContext.Origin.WorldGunshot);
			}
		}

		private static void Finalizer(IDisposable? __state) => __state?.Dispose();

		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var code = instructions.ToList();
			ReplaceCall(code, AccessTools.PropertySetter(typeof(BuildingEntity), nameof(BuildingEntity.health)), nameof(SetBuildingHealth));
			ReplaceCall(code, AccessTools.Method(typeof(WorldGeneration), nameof(WorldGeneration.DamageBlock),
				[typeof(Vector2), typeof(float), typeof(bool), typeof(bool)]), nameof(DamageTerrain));
			ReplaceCall(code, AccessTools.Method(typeof(Rigidbody2D), nameof(Rigidbody2D.AddForceAtPosition),
				[typeof(Vector2), typeof(Vector2), typeof(ForceMode2D)]), nameof(ApplyImpulse));
			ReplaceCall(code, AccessTools.Method(typeof(GameObject), nameof(GameObject.SendMessage),
				[typeof(string), typeof(object), typeof(SendMessageOptions)]), nameof(ReportAnimalHit));
			ReplaceCall(code, AccessTools.Method(typeof(WorldGeneration), nameof(WorldGeneration.CreateDamageNumber),
				[typeof(Vector2), typeof(int)]), nameof(ShowWorldDamage), count: 3);
			ReplaceCall(code, AccessTools.Method(typeof(EndLabScript), nameof(EndLabScript.BeginEscapeSequence)), nameof(BeginEscapeSequence));
			ReplaceCall(code, AccessTools.Method(typeof(List<Body>), nameof(List<Body>.Contains)), nameof(SkipBody));
			return code;
		}
	}

	private static bool WorldReady() => WorldGeneration.world != null && !WorldGeneration.world.generatingWorld
		&& PlayerCamera.main != null && PlayerCamera.main.body != null;

	private static bool IsNearBody(Vector2 point) =>
		((Vector2)PlayerCamera.main.body.transform.position - point).sqrMagnitude
			<= CeilingTurretTargeting.InterestRadius * CeilingTurretTargeting.InterestRadius;

	private static Vector3 AimPosition(CeilingTurret turret) => _hostAim is { } aim
		? (Vector3)aim.Position : PlayerCamera.main.body.transform.position;
	private static Vector2 AimVelocity(CeilingTurret turret) => _hostAim?.Velocity ?? PlayerCamera.main.body.rb.velocity;
	private static bool AimCanFire(CeilingTurret turret) => _hostAim?.CanFire ?? PlayerCamera.main.body.conscious;

	private static RaycastHit2D[] ReadSight(Vector2 start, Vector2 end, int mask) => _hostAim.HasValue
		? [] : Physics2D.LinecastAll(start, end, mask);

	private static AudioSource? PlayShotSound(string clip, Vector2 position, bool twoDimensional, bool pitchShift,
		Transform follow, float volume, float pitch, bool noReverb, bool ignoreMixer) =>
		Guest ? null : Host ? TrapStateActions.PlayTurretCue(clip, position, volume)
			: Sound.Play(clip, position, twoDimensional, pitchShift, follow, volume, pitch, noReverb, ignoreMixer);

	private static void Fire(FireInfo shot)
	{
		if (Guest)
		{
			return;
		}

		if (!Host)
		{
			TurretScript.Shoot(shot);
			return;
		}

		// Deliver the ray ahead of the block/building changes it may cause,
		// while the receiving body still has the cover the shot encountered.
		PatchBridge.CeilingTurret?.BroadcastCeilingTurretShot(shot);
		using var scope = CallContext.Enter(CallContext.Origin.WorldGunshot);
		TurretScript.Shoot(shot);
	}

	internal static CeilingTurretShotMsg DescribeShot(FireInfo shot)
	{
		var pivot = (Vector2)shot.ignoreTrans.position;
		return new CeilingTurretShotMsg
		{
			Muzzle = new(shot.pos.x, shot.pos.y),
			Direction = new(shot.dir.x, shot.dir.y),
			TurretPosition = new(pivot.x, pivot.y),
			Source = RuntimeEntityCreation.TryReadOnEntityOf(shot.ignoreTrans, out var key) ? key.ToKeyMsg() : null,
		};
	}

	internal static void Replay(CeilingTurretShotMsg msg)
	{
		if (!Guest || !WorldReady())
		{
			return;
		}

		var muzzle = new Vector2(msg.Muzzle.X, msg.Muzzle.Y);
		var direction = new Vector2(msg.Direction.X, msg.Direction.Y);
		var body = PlayerCamera.main.body;
		const float range = TurretReplayTimeline.RayLength;
		if (!(((Vector2)body.transform.position - muzzle).sqrMagnitude <= range * range)
			|| !(direction.sqrMagnitude is >= 0.99f and <= 1.01f))
		{
			return;
		}

		TrapStateActions.PlayTurretCue("rifleshot", muzzle);
		using var scope = CallContext.Enter(CallContext.Origin.HostShotReplay);
		TurretScript.Shoot(new FireInfo { pos = muzzle, dir = direction, ignoreTrans = FindSource(msg) });
	}

	private static Transform? FindSource(CeilingTurretShotMsg shot)
	{
		if (shot.Source is { } source)
		{
			return RuntimeEntityCreation.Find(RuntimeEntityKey.FromKeyMsg(source))?.transform;
		}

		var pivot = new Vector2(shot.TurretPosition.X, shot.TurretPosition.Y);
		foreach (var turret in Object.FindObjectsOfType<CeilingTurret>())
		{
			if ((Vector2)turret.transform.position == pivot)
			{
				return turret.transform;
			}
		}

		return null;
	}

	private static void SetBuildingHealth(BuildingEntity building, float health)
	{
		if (IsReplay)
		{
			return;
		}

		var before = building.health;
		building.health = health;
		if ((GunFirePatch.PlayerShot || CallContext.IsWithin(CallContext.Origin.WorldGunshot)) && before > building.health)
		{
			PatchBridge.Impl?.OnBuildingEntityDamaged(building, before - building.health, playHitSound: false);
		}
	}

	private static void DamageTerrain(WorldGeneration world, Vector2 position, float damage, bool hitSound, bool bonusMetal)
	{
		if (!IsReplay)
		{
			world.DamageBlock(position, damage, hitSound, bonusMetal);
		}
	}

	private static void ReportAnimalHit(GameObject animal, string message, object damage, SendMessageOptions options)
	{
		if (!IsReplay)
		{
			animal.SendMessage(message, damage, options);
		}
	}

	private static void ApplyImpulse(Rigidbody2D body, Vector2 force, Vector2 position, ForceMode2D mode)
	{
		if (!IsReplay || body.GetComponentInParent<Body>() == PlayerCamera.main.body
			|| (body.TryGetComponent<Limb>(out var limb) && limb.body == PlayerCamera.main.body))
		{
			body.AddForceAtPosition(force, position, mode);
		}
	}

	private static void ShowWorldDamage(Vector2 position, int damage)
	{
		if (!IsReplay)
		{
			WorldGeneration.CreateDamageNumber(position, damage);
		}
	}

	private static void BeginEscapeSequence(EndLabScript scene)
	{
		if (!IsReplay)
		{
			scene.BeginEscapeSequence();
		}
	}

	private static bool SkipBody(List<Body> hit, Body body) =>
		NoClipFlight.Owns(body) || (IsReplay && body != PlayerCamera.main.body) || hit.Contains(body);

	private static void ReplaceCall(List<CodeInstruction> code, MethodInfo original, string replacement, int count = 1)
	{
		var calls = code.Where(instruction => instruction.Calls(original)).ToArray();
		if (calls.Length != count)
		{
			throw new InvalidOperationException($"Unexpected ceiling turret call count for {original.Name}: {calls.Length}.");
		}

		foreach (var call in calls)
		{
			Redirect(call, replacement);
		}
	}

	internal static void ReplaceChain(List<CodeInstruction> code, int expected, MethodInfo replacement, params MemberInfo[] chain)
	{
		var matches = 0;
		for (var i = 0; i + chain.Length <= code.Count; i++)
		{
			if (!chain.Select((member, offset) => member.Equals(code[i + offset].operand)).All(equal => equal))
			{
				continue;
			}

			code[i].opcode = OpCodes.Call;
			code[i].operand = replacement;
			for (var offset = 1; offset < chain.Length; offset++)
			{
				code[i + offset].opcode = OpCodes.Nop;
				code[i + offset].operand = null;
			}

			matches++;
		}

		if (matches != expected)
		{
			throw new InvalidOperationException($"Unexpected native aim lookup for {replacement}: {matches}.");
		}
	}

	private static void Redirect(CodeInstruction call, string replacement)
	{
		call.opcode = OpCodes.Call;
		call.operand = AccessTools.Method(typeof(CeilingTurretPatches), replacement);
	}
}
