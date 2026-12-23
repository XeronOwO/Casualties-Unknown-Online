namespace CasualtiesUnknownOnline.Runtime.OnlineUi;

/// <summary>Decides whether a non-modal gameplay status HUD fits the current player task.</summary>
internal static class OnlineUiAmbientHudVisibility
{
	internal static bool CanShow(
		bool sessionActive,
		bool localInWorld,
		bool cuoModalSurfaceOpen,
		bool nativeKeyboardOwned) =>
		sessionActive && localInWorld && !cuoModalSurfaceOpen && !nativeKeyboardOwned;
}
