using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>
/// Shared tolerance-aware comparison for item capability payloads. Kept
/// separate so every concrete capability uses the same equivalence semantics
/// instead of re-implementing float/component matching.
/// </summary>
internal static class ItemCapabilityStateComparer
{
	internal static bool SameTopLevel(CharacterItemMsg a, CharacterItemMsg b) =>
		ItemStateEquality.TopLevelMatches(a, b);

	internal static bool SameLiquids(IReadOnlyList<LiquidStackMsg> a, IReadOnlyList<LiquidStackMsg> b)
	{
		if (a.Count != b.Count)
		{
			return false;
		}

		foreach (var left in a)
		{
			var right = b.FirstOrDefault(l => l.LiquidId == left.LiquidId);
			if (right is null || Math.Abs(right.Amount - left.Amount) >= 0.01f)
			{
				return false;
			}
		}

		return true;
	}

	internal static bool SameComponents(IReadOnlyList<ComponentStateMsg> a, IReadOnlyList<ComponentStateMsg> b)
	{
		if (a.Count != b.Count)
		{
			return false;
		}

		foreach (var left in a)
		{
			var right = b.FirstOrDefault(c => c.TypeName == left.TypeName);
			if (right is null || left.Fields.Count != right.Fields.Count)
			{
				return false;
			}

			foreach (var leftField in left.Fields)
			{
				var rightField = right.Fields.FirstOrDefault(f => f.Name == leftField.Name);
				if (rightField is null || !ItemStateEquality.FieldEquals(leftField, rightField))
				{
					return false;
				}
			}
		}

		return true;
	}
}
