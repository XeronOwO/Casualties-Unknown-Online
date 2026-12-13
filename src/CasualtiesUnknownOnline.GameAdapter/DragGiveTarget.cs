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
	// A hit on a specific item takes precedence over placing the source in its slot or parent bag.
	// The remote player's id stays in OwnerSteamId in either direction so the cue names the same teammate.
	internal DragCueAction? Interaction { get; init; }
	internal Item? Receiver { get; init; }
	internal bool Reverse { get; init; }
}
