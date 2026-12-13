using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.GameAdapter;

internal static class RemoteLiquidTransferApply
{
	/// <summary>A query never mutates the real bottles. Return true only for the committed pair, to report the final inventory.</summary>
	internal static bool TryApply(GameAdapterDomains domains, Body body, Item source, Item target, RemoteInventoryIntentMsg msg)
	{
		if (source == target || !body.CanCombine(target, source) || !CraftingSync.IsLiquidPair(target, source))
		{
			return false;
		}

		var from = source.GetComponent<WaterContainerItem>();
		var to = target.GetComponent<WaterContainerItem>();
		var ready = CraftingSync.CanPour(target, source)
			&& RemoteLiquidTransferPlan.TryMeasure(msg.Kind, msg.Amount, from.CurrentTotal, to.SpaceLeft, out _);
		if (msg.BeforePour is not { } before)
		{
			// Empty stacks are a negative answer. The requester may have viewed an older snapshot.
			if (ready && domains.CarriedInventoryReporter.EnsureRegistered(source, domains.ItemKernel) == msg.ItemInstanceId
				&& domains.CarriedInventoryReporter.EnsureRegistered(target, domains.ItemKernel) == msg.TargetItemInstanceId)
			{
				msg.SourceLiquids = ItemStateCodec.CaptureLiquids(source);
				msg.TargetLiquids = ItemStateCodec.CaptureLiquids(target);
			}

			domains.PlayerInteraction.SendRemoteInventoryIntent(msg);
			return false;
		}

		if (ready && Matches(from, before.Source) && Matches(to, before.Target))
		{
			// Preserve the native weight check, possible unload, and sound. Never sample the owner's keyboard.
			body.CombineLiquids(to, from, msg.Kind == RemoteInventoryIntentKind.QuickTransferLiquid ? to.SpaceLeft : msg.Amount);
		}
		else
		{
			domains.Log.LogWarning("[RemoteIntent] liquid query {Query} changed in transit; applying the committed pair without replay.", msg.LiquidQueryId);
		}

		Restore(source, from, msg.SourceLiquids);
		Restore(target, to, msg.TargetLiquids);
		return true;
	}

	private static void Restore(Item item, WaterContainerItem water, List<LiquidStackMsg> stacks)
	{
		if (!Matches(water, stacks))
		{
			ItemStateCodec.RestoreLiquids(item, stacks);
			water.UpdateCondition();
		}
	}

	private static bool Matches(WaterContainerItem water, List<LiquidStackMsg> stacks)
	{
		if (water.stack.Count != stacks.Count)
		{
			return false;
		}

		for (var i = 0; i < stacks.Count; i++)
		{
			if (water.stack[i].liquidId != stacks[i].LiquidId || water.stack[i].amount != stacks[i].Amount)
			{
				return false;
			}
		}

		return true;
	}
}
