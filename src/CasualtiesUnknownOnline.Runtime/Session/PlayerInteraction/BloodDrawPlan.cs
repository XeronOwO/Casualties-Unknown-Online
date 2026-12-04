using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState.Domains.Items;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Plan the native inventory action without running it on a display clone.</summary>
internal static class BloodDrawPlan
{
	internal const int NativeLimbIndex = 1;

	internal static bool TryBuild(ItemData bag, float capacity, float bloodBefore, out ItemData filled, out float bloodAfter)
	{
		filled = bag;
		bloodAfter = bloodBefore;
		if (!Finite(capacity) || capacity <= 0f || !Finite(bloodBefore) || bloodBefore < -50f)
		{
			return false;
		}

		var remaining = capacity;
		var bloodIndex = -1;
		var stacks = new List<ItemLiquidStack>(bag.Liquids.Count + 1);
		foreach (var stack in bag.Liquids)
		{
			if (!Finite(stack.Amount) || stack.Amount < 0f)
			{
				return false;
			}

			remaining -= stack.Amount;
			if (stack.LiquidId == "blood" && bloodIndex < 0)
			{
				bloodIndex = stacks.Count;
			}

			stacks.Add(stack);
		}

		if (remaining <= 0f)
		{
			return false;
		}

		if (bloodIndex >= 0)
		{
			var stack = stacks[bloodIndex];
			stacks[bloodIndex] = new ItemLiquidStack(stack.LiquidId, stack.Amount + remaining);
		}
		else
		{
			stacks.Add(new ItemLiquidStack("blood", remaining));
		}

		// Item.DrawBlood fills SpaceLeft and subtracts SpaceLeft / 25 from the donor.
		filled = bag with { Condition = 1f, Liquids = stacks };
		bloodAfter = bloodBefore - remaining / 25f;
		return true;
	}

	private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}
