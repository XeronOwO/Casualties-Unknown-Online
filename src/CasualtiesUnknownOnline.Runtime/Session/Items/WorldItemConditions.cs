using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>
/// A world container and every child have separate world rows. Continuous
/// native changes such as charging do not issue an inventory command. Sample
/// them at publication and save time, keeping ownership and revisions intact.
/// </summary>
internal static class WorldItemConditions
{
	internal static WireWorldItemState Snapshot(WorldItem row, INativeWorldFacts? native)
	{
		var result = WireItemStateMapper.ToWire(row);
		var value = native?.LiveWorldItemCondition(row.ItemId, row.Item.ItemId, row.ParentItemId);
		if (value is >= 0f and <= 1f)
		{
			result.Data.Condition = value.Value;
		}
		return result;
	}

	internal static GameCheckpoint Capture(GameCheckpoint checkpoint, INativeWorldFacts? native)
	{
		if (native == null)
		{
			return checkpoint;
		}
		ItemState[]? updated = null;
		Dictionary<ulong, ItemState>? byId = null;
		for (var i = 0; i < checkpoint.Items.Count; i++)
		{
			var row = checkpoint.Items[i];
			if (row.Location.Kind == ItemLocationKind.Contained)
			{
				byId ??= checkpoint.Items.ToDictionary(item => item.Identity.InstanceId);
				if (!ItemLocationChain.IsWorldRooted(row, id => byId.TryGetValue(id, out var parent) ? parent : null))
				{
					continue;
				}
			}
			else if (row.Location.Kind != ItemLocationKind.World)
			{
				continue;
			}
			var condition = native.LiveWorldItemCondition(row.Identity.InstanceId, row.Identity.DefinitionId, row.Location.ParentItemId);
			if (condition is >= 0f and <= 1f && condition.Value != row.Data.Condition)
			{
				updated ??= checkpoint.Items.ToArray();
				updated[i] = row with { Data = row.Data with { Condition = condition.Value } };
			}
		}
		return updated == null ? checkpoint : checkpoint with { Items = updated };
	}
}
