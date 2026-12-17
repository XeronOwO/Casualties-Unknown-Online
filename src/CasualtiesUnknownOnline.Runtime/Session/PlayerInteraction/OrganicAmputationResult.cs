using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>The bounded receipt of an exact, already authorized patient-native saw completion.</summary>
internal static class OrganicAmputationResult
{
	internal static CharacterDataMsg? MergeExposure(CharacterDataMsg current, int index, IReadOnlyList<CharacterLimbMsg> rows, float dose, AmputationRules rules)
	{
		if (current.Health is not { Alive: true } || index <= 2 || index >= current.Limbs.Count || rows.Count != 1
			|| rows[0].Index != index || rows[0].Dismembered || rows[0].HasProsthetic || CharacterDataFinite.FirstNonFiniteLimb(rows[0]) is not null
			|| current.Limbs[index] is { HasProsthetic: true } or { Dismembered: true } or { IsHead: true } or { IsVital: true })
		{
			return null;
		}

		var next = CharacterDataClone.Of(current);
		var limb = next.Limbs[index];
		limb.SkinHealth = rows[0].SkinHealth;
		limb.MuscleHealth = rows[0].MuscleHealth;
		limb.Pain = rows[0].Pain;
		limb.BleedAmount += dose * rules.Bleed;
		return next;
	}

	internal static CharacterDataMsg? Merge(CharacterDataMsg current, int index, IReadOnlyList<CharacterLimbMsg> rows, float finalDose, AmputationRules rules)
	{
		if (current.Health is not { Alive: true } || index <= 2 || index >= current.Limbs.Count
			|| float.IsNaN(finalDose) || float.IsInfinity(finalDose) || finalDose < 0f)
		{
			return null;
		}

		var root = current.Limbs[index];
		if (root is { HasProsthetic: true } or { IsHead: true } or { IsVital: true })
		{
			return null;
		}

		var severed = new HashSet<int>();
		ProstheticRemovalResult.CollectSevered(current.Limbs, index, severed);
		var neighbours = root.ConnectedLimbIndices.Where(neighbour => neighbour >= 0 && neighbour < current.Limbs.Count
			&& !severed.Contains(neighbour) && !current.Limbs[neighbour].Dismembered).ToHashSet();
		if (rows.Count != severed.Count + neighbours.Count || severed.Any(part => part <= 2 || current.Limbs[part].IsHead || current.Limbs[part].IsVital))
		{
			return null;
		}

		var next = CharacterDataClone.Of(current);
		var seen = new HashSet<int>();
		foreach (var receipt in rows)
		{
			if (!seen.Add(receipt.Index) || CharacterDataFinite.FirstNonFiniteLimb(receipt) is not null
				|| receipt.Infected || receipt.InfectionAmount != 0f)
			{
				return null;
			}

			if (severed.Contains(receipt.Index))
			{
				var dose = receipt.Index == index ? finalDose : 0f;
				if (!receipt.Dismembered || receipt.HasProsthetic || !Near(receipt.SkinHealth, -dose) || !Near(receipt.MuscleHealth, -dose)
					|| !Near(receipt.BleedAmount, dose * rules.Bleed))
				{
					return null;
				}

				var limb = next.Limbs[receipt.Index];
				ProstheticRemovalResult.ApplySevered(limb);
				// A severed limb keeps the native final-frame wound values, but contributes no live bleeding.
				limb.SkinHealth = receipt.SkinHealth;
				limb.MuscleHealth = receipt.MuscleHealth;
				limb.Pain = receipt.Pain;
				limb.BleedAmount = receipt.BleedAmount;
			}
			else if (neighbours.Contains(receipt.Index) && !receipt.Dismembered && receipt.SkinHealth == 66f
				&& receipt.MuscleHealth == 100f && Near(receipt.BleedAmount, 100f * rules.Bleed)
				&& receipt.Pain == 100f && receipt.DisinfectionTime >= 300f)
			{
				var limb = next.Limbs[receipt.Index];
				limb.Infected = false;
				limb.InfectionAmount = 0f;
				limb.SkinHealth = 66f;
				limb.MuscleHealth = 100f;
				limb.Pain = 100f;
				limb.BleedAmount = receipt.BleedAmount;
				limb.DisinfectionTime = Math.Max(limb.DisinfectionTime, 300f);
			}
			else
			{
				return null;
			}
		}

		return next;
	}

	// The retail game evaluates the live expressions in Mono; the compiler can
	// constant-fold the same expression differently at the last float bit.
	private static bool Near(float actual, float expected) => Math.Abs(actual - expected) <= 0.00001f;
}
