using CasualtiesUnknownOnline.Runtime.OnlineUi;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>
/// The Online UI's native surface on the game's own UI (ticket online-ui-art-and-controls-overhaul,
/// S2a): a CUO canvas parented under the game's canvas, and on it the launcher button that opens the
/// Online UI window — the game's own control prefab, at the launcher's own screen rect, at the opacity
/// the idle rule derived.
///
/// <para>
/// <see cref="Tick"/> advances the native surface independently of frame construction. <see cref="Push"/>
/// drops a frame that arrives before the game has a canvas instead of queuing stale UI state. The surface
/// appears once a canvas exists and rebuilds if the canvas it was parented under goes away. Nothing the
/// surface created outlives the adapter.
/// </para>
///
/// <para>
/// What the player did comes back through <see cref="TryDequeueIntent"/>, one fact at a time, oldest
/// first: the surface reports the interaction, the Runtime decides what it means.
/// </para>
/// </summary>
public interface IOnlineUiSurface
{
	/// <summary>Height in screen pixels occupied by the native controls in the lower left.</summary>
	float LowerLeftHudHeight { get; }

	/// <summary>The visible teammate label or edge arrow at a Unity screen point. Zero for empty space or pings.</summary>
	ulong MemberAtScreenPoint(float x, float y);

	/// <summary>Whether the game's current panel or activity occupies the world view.</summary>
	bool NativeTaskVisible { get; }

	/// <summary>Runs the native surface lifecycle once, even when the current UI frame cannot be built.</summary>
	void Tick();

	/// <summary>Shows one frame's state; a frame that cannot be shown yet is dropped, not queued.</summary>
	void Push(OnlineUiFrame frame);

	/// <summary>Dismisses the colour picker or an open native dropdown before Escape closes the window.</summary>
	bool TryDismissOpenDropdown();

	/// <summary>Takes the oldest queued intent; false when nothing happened since the last call.</summary>
	bool TryDequeueIntent(out OnlineUiIntent intent);
}
