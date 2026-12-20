using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>A full heal must also retire particles emitted before the reset.</summary>
internal static class LimbBloodDisplay
{
	private static readonly AccessTools.FieldRef<Limb, ParticleSystem> Air =
		AccessTools.FieldRefAccess<Limb, ParticleSystem>("bleedPart");
	private static readonly AccessTools.FieldRef<Limb, ParticleSystem> Water =
		AccessTools.FieldRefAccess<Limb, ParticleSystem>("waterBleedPart");
	private static readonly AccessTools.FieldRef<Limb, Material> MaterialOf =
		AccessTools.FieldRefAccess<Limb, Material>("mat");

	internal static void Clear(Body body)
	{
		foreach (var limb in body.limbs)
		{
			if (limb != null)
			{
				Clear(limb);
			}
		}
	}

	internal static void Clear(Limb limb)
	{
		limb.furBloodAmount = 0f;
		var material = MaterialOf(limb);
		if (material != null)
		{
			material.SetFloat("_BloodOverlay", 0f);
		}
		SetRate(Air(limb), 0f);
		SetRate(Water(limb), 0f);
	}

	internal static void Project(Limb limb, float amount)
	{
		if (amount <= 0f)
		{
			Clear(limb);
			return;
		}

		SetRate(Air(limb), LimbPresentation.BloodEmissionRate(amount));
	}

	private static void SetRate(ParticleSystem particles, float rate)
	{
		if (particles == null)
		{
			return; // Limb.Start has not installed this emitter yet.
		}

		var emission = particles.emission;
		emission.rateOverTime = rate;
		if (rate == 0f && particles.particleCount > 0)
		{
			particles.Clear(false);
		}
	}
}
