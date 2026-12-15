using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>Building drops share the verdict of the native action that rolled them.</summary>
internal static class BuildingDropClaims
{
	internal static bool AreFresh(IItemControl items, IReadOnlyList<TrapDropEntryMsg> drops)
	{
		HashSet<ulong>? seen = drops.Count > 1 ? [] : null;
		foreach (var drop in drops)
		{
			if (drop.ItemId == 0 || seen?.Add(drop.ItemId) == false || items.FindJudgedItem(drop.ItemId) is not null
				|| drop.Item is not { } item || string.IsNullOrWhiteSpace(item.ItemId)
				|| (item.InstanceId != 0 && item.InstanceId != drop.ItemId) || !float.IsFinite(item.Condition)
				|| !float.IsFinite(drop.Position.X) || !float.IsFinite(drop.Position.Y)
				|| !float.IsFinite(drop.Velocity.X) || !float.IsFinite(drop.Velocity.Y)
				|| !float.IsFinite(drop.Rotation) || !float.IsFinite(drop.AngularVelocity))
			{
				return false;
			}
		}
		return true;
	}

	internal static void AddSpawns(ItemKernelAuthority kernel, List<GameCommand> commands, ulong actor, IReadOnlyList<TrapDropEntryMsg> drops)
	{
		foreach (var drop in drops)
		{
			commands.Add(new SpawnItemCommand(
				kernel.NextOperationId(), new ActorId(actor), kernel.CurrentRunEpoch, AuthorityKind.OwnerPredictedHostValidated,
				new ItemIdentity(drop.ItemId, drop.Item.ItemId), ItemLocation.World(drop.Position.X, drop.Position.Y),
				0, ItemKernelAuthority.ToKernelData(drop.Item), drop.Velocity.X, drop.Velocity.Y,
				drop.Rotation, drop.FreshItemDrop, drop.AngularVelocity));
		}
	}

	internal static void RejectUncommitted(IItemControl items, ulong sender, IReadOnlyList<TrapDropEntryMsg> drops)
	{
		HashSet<ulong>? seen = drops.Count > 1 ? [] : null;
		foreach (var drop in drops)
		{
			// A retransmission can name the winning item even after pickup. Never tombstone it.
			if (drop.ItemId != 0 && seen?.Add(drop.ItemId) != false && items.FindJudgedItem(drop.ItemId) is null)
			{
				items.SendItemReject(sender, drop.ItemId, ItemRejectMsg.Reason.TrapDropUnaccounted);
			}
		}
	}
}
