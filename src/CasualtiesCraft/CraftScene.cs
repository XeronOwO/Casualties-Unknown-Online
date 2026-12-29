using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

/// <summary>Scope live interactions to the current world and visit, including repeated endless layers.</summary>
internal static class CraftScene
{
	internal static bool TryGet(IModContext context, out ModValue scene)
	{
		scene = null!;
		if (!context.Session.SessionActive || !context.GameState.TryGetRun(out var run) || run.RunId == 0)
		{
			return false;
		}
		scene = ModValue.Map(("run", Id(run.RunId)), ("layer", ModValue.Integer(run.LayerIndex)),
			("depth", ModValue.Integer(run.BiomeDepth)), ("loop", ModValue.Integer(run.EndlessLoops)));
		return true;
	}

	internal static ModValue Id(ulong value) => ModValue.Integer(unchecked((long)value));

	internal static bool ReadId(ModValue frame, string key, out ulong id)
	{
		id = 0;
		if (!frame.TryGetField(key, out var field) || !field.TryGetInteger(out var raw))
		{
			return false;
		}
		id = unchecked((ulong)raw);
		return true;
	}

	internal static bool ReadNumber(ModValue frame, string key, out float number)
	{
		number = 0f;
		if (!frame.TryGetField(key, out var field) || !field.TryGetNumber(out var raw) || !float.IsFinite((float)raw))
		{
			return false;
		}
		number = (float)raw;
		return true;
	}

	internal static bool Nearby(IModContext context, ulong sender, float x, float y, float distance)
	{
		if (!context.GameState.TryGetPlayerPosition(sender, out var px, out var py))
		{
			return false;
		}
		return (px - x) * (px - x) + (py - y) * (py - y) <= distance * distance;
	}

	internal static bool Holding(IModContext context, ulong sender, string item)
	{
		if (!context.GameState.TryGetPlayer(sender, out var state) || state.Inventory is not { } inventory)
		{
			return false;
		}
		foreach (var entry in inventory.Items)
		{
			if (entry.SlotIndex == inventory.HandSlot && entry.ItemId == item)
			{
				return true;
			}
		}
		return false;
	}
}
