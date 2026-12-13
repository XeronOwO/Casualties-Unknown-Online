using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>The display name is resolved only when drawn, never from the hovered body's scene name.</summary>
internal readonly record struct DragUseCue(DragCueAction Action, ulong TargetSteamId)
{
	internal bool Showing => Action != DragCueAction.Hidden;
	internal bool CanGive => Action is DragCueAction.Give or DragCueAction.Store or DragCueAction.Replace || PairKind.HasValue;
	internal RemoteInventoryIntentKind? PairKind => Action switch
	{
		DragCueAction.LoadBattery => RemoteInventoryIntentKind.LoadBattery,
		DragCueAction.UnloadBattery => RemoteInventoryIntentKind.UnloadBattery,
		DragCueAction.CombineItems => RemoteInventoryIntentKind.CombineItems,
		DragCueAction.QuickTransferLiquid => RemoteInventoryIntentKind.QuickTransferLiquid,
		DragCueAction.TransferLiquid => RemoteInventoryIntentKind.TransferLiquid,
		DragCueAction.MoveContainerChildren => RemoteInventoryIntentKind.MoveContainerChildren,
		_ => null,
	};
	internal bool CanUse => Action is DragCueAction.Feed or DragCueAction.Wear or DragCueAction.Drink or DragCueAction.DrawBlood;
	internal static DragUseCue Hidden => default;
}
