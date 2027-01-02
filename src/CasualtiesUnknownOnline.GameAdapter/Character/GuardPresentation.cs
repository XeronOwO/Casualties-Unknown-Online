using System;
using System.Collections;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>Carry the guard's aim even when stationary. Only an attack announcement may start an attack.</summary>
internal static class GuardPresentation
{
	private static readonly AccessTools.FieldRef<GuardScript, int> Ammo = AccessTools.FieldRefAccess<GuardScript, int>("ammo");
	private static readonly AccessTools.FieldRef<GuardScript, int> Scale = AccessTools.FieldRefAccess<GuardScript, int>("scale");
	private static readonly AccessTools.FieldRef<GuardScript, Vector2> Reticle =
		AccessTools.FieldRefAccess<GuardScript, Vector2>("reticlePos");
	private static readonly AccessTools.FieldRef<GuardScript, bool> Dead = AccessTools.FieldRefAccess<GuardScript, bool>("didDie");
	private static readonly AccessTools.FieldRef<GuardScript, Coroutine> Swing =
		AccessTools.FieldRefAccess<GuardScript, Coroutine>("meleeCoroutine");
	private static readonly Func<GuardScript, IEnumerator> Melee =
		AccessTools.MethodDelegate<Func<GuardScript, IEnumerator>>(AccessTools.Method(typeof(GuardScript), "MeleeAttack"));

	internal static WireGuardPose? Capture(BuildingEntity entity)
	{
		if (entity.id != "guard" || !entity.TryGetComponent<GuardScript>(out var guard))
		{
			return null;
		}

		return new WireGuardPose
		{
			Ammo = Ammo(guard),
			FacingLeft = Scale(guard) < 0,
			ArmAngle = Mathf.DeltaAngle(0f, guard.arms.eulerAngles.z),
			LaserLength = guard.laserLine.transform.localScale.y,
			LaserVisible = guard.laserLine.enabled,
			Step = Array.IndexOf(guard.bodyMoveSprites, guard.myBody.sprite) + 1,
		};
	}

	internal static GuardAttackMsg Describe(GuardScript guard, FireInfo? shot)
	{
		var aim = Reticle(guard);
		return new GuardAttackMsg
		{
			FacingLeft = Scale(guard) < 0,
			Muzzle = shot == null ? null : new(shot.pos.x, shot.pos.y),
			Direction = shot == null ? null : new(shot.dir.x, shot.dir.y),
			Reticle = shot == null ? null : new(aim.x, aim.y),
		};
	}

	private static void Face(GuardScript guard, bool left)
	{
		Scale(guard) = left ? -1 : 1;
		guard.transform.localScale = new Vector3(Scale(guard), 1f, 1f);
	}

	internal static void Apply(GuardScript guard, WireGuardPose pose, float health)
	{
		if (Dead(guard) || !float.IsFinite(pose.ArmAngle) || !float.IsFinite(pose.LaserLength))
		{
			return;
		}

		Ammo(guard) = pose.Ammo;
		if (health <= 0f)
		{
			ShowDeath(guard);
			return;
		}
		if (guard.doingMelee)
		{
			return;
		}

		Face(guard, pose.FacingLeft);
		guard.arms.rotation = Quaternion.Euler(0f, 0f, pose.ArmAngle);
		guard.head.rotation = Quaternion.Euler(0f, 0f, pose.ArmAngle * 0.7f);
		guard.laserLine.transform.localScale = new Vector2(1f, pose.LaserLength);
		guard.laserDot.transform.localPosition = guard.laserLine.transform.localPosition + Vector3.right * pose.LaserLength;
		guard.laserLine.enabled = guard.laserDot.enabled = pose.LaserVisible;
		guard.armSprite.sprite = pose.LaserVisible ? guard.armsNormal : guard.armsStun;
		guard.myBody.sprite = pose.Step > 0 && pose.Step <= guard.bodyMoveSprites.Length
			? guard.bodyMoveSprites[pose.Step - 1] : guard.bodyStaySprite;
		if (guard.TryGetComponent<RemoteEnemyDriver>(out var driver))
		{
			driver.SawLivingGuard = true;
		}
	}

