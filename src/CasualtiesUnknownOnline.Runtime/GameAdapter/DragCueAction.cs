namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>The local preview of a release, not a verdict on the other player's state.</summary>
public enum DragCueAction
{
	Hidden,
	Give,
	Store,
	Wear,
	Feed,
	Drink,
	DrawBlood,
	Medical,
	ReadOnly,
	Unbound,
	Unavailable,
	Unreachable,
	OutOfSight,
	HandOnly,
	CannotStore,
	CannotHold,
	Replace,
	LoadBattery,
	UnloadBattery,
	CombineItems,
	QuickTransferLiquid,
	TransferLiquid,
	MoveContainerChildren,
}
