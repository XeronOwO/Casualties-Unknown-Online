using System;
using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

internal sealed class PlayerCombatSync(
	PlayerCombat combat, ISessionControl session, RemotePlayerRenderer renderer, ItemUseSync items,
	ILogger<PlayerCombatSync> log) : IPlayerCombatWorld
{
	[ThreadStatic]
	private static Action? _onContact;

	internal bool Enabled => combat.Enabled;
	internal void BindToSession() => combat.World = this;
	internal void Unbind() => combat.World = null;

	// The native use delegate consumes a contact immediately if Attack
	// succeeded. A later player-only receipt may pay the same cost once.
	internal static void Attack(Func<bool> swing, Action onHit)
	{
		var previous = _onContact;
		var paid = false;
		void Pay()
		{
			if (!paid)
			{
				paid = true;
				onHit();
			}
		}
		_onContact = Pay;
		try
		{
			if (swing())
			{
				Pay();
			}
		}
		finally
		{
			_onContact = previous;
		}
	}

	internal readonly record struct Swing(Vector2 Origin, Vector2 Direction, float Reach, Item? Item, Limb Hand, float Claws, Action? Cost);

	internal Swing? Prepare(Body body, AttackInfo attack)
	{
		if (!Enabled || !session.InWorldRemoteSteamIds().Any())
		{
			return null;
		}
		Vector2 origin = body.limbs[1].transform.position;
		var dir = ((Vector2)body.targetLookPos - origin).normalized;
		var item = attack.unarmed ? null : UseItemPatches.UseItemPatch.Current ?? body.GetItem(body.handSlot);
		return new Swing(origin, dir, Range(origin, dir, attack.distance), item, body.GetAttackingLimb(), body.clawHealth, _onContact);
	}

	internal void Commit(Body body, AttackInfo attack, float strengthBonus, Swing swing, bool nativeHit)
	{
		var kind = Classify(attack, swing);
		var strength = 1f;
		if (attack.physicalSwing)
		{
			strength = body.slots[body.handSlot].armPowerMult * (1f + strengthBonus * 0.166f)
				* (body.handSlot == 1 ? 0.75f : 1f) * (1f + body.skills.STRFrom10 * 0.0334f);
			if (attack.unarmed && !swing.Hand.prostheticInfo.hasProsthetic)
			{
				strength *= body.clawDamageCurve.Evaluate(swing.Claws);
			}
			var duration = attack.cooldown * (1f + body.overEncumberance)
				/ (body.consciousness * 0.01f * (1f + body.stimulantMultiplier * 0.66f));
			body.attackCooldown = MeleeRecovery.Committed(body.attackCooldown, duration, attack.attackCooldownMult, InArc(swing));
			PlayerCamera.main.lastAttackCool = body.attackCooldown;
		}
		var strike = new PlayerStrike(kind, swing.Origin.x, swing.Origin.y, swing.Direction.x, swing.Direction.y,
			swing.Reach, attack.damage * strength, attack.knockBack * strength);
		combat.Attack(strike, (x, y) =>
		{
			Feedback(x, y);
			if (nativeHit)
			{
				return;
			}
			var prior = swing.Item != null ? swing.Item.condition : 0f;
			if (swing.Cost != null)
			{
				try
				{
					swing.Cost();
				}
				catch (Exception ex)
				{
					log.LogError(ex, "[PvP] Item contact action failed for {Kind}.", kind);
				}
			}
			else
			{
				Charge(body, swing, attack.unarmed);
			}
			if (swing.Item != null && swing.Item.condition != prior)
			{
				items.OnItemStateChanged(swing.Item);
			}
		});
	}

	// Visible bodies predict only resistance to a swing. Neither a hit nor
	// a wound can be inferred from the attacker's remote render clones.
	private bool InArc(Swing swing)
	{
		foreach (var id in session.InWorldRemoteSteamIds())
		{
			if (!renderer.TryGetRemoteBody(id, out var other) || other == null || !other.alive)
			{
				continue;
			}
			foreach (var limb in other.limbs)
			{
				if (limb == null || limb.dismembered)
				{
					continue;
				}
				var delta = (Vector2)limb.transform.position - swing.Origin;
				var along = Vector2.Dot(delta, swing.Direction);
				if (along >= -0.5f && along <= swing.Reach + 0.5f
					&& Mathf.Abs(delta.x * swing.Direction.y - delta.y * swing.Direction.x) <= 1.75f
					&& !Physics2D.Linecast(swing.Origin, limb.transform.position, Ground))
				{
					return true;
				}
			}
		}
		return false;
	}

	private static StrikeKind Classify(AttackInfo attack, Swing swing)
	{
		if (!attack.physicalSwing)
		{
			return StrikeKind.Tool;
		}
		if (attack.unarmed)
		{
			return swing.Hand.prostheticInfo.hasProsthetic || swing.Claws <= 0f ? StrikeKind.Fist : StrikeKind.Claw;
		}
		if (swing.Item == null)
		{
			return StrikeKind.Blunt;
		}
		return swing.Item.id switch
		{
			"sledgehammer" => StrikeKind.Hammer,
			"claws" => StrikeKind.Claw,
			"machete" or "titaniummachete" or "pitchfork" or "woodpitchfork" or "sickle" or "woodsickle"
				or "crudecleaver" or "flimsyknife" or "titaniummultitool" => StrikeKind.Blade,
			_ when swing.Cost != null && swing.Item.Stats.qualities?.Any(q => q.id == "cutting" && q.amount > 0) == true => StrikeKind.Blade,
			_ => StrikeKind.Blunt,
		};
	}

	private static void Charge(Body owner, Swing swing, bool unarmed)
	{
		if (unarmed)
		{
			if (owner != null && swing.Hand != null && owner == PlayerCamera.main.body)
			{
				if (swing.Hand.prostheticInfo.hasProsthetic)
				{
					swing.Hand.skinHealth -= 0.35f;
				}
				else
				{
					owner.clawHealth -= 0.3f;
				}
			}
			return;
		}
		var item = swing.Item;
		if (item == null)
		{
			return;
		}
		var uses = NativeContactCost.Uses(item.id);
		if (uses < 0 && item.battery != null)
		{
			item.battery.DrainCharge(-1f / uses);
		}
		else if (uses > 0)
		{
			item.condition -= 1f / uses;
		}
	}

	internal void Fire(FireInfo shot)
	{
		var dir = shot.dir.normalized;
		var reach = Range(shot.pos, dir, 200f);
		combat.Attack(new PlayerStrike(StrikeKind.Bullet, shot.pos.x, shot.pos.y,
			dir.x, dir.y, reach, shot.animalDamage * shot.playerDamageMultiplier, shot.structureDamage), Feedback);
	}

	private static void Feedback(float x, float y) => Sound.Play("gore1", new Vector2(x, y));

	private static int Ground => LayerMask.GetMask("Ground");

	// Clip before native mining or gunfire can destroy the wall.
	private static float Range(Vector2 from, Vector2 dir, float distance)
	{
		var block = Physics2D.Raycast(from, dir, distance, Ground);
		return block ? Mathf.Max(0, block.distance - 0.03f) : distance;
	}

	public bool Clear(PlayerStrike strike, float x, float y) =>
		!Physics2D.Linecast(new Vector2(strike.X, strike.Y), new Vector2(x, y), Ground);

	public PlayerContact? Observe(PlayerStrike strike)
	{
		if (PlayerCamera.main == null || PlayerCamera.main.body == null || !PlayerCamera.main.body.alive)
		{
			return null;
		}
		var body = PlayerCamera.main.body;
		var from = new Vector2(strike.X, strike.Y);
		var dir = new Vector2(strike.Dx, strike.Dy);
		var hits = strike.Wide
			? Physics2D.BoxCastAll(from, new Vector2(1f, 3.5f), Vector2.SignedAngle(Vector2.right, dir), dir, strike.Reach)
			: Physics2D.RaycastAll(from, dir, strike.Reach);
		foreach (var hit in hits)
		{
			var direct = hit.collider.TryGetComponent<Limb>(out var limb);
			if ((direct ? limb.body : hit.collider.GetComponent<Body>()) != body)
			{
				continue;
			}
			var point = hit.point;
			var touched = direct ? limb : body.GetClosestLimb(point);
			if (touched != null && !touched.dismembered && Clear(strike, point.x, point.y))
			{
				return new PlayerContact(body.GetInstanceID(), Array.IndexOf(body.limbs, touched), point.x, point.y);
			}
		}
		return null;
	}

	public bool Injure(PlayerStrike strike, PlayerContact contact)
	{
		var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
		if (body == null || !body.alive || body.GetInstanceID() != contact.Body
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