	// The stock death is deferred to GuardScript.Update even on a remote health write.
	// Leave its ammo-dependent pistol and the random medical roll entirely to the host.
	private static void ShowDeath(GuardScript guard)
	{
		Dead(guard) = true;
		guard.GetComponent<Collider2D>().enabled = false;
		guard.laserLine.enabled = guard.laserDot.enabled = false;
		if (Swing(guard) != null)
		{
			guard.StopCoroutine(Swing(guard));
			guard.doingMelee = false;
		}
		var witnessed = guard.TryGetComponent<RemoteEnemyDriver>(out var driver) && driver.SawLivingGuard;
		var animator = guard.transform.GetChild(0).GetComponent<Animator>();
		animator.enabled = true;
		animator.Play("GuardFall", -1, witnessed ? 0f : 1f);
		if (witnessed)
		{
			Sound.Play("bodyFall2", guard.transform.position, false, true, null, 1f, 1f, false, false);
			if (guard.hurtByPlayer)
			{
				GuardScript.anyGuardKilled = true;
			}
		}
	}

	internal static bool InEarshot(GuardScript guard)
	{
		var body = PlayerCamera.main?.body;
		return body != null && body.conscious && !NoClipFlight.Active &&
			((Vector2)(body.transform.position - guard.transform.position)).sqrMagnitude <=
				GuardScript.MAX_ACTIVE_DISTANCE * GuardScript.MAX_ACTIVE_DISTANCE;
	}

	internal static void Play(GuardScript guard, EnemyAttackKind kind, GuardAttackMsg action)
	{
		var camera = PlayerCamera.main;
		if (Dead(guard) || camera == null || camera.body == null)
		{
			return;
		}
		if (kind == EnemyAttackKind.GuardSwing)
		{
			if (!guard.doingMelee && !NoClipFlight.Active)
			{
				Face(guard, action.FacingLeft);
				var previous = camera.threatMusicTime;
				Swing(guard) = guard.StartCoroutine(Melee(guard));
				if (!InEarshot(guard))
				{
					camera.threatMusicTime = previous;
				}
			}
			return;
		}

		if (action.Muzzle is not { } muzzle || action.Direction is not { } direction || action.Reticle is not { } aim
			|| !float.IsFinite(aim.X) || !float.IsFinite(aim.Y))
		{
			return;
		}
		var origin = new Vector2(muzzle.X, muzzle.Y);
		var ray = new Vector2(direction.X, direction.Y);
		var distance = ((Vector2)camera.body.transform.position - origin).sqrMagnitude;
		if (!(distance <= 200f * 200f) || !(ray.sqrMagnitude is >= 0.99f and <= 1.01f))
		{
			return;
		}

		// The native reticle gate precedes the actual ray. A remote body cannot
		// open it on the host, so each listener checks the transmitted aim point.
		var hit = Physics2D.OverlapPoint(new Vector2(aim.X, aim.Y), LayerMask.GetMask("Limb", "Body"));
		var eligible = hit != null && Utils.GetBody(hit.gameObject, out var body) && body == camera.body;
		using var replay = CallContext.Enter(CallContext.Origin.HostShotReplay);
		TurretScript.Shoot(new FireInfo
		{
			pos = origin,
			dir = ray,
			doTinnitus = false,
			ignoreBody = !eligible,
			structureDamage = 90f,
			animalDamage = 90f,
			playerDamageMultiplier = 0.35f,
			ignoreTrans = guard.transform,
		});
		Sound.Play("pistolshot", guard.transform.position, false, true, null, 1f, 1f, false, false);
		if (InEarshot(guard))
		{
			camera.threatMusicTime = 5f;
		}
	}
}
