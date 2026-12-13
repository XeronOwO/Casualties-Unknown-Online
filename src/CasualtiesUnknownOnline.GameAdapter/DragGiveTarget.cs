using CasualtiesUnknownOnline.Runtime.GameAdapter;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>
/// A hit remains a hit even if the displayed destination has vanished or cannot accept the item.
/// Neither case may fall through to the native centre, ground or local inventory.
/// </summary>
internal readonly record struct DragGiveTarget(
	ulong OwnerSteamId,
	ulong ContainerId = 0,
	int TargetSlotIndex = -1,
	ulong OccupantId = 0,
	DragCueAction? Refusal = null)
{
	internal Transform? Slot { get; init; }
}
