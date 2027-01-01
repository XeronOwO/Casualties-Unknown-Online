using System.Collections.Generic;
using System.Linq;

namespace CasualtiesUnknownOnline.GameState.Domains.World;

/// <summary>Last operator choice for a native effect. The original generation draw stays intact for replays.</summary>
public sealed record LayerModifierChange(int Index, bool Enabled, ulong Revision, int Seed = 0, LayerFlood? Water = null)
{
	public const int Count = 19;

	// The native game has one temperature, one wet/dry pass and one mood offset.
	public static int Group(int index) => index switch
	{
		>= 1 and <= 4 => 1,
		6 => 5,
		17 => 16,
		_ => index,
	};

	public static bool Active(RunState run, int index)
	{
		var last = run.ModifierChanges.FirstOrDefault(c => Group(c.Index) == Group(index));
		return last is null ? run.Modifier?.Index == index : last.Index == index && last.Enabled;
	}

	internal static bool Valid(IReadOnlyList<LayerModifierChange> changes)
	{
		if (changes.Count > Count)
		{
			return false;
		}

		ulong previous = 0;
		var groups = 0;
		foreach (var change in changes)
		{
			if (change is null || (uint)change.Index >= Count || change.Revision <= previous
				|| (groups & (1 << Group(change.Index))) != 0
				|| (change is { Index: 5, Enabled: true } ? change.Water?.IsValid != true : change.Water is not null))
			{
				return false;
			}
			previous = change.Revision;
			groups |= 1 << Group(change.Index);
		}
		return true;
	}
}
