using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Bounds a patient-native prosthesis removal to the severed chain and its immediate surviving neighbours.
/// The caller must first match the sender and the outstanding host authorization. This is not a general limb event.
/// </summary>
internal static class ProstheticRemovalResult
{
	internal static CharacterDataMsg? Merge(CharacterDataMsg current, int limbIndex, IReadOnlyList<CharacterLimbMsg> result)
	{
		if (current.Health is not { Alive: true } || limbIndex <= 2 || limbIndex >= current.Limbs.Count)
		{
			return null;
		}

		var root = current.Limbs[limbIndex];
		if (root is { Dismembered: true } or { IsHead: true } or { IsVital: true })
		{
			return null;
		}

		var severed = new HashSet<int>();
		CollectSevered(current.Limbs, limbIndex, severed);
		var adjacent = root.ConnectedLimbIndices.Where(index => InBounds(current.Limbs, index)
			&& !severed.Contains(index) && !current.Limbs[index].Dismembered).ToHashSet();
		if (result.Count != severed.Count + adjacent.Count)
		{
			return null;
		}

		var next = CharacterDataClone.Of(current);
		var seen = new HashSet<int>();
		foreach (var receipt in result)
		{
			if (!seen.Add(receipt.Index) || CharacterDataFinite.FirstNonFiniteLimb(receipt) is not null)
			{
				return null;
			}

			if (severed.Contains(receipt.Index) && receipt.Dismembered && !receipt.HasProsthetic
				&& !receipt.Infected && receipt.InfectionAmount == 0f
				&& receipt.SkinHealth == 0f && receipt.MuscleHealth == 0f
				&& (receipt.BleedAmount == 0f || (receipt.BleedAmount == -10f && root.ConnectedLimbIndices.Contains(receipt.Index))))
			{
				ApplySevered(next.Limbs[receipt.Index]);
			}
			else if (adjacent.Contains(receipt.Index) && !receipt.Dismembered && receipt.BleedAmount == 0f && receipt.Pain == 25f)
			{
				var limb = next.Limbs[receipt.Index];
				// Adjacent tissue can be injured by this action, never healed by the receipt.
				limb.SkinHealth = Math.Max(limb.SkinHealth - 20f, Math.Min(receipt.SkinHealth, limb.SkinHealth));
				limb.MuscleHealth = Math.Max(limb.MuscleHealth - 7.5f, Math.Min(receipt.MuscleHealth, limb.MuscleHealth));
				limb.BleedAmount = 0f;
				limb.Pain = 25f;
			}
			else
			{
				return null;
			}
		}

		return next;
	}

	private static bool InBounds(IReadOnlyList<CharacterLimbMsg> limbs, int index) => index >= 0 && index < limbs.Count;

	internal static void CollectSevered(IReadOnlyList<CharacterLimbMsg> limbs, int index, HashSet<int> severed)
	{
		if (!severed.Add(index))
		{
			return;
		}

		var limb = limbs[index];
		foreach (var neighbour in limb.ConnectedLimbIndices)
		{
			if (InBounds(limbs, neighbour) && limbs[neighbour].DistanceToHeart > limb.DistanceToHeart)
			{
				CollectSevered(limbs, neighbour, severed);
			}
		}
	}

	internal static void ApplySevered(CharacterLimbMsg limb)
	{
		limb.Dismembered = true;
		limb.Splinted = false;
		limb.BlockedBleeding = false;
		limb.Components.RemoveAll(component => component.TypeName is "SplintLimb" or "TourniquetScript");
		limb.Infected = false;
		limb.InfectionAmount = 0f;
		limb.SkinHealth = 0f;
		limb.MuscleHealth = 0f;
		limb.BleedAmount = 0f;
		limb.HasProsthetic = false;
		limb.ProstheticItemId = null;
		limb.ProstheticMaxHoles = null;
		limb.ProstheticDestroyItem = null;
		limb.ProstheticAppearancePath = null;
		limb.ProstheticForceChange = 0f;
		limb.ProstheticArmorChange = 0f;
		limb.ProstheticR = 0f;
		limb.ProstheticG = 0f;
		limb.ProstheticB = 0f;
	}
}
