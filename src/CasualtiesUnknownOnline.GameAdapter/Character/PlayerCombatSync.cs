using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

internal sealed class PlayerCombatSync(
	PlayerCombat combat, IEntitySyncControl entities, RemotePlayerRenderer renderer,
	ILogger<PlayerCombatSync> log) : IPlayerCombatWorld
{
	internal bool Enabled => combat.Enabled;
	internal void BindToSession() => combat.World = this;
	internal void Unbind() => combat.World = null;

	internal readonly record struct Swing(PlayerStrike Strike, PlayerContact? Contact, Limb Hand, float Claws);

	internal Swing? Prepare(Body body, AttackInfo attack)
	{
		if (!Enabled || entities.RemotePlayers.Count == 0)
		{
			return null;
		}
		Vector2 origin = body.limbs[1].transform.position;
		var dir = ((Vector2)body.targetLookPos - origin).normalized;
		var item = attack.unarmed ? null : UseItemPatches.UseItemPatch.Current ?? body.GetItem(body.handSlot);
		var hand = body.GetAttackingLimb();
		var kind = Classify(attack, item, hand, body.clawHealth);
		var strike = new PlayerStrike(kind, origin.x, origin.y, dir.x, dir.y,
			Range(origin, dir, attack.distance), attack.damage, attack.knockBack);
		return new Swing(strike, combat.Trace(strike), hand, body.clawHealth);
	}

	internal bool Commit(Body body, AttackInfo attack, float strengthBonus, Swing swing, bool nativeHit)
	{
		var strength = 1f;
		if (attack.physicalSwing)
		{
			strength = body.slots[body.handSlot].armPowerMult * (1f + strengthBonus * 0.166f)
				* (body.handSlot == 1 ? 0.75f : 1f) * (1f + body.skills.STRFrom10 * 0.0334f);
			if (attack.unarmed && !swing.Hand.prostheticInfo.hasProsthetic)
			{
				strength *= body.clawDamageCurve.Evaluate(swing.Claws);
			}
		}

		var strike = swing.Strike with { Power = attack.damage * strength, Impulse = attack.knockBack * strength };
		var playerHit = swing.Contact is { } contact && combat.Commit(strike, contact);
		if (attack.physicalSwing)
		{
			var duration = attack.cooldown * (1f + body.overEncumberance)
				/ (body.consciousness * 0.01f * (1f + body.stimulantMultiplier * 0.66f));
			body.attackCooldown = MeleeRecovery.Committed(body.attackCooldown, duration, attack.attackCooldownMult, playerHit);
			PlayerCamera.main.lastAttackCool = body.attackCooldown;
		}
		if (playerHit && swing.Contact is { } hit)
		{
			Feedback(hit.X, hit.Y);
			if (!nativeHit && attack.unarmed)
			{
				if (swing.Hand.prostheticInfo.hasProsthetic)
				{
					swing.Hand.skinHealth -= 0.35f;
				}
				else
				{
					body.clawHealth -= 0.3f;
				}
			}
		}
		// The original use action consumes its own item or battery once,
		// including a swing that also hit scenery or an animal.
		return nativeHit || playerHit;
	}

	private static StrikeKind Classify(AttackInfo attack, Item? item, Limb hand, float claws)
	{
		if (!attack.physicalSwing)
		{
			return StrikeKind.Tool;
		}
		if (attack.unarmed)
		{
			return hand.prostheticInfo.hasProsthetic || claws <= 0f ? StrikeKind.Fist : StrikeKind.Claw;
		}
		if (item == null)
		{
			return StrikeKind.Blunt;
		}
		return item.id switch
		{
			"sledgehammer" => StrikeKind.Hammer,
			"claws" => StrikeKind.Claw,
			"machete" or "titaniummachete" or "pitchfork" or "woodpitchfork" or "sickle" or "woodsickle"
				or "crudecleaver" or "flimsyknife" or "titaniummultitool" => StrikeKind.Blade,
			_ when item.Stats.qualities?.Any(q => q.id == "cutting" && q.amount > 0) == true => StrikeKind.Blade,
			_ => StrikeKind.Blunt,
		};
	}

	internal void Fire(FireInfo shot)
	{
		var dir = shot.dir.normalized;
		var strike = new PlayerStrike(StrikeKind.Bullet, shot.pos.x, shot.pos.y, dir.x, dir.y,
			Range(shot.pos, dir, 200f), shot.animalDamage * shot.playerDamageMultiplier, shot.structureDamage);
		if (combat.Trace(strike) is { } hit && combat.Commit(strike, hit))
		{
			Feedback(hit.X, hit.Y);
		}
	}

	private static void Feedback(float x, float y) => Sound.Play("gore1", new Vector2(x, y));

	private static int Ground => LayerMask.GetMask("Ground");

	// Clip before native mining or gunfire can destroy the wall.
	private static float Range(Vector2 from, Vector2 dir, float distance)
	{
		var block = Physics2D.Raycast(from, dir, distance, Ground);
		return block ? Mathf.Max(0, block.distance - 0.03f) : distance;
	}

	public PlayerContact? Trace(ulong target, PlayerStrike strike)
	{
		if (entities.GetRemotePlayer(target) is { NoClip: true }
			|| renderer.HasLeftPlay(target) || !renderer.TryGetRemoteBody(target, out var body)
			|| body == null || !body.gameObject.activeInHierarchy || !body.alive
			|| !body.TryGetComponent<RemoteBodyDriver>(out var driver) || driver.BodyToken == 0)
		{
			return null;
		}

		PlayerContact? best = null;
		var distance = float.PositiveInfinity;
		var origin = new Vector2(strike.X, strike.Y);
		for (var i = 0; i < body.limbs.Length; i++)
		{
			var limb = body.limbs[i];
			if (limb == null || limb.dismembered || !limb.gameObject.activeInHierarchy
				|| !limb.TryGetComponent<Collider2D>(out var shape))
			{
				continue;
			}
			var trace = LimbIntersection.Trace(strike, shape);
			if (trace.Distance < distance
				&& !Physics2D.Linecast(origin, new Vector2(trace.Point.X, trace.Point.Y), Ground))
			{
				distance = trace.Distance;
				best = new PlayerContact(target, driver.BodyToken, i, trace.Point.X, trace.Point.Y);
			}
		}
		return best;
	}

	public bool Injure(PlayerStrike strike, PlayerContact contact)
	{
		var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
		if (body == null || !body.alive || !entities.LocalPlayer.OwnsBody(body.GetInstanceID(), contact.Body)
			|| (uint)contact.Limb >= body.limbs.Length)
		{
			return false;
		}
		var limb = body.limbs[contact.Limb];
		if (limb == null || limb.dismembered)
		{
			return false;
		}
		var wound = PlayerInjury.From(strike.Kind, strike.Power, limb.GetArmorReduction());
		limb.DamageWearables(wound.Wear);
		limb.skinHealth -= wound.Skin;
		limb.muscleHealth -= wound.Muscle;
		limb.bleedAmount += wound.Bleed;
		limb.pain += wound.Pain;
		body.adrenaline = Mathf.Min(100f, body.adrenaline + wound.Pain);
		if (limb.isVital || limb.isHead)
		{
			body.internalBleeding += wound.Internal;
		}
		if (limb.isHead)
		{
			body.brainHealth -= wound.Internal;
			body.consciousness -= wound.Pain * 0.6f;
		}
		if (strike.Kind == StrikeKind.Bullet)
		{
			limb.shrapnel++;
		}
		if (!limb.broken && Random.value < wound.Fracture)
		{
			limb.BreakBone();
		}
		var impulse = new Vector2(strike.Dx, strike.Dy) * Mathf.Min(16f, strike.Impulse * 0.025f);
		body.rb.velocity += impulse;
		body.lastTimeStepVelocity += impulse;
		Sound.Play("gore1", limb.transform.position);
		log.LogDebug("[PvP] Applied {Kind} to limb {Limb}, skin={Skin:F2} muscle={Muscle:F2} bleed={Bleed:F2}.",
			strike.Kind, contact.Limb, wound.Skin, wound.Muscle, wound.Bleed);
		return true;
	}
}
