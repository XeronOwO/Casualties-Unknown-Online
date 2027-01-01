using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Character;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// Only the local body and audio segments of WorldGeneration.CreateExplosion
/// (retail 27388784). The host already applied the shared world changes.
/// </summary>
internal static class ExplosionBodyEffect
{
	internal static void ApplyToLocalBodies(ExplosionParams param)
	{
		if (NoClipFlight.Active || PlayerCamera.main == null || PlayerCamera.main.body == null)
		{
			return;
		}

		if (Vector2.Distance(param.position, PlayerCamera.main.body.transform.position) < param.range * 2.5f
			&& !PlayerCamera.main.body.HasHearingProtection())
		{
			Sound.Play("tinnitus", Vector2.zero, true, false, null, 1f, 1f, true, true);
			var body = PlayerCamera.main.body;
			body.eyePanicTime = 1f;
			body.eyeCloseTime = 5f;
			body.eyeScareTime = 12f;
			body.consciousness = 31f;
			body.hearingLoss += Random.Range(27f, 36.6f);
			body.talker.Talk(Locale.GetCharacter("loud"), null, false, false);
			PlayerCamera.main.shaker.Shake(param.range * 20f);
		}

		var hits = Physics2D.OverlapCircleAll(param.position, param.range);
		var limbs = new List<Limb>();
		foreach (var collider in hits)
		{
			if (collider.TryGetComponent<Limb>(out var limb) && limb.body == PlayerCamera.main.body)
			{
				limbs.Add(limb);
			}

			if (collider.TryGetComponent<Body>(out var body) && body == PlayerCamera.main.body)
			{
				limbs.AddRange(body.limbs);
			}
		}

		// The native linecast applies to each contact, before the final per-body roll.
		foreach (var limb in limbs)
		{
			if (Physics2D.Linecast(param.position, limb.transform.position, LayerMask.GetMask("Ground")))
			{
				continue;
			}

			var armorReduction = limb.GetArmorReduction();
			if (Random.Range(0f, 1f) < param.skinDamageChance)
			{
				limb.skinHealth -= param.skinDamage.RandomFromRange() / armorReduction;
			}

			limb.muscleHealth -= param.muscleDamage.RandomFromRange() / armorReduction;
			limb.body.shock = 100f;
			limb.body.lastTimeStepVelocity = ((Vector2)limb.body.transform.position - param.position).normalized * param.velocity;
			limb.body.Ragdoll();
			if (!limb.hasShrapnel)
			{
				limb.shrapnel = Random.value < param.shrapnelChance ? 5 : 0;
			}

			limb.DamageWearables(param.shrapnelChance);
			if (limb.isVital && Random.value < 0.5f)
			{
				limb.body.internalBleeding += param.muscleDamage.RandomFromRange() * 0.4f / armorReduction;
			}

			if (Random.Range(0f, 1f) < param.bleedChance)
			{
				limb.bleedAmount += param.bleedAmount.RandomFromRange() / armorReduction;
			}

			if (Random.Range(0f, 1f) < param.boneBreakChance / armorReduction)
			{
				limb.BreakBone();
			}

			if (Random.Range(0f, 1f) < param.dislocationChance / armorReduction)
			{
				limb.Dislocate();
			}

			if (limb.isHead)
			{
				limb.body.consciousness = 0f;
				if (Random.Range(0f, 1f) < 0.7f / armorReduction)
				{
					limb.body.brainHealth -= param.muscleDamage.RandomFromRange() / armorReduction * 0.5f;
				}

				if (Random.Range(0f, 1f) < param.disfigureChance / armorReduction)
				{
					limb.body.Disfigure();
				}

				if (Random.Range(0f, 1f) < param.disfigureChance / armorReduction)
				{
					limb.body.RemoveEye();
				}
			}
		}

		if (limbs.Count > 0 && Random.value < param.dismemberChance)
		{
			var candidates = limbs[0].body.limbs;
			var selected = candidates[Random.Range(3, candidates.Length)];
			if (!selected.dismembered)
			{
				selected.Dismember();
			}
		}
	}
}
