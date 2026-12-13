using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>One R6 pour. The operator chooses the gesture; only the owner supplies the live pre-state.</summary>
internal static class RemoteLiquidTransferPlan
{
	internal static bool IsPour(RemoteInventoryIntentKind kind) =>
		kind is RemoteInventoryIntentKind.QuickTransferLiquid or RemoteInventoryIntentKind.TransferLiquid;

	internal static bool ValidAmount(RemoteInventoryIntentKind kind, float amount) => kind switch
	{
		RemoteInventoryIntentKind.QuickTransferLiquid => amount == 0f,
		RemoteInventoryIntentKind.TransferLiquid => float.IsFinite(amount) && amount > 0f,
		_ => false,
	};

	internal static bool TryMeasure(RemoteInventoryIntentKind kind, float requested, float available, float space, out float amount)
	{
		amount = 0f;
		if (!ValidAmount(kind, requested) || !float.IsFinite(available) || !float.IsFinite(space) || available <= 0f || space <= 0f)
		{
			return false;
		}

		amount = Math.Min(available, space);
		if (kind == RemoteInventoryIntentKind.TransferLiquid)
		{
			amount = Math.Min(requested, amount);
		}

		return true;
	}

	internal static bool TryBuild(RemoteInventoryIntentMsg answer, float sourceCapacity, float targetCapacity,
		ItemData source, ItemData target, out ItemData remaining, out ItemData filled)
	{
		remaining = source;
		filled = target;
		if (!Valid(answer.SourceLiquids, sourceCapacity) || !Valid(answer.TargetLiquids, targetCapacity)
			|| !TryMeasure(answer.Kind, answer.Amount, answer.SourceLiquids.Sum(s => s.Amount),
				targetCapacity - answer.TargetLiquids.Sum(s => s.Amount), out var amount)
			|| !LiquidDrainPlan.TryCreate(answer.SourceLiquids, amount, out var draw))
		{
			return false;
		}

		// The shared drain already removes native sub-0.5 ml remnants. AddLiquid
		// then caps each addition and merges the first matching stack, in order.
		var from = new CharacterItemMsg { Liquids = answer.SourceLiquids };
		CarriedItemUseTree.ApplyDrain(from, draw);
		var to = answer.TargetLiquids.Select(s => new LiquidStackMsg { LiquidId = s.LiquidId, Amount = s.Amount }).ToList();
		foreach (var part in draw)
		{
			var add = Math.Min(part.Amount, targetCapacity - to.Sum(s => s.Amount));
			if (add <= 0f)
			{
				continue;
			}

			var stack = to.Find(s => s.LiquidId == part.LiquidId);
			if (stack is null)
			{
				to.Add(new LiquidStackMsg { LiquidId = part.LiquidId, Amount = add });
			}
			else
			{
				stack.Amount += add;
			}
		}

		remaining = WithLiquid(source, from.Liquids, sourceCapacity);
		filled = WithLiquid(target, to, targetCapacity);
		return true;
	}

	private static bool Valid(List<LiquidStackMsg> stacks, float capacity) => float.IsFinite(capacity) && capacity > 0f
		&& stacks.TrueForAll(s => !string.IsNullOrEmpty(s.LiquidId) && float.IsFinite(s.Amount) && s.Amount >= 0f)
		&& stacks.Sum(s => s.Amount) <= capacity;

	private static ItemData WithLiquid(ItemData item, List<LiquidStackMsg> stacks, float capacity) => item with
	{
		Condition = stacks.Sum(s => s.Amount) / capacity,
		Liquids = [.. stacks.Select(s => new ItemLiquidStack(s.LiquidId, s.Amount))],
	};
}
