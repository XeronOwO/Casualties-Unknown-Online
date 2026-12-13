using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>One captured native call, as the owner must replay it.</summary>
internal readonly record struct RemoteDragIntent(
	RemoteInventoryIntentKind Kind,
	ulong ItemInstanceId,
	ulong TargetContainerInstanceId,
	int TargetSlotIndex,
	ulong TargetBodySteamId,
	int TargetLimbIndex)
{
	/// <summary>The measured amount for drains, doses and the operator's liquid-transfer selection.</summary>
	internal float Amount { get; init; }

	/// <summary>
	/// The second item operand of the two-item kinds
	/// (<see cref="RemoteInventoryIntentKind.CombineItems"/> and liquid transfers — the receiver — and
	/// <see cref="RemoteInventoryIntentKind.LoadBattery"/> — the receiving item);
	/// for a cross-player slot release, the occupant at release (zero for an empty slot).
	/// </summary>
	internal ulong TargetItemInstanceId { get; init; }

	/// <summary>
	/// The trader's world position for
	/// <see cref="RemoteInventoryIntentKind.GiveToTrader"/>; null for every kind
	/// that takes no trader operand, which is every other kind.
	/// </summary>
	internal NetVector2Msg? TargetTraderPosition { get; init; }
}
