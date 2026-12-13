using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>R3 and the ordinary R6 branch, evaluated from the two owners' confirmed pre-state.</summary>
internal static class RemoteItemPairPlan
{
	internal static bool TryBuild(IConsumeSemantics definitions, RemoteInventoryIntentKind kind,
		string sourceId, string targetId, ItemData source, ItemData target, out ItemData remaining, out ItemData filled)
	{
		remaining = source;
		filled = target;
		if (string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(targetId)
			|| source.Condition is not (>= 0f and <= 1f) || target.Condition is not (>= 0f and <= 1f)
			|| source.Liquids.Count != 0)
		{
			return false;
		}

		if (kind == RemoteInventoryIntentKind.LoadBattery)
		{
			// LoadBattery consumes the source in the caller's transaction, even at zero charge.
			var capacity = definitions.BatteryCapacity(sourceId);
			var limit = definitions.BatterySlotCapacity(targetId);
			return !definitions.IsTool(sourceId) && float.IsFinite(capacity) && float.IsFinite(limit)
				&& capacity > 0f && capacity <= limit && TryLoadBattery(sourceId, capacity, source, target, out filled);
		}

		if (kind != RemoteInventoryIntentKind.CombineItems || sourceId != targetId || target.Liquids.Count != 0
			|| source.Condition == 0f || target.Condition is 0f or 1f || !definitions.CanMergeCondition(sourceId))
		{
			return false;
		}

		var moved = Math.Min(source.Condition, 1f - target.Condition);
		remaining = source with { Condition = source.Condition - moved };
		filled = target with { Condition = target.Condition + moved };
		return true;
	}

	private static bool TryLoadBattery(string id, float capacity, ItemData source, ItemData target, out ItemData filled)
	{
		filled = target;
		var components = new List<ItemComponentState>(target.Components);
		var index = components.FindIndex(c => c.TypeName == "BatteryItem");
		var fields = new List<ItemComponentField>();
		if (index >= 0)
		{
			// A depleted cell still occupies the socket. Preserve the device's preset and any mod fields.
			fields.AddRange(components[index].Fields);
			if (components.FindLastIndex(c => c.TypeName == "BatteryItem") != index
				|| fields.Any(f => f.Name == "batteryType" && (f.Kind != ItemComponentFieldKind.String || !string.IsNullOrEmpty(f.StringValue))))
			{
				return false;
			}
		}

		Set(new("maxCharge", ItemComponentFieldKind.Float, capacity, 0, false, "", []));
		Set(new("batteryType", ItemComponentFieldKind.String, 0f, 0, false, id, []));
		Set(new("batteryWasFavourited", ItemComponentFieldKind.Bool, 0f, 0, source.Favourited, "", []));
		var battery = new ItemComponentState("BatteryItem", fields);
		if (index >= 0)
		{
			components[index] = battery;
		}
		else
		{
			components.Add(battery);
		}

		filled = target with { Condition = source.Condition, Components = components };
		return true;

		void Set(ItemComponentField value)
		{
			var position = fields.FindIndex(f => f.Name == value.Name);
			if (position < 0)
			{
				fields.Add(value);
			}
			else
			{
				fields[position] = value;
			}
		}
	}
}
