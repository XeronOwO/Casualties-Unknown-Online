using CasualtiesUnknownOnline.Runtime.GameAdapter;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>The display name is resolved only when drawn, never from the hovered body's scene name.</summary>
internal readonly record struct DragUseCue(DragCueAction Action, ulong TargetSteamId)
{
	internal bool Showing => Action != DragCueAction.Hidden;
	internal static DragUseCue Hidden => default;
}
