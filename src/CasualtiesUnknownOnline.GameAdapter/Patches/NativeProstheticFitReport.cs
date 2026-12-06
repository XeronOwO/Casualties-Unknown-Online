using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Read the self-fit's result in the same wound-item call, before the deferred destroy or next body tick.</summary>
internal static class NativeProstheticFitReport
{
	internal static Func<Body, IReadOnlyList<CharacterLimbMsg>?>? CaptureBefore { private get; set; }
	internal static Func<Item, Limb, IReadOnlyList<CharacterLimbMsg>, bool>? Offer { private get; set; }
	internal static Func<bool>? Waiting { private get; set; }

	internal static bool IsFit(Item item, Limb chart) => item != null && item.id is "peglimb" or "steelprosthesis" or "peo"
		&& ItemInstanceId.Read(item) != 0 && CaptureScopeGuard.IsLocalAction() && CaptureScopeGuard.IsLocalPlayerBody(chart.body)
		&& chart.body.limbs.Length == 15 && Array.IndexOf(chart.body.limbs, chart) is 1 or 2;

	internal static bool ShouldWait(Item item, Limb chart) => IsFit(item, chart) && Waiting?.Invoke() == true;

	internal static IReadOnlyList<CharacterLimbMsg>? Before(Item item, Limb chart) =>
		IsFit(item, chart) ? CaptureBefore?.Invoke(chart.body) : null;

	internal static void After(Item item, Limb chart, IReadOnlyList<CharacterLimbMsg>? before)
	{
		if (before is null || item == null)
		{
			return;
		}

		var restored = new List<CharacterLimbMsg>(3);
		foreach (var old in before)
		{
			var row = chart.body.limbs[old.Index];
			if (old.Dismembered && !row.dismembered && row.prostheticInfo.hasProsthetic && row.prostheticInfo.itemId == item.id)
			{
				restored.Add(old);
			}
		}

		if (restored.Count != 0 && Offer?.Invoke(item, chart, restored) == true)
		{
			// Payment rides the fitting event; the deferred OnDestroy must not be another report.
			ItemInstanceId.ZeroSubtree(item);
		}
	}
}
