using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameAdapter.Content;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>Each body sees only its own operand. Query without mutating it, then apply the matching batch once.</summary>
internal static class CrossPlayerItemApply
{
	internal static bool TryApply(GameAdapterDomains domains, Body body, RemoteInventoryIntentMsg msg)
	{
		var source = domains.Session.LocalSteamId == msg.OwnerSteamId;
		var id = source ? msg.ItemInstanceId : msg.TargetItemInstanceId;
		var item = CarriedItemLocator.FindById(body, id);
		if (msg.PairResult is not { } result)
		{
			msg.PairReady = item != null && CanAnswer(item, source, msg)
				&& domains.CarriedInventoryReporter.EnsureRegistered(item, domains.ItemKernel) == id;
			domains.PlayerInteraction.SendRemoteInventoryIntent(msg);
			return false;
		}

		if (result.InstanceId != id)
		{
			return false;
		}

		if (msg.Kind == RemoteInventoryIntentKind.LoadBattery && source)
		{
			PlayerInventoryPlacement.RemoveCarriedItemFromLocalBody(body, id);
			domains.ItemApplication.RetireCommittedWorldCopy(id);
			return true;
		}

		if (item == null || item.id != result.ItemId)
		{
			return false;
		}

		if (msg.Kind == RemoteInventoryIntentKind.LoadBattery)
		{
			if (item.battery == null || result.Components.Find(c => c.TypeName == nameof(BatteryItem)) is not { } battery)
			{
				return false;
			}
			ItemStateCodec.RestoreComponentStates(item, [battery]);
			item.condition = result.Condition;
			Sound.Play("batteryinsert", item.transform.position, false, true, null, 1f, 1f, false, false);
			return true;
		}

		var liquid = RemoteLiquidTransferPlan.IsPour(msg.Kind);
		if (liquid)
		{
			ItemStateCodec.RestoreLiquids(item, result.Liquids);
			item.GetComponent<WaterContainerItem>().UpdateCondition();
		}
		else
		{
			item.condition = result.Condition;
		}

		// Only the receiving side gains weight. The native unload must run on its real parent bag.
		if (!source)
		{
			if (!liquid)
			{
				body.CreateCloudMini(item.transform.position, null);
			}
			if (item.TryGetParentContainer(out var bag) && (bag.AboveHoldingWeight() || item.totalWeight > bag.maxWeightPerItem))
			{
				bag.UnloadItem(item, null);
			}
			Sound.Play(liquid ? "waterpour" : "combine", body.transform.position, false, true, null, 1f, 1f, false, false);
		}
		return true;
	}

	private static bool CanAnswer(Item item, bool source, RemoteInventoryIntentMsg msg)
	{
		if (RemoteLiquidTransferPlan.IsPour(msg.Kind))
		{
			if (!item.TryGetComponent<WaterContainerItem>(out var water)
				|| (source ? water.CurrentTotal <= 0 : water.SpaceLeft <= 0 || item.id == "craftingbottle"))
			{
				return false;
			}
			if (source)
			{
				msg.SourceLiquids = ItemStateCodec.CaptureLiquids(item);
			}
			else
			{
				msg.TargetLiquids = ItemStateCodec.CaptureLiquids(item);
			}
			return true;
		}

		if (item.condition is not (>= 0 and <= 1))
		{
			return false;
		}
		msg.Condition = item.condition;
		if (msg.Kind == RemoteInventoryIntentKind.LoadBattery)
		{
			msg.SourceFavourited = source && item.favourited;
			return source ? item.Stats.GetType() == typeof(BatteryInfo) && item.Stats.HasTag("battery") && !item.Stats.HasTag("tool")
				: item.battery != null && !item.battery.hasBattery;
		}
		return msg.Kind == RemoteInventoryIntentKind.CombineItems && GameConsumeSemantics.CanMergeCondition(item)
			&& item.condition > 0 && (source || item.condition < 1);
	}
}
