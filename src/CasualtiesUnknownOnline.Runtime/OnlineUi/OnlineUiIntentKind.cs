namespace CasualtiesUnknownOnline.Runtime.OnlineUi;

/// <summary>
/// One fact the Online UI's native surface reports back, in the order it happened. The surface owns no
/// semantics: a click is "this control was clicked", not "the window is now open" — the plugin decides
/// what that means, exactly as the IMGUI controls' inline handlers did before the surfaces moved onto
/// the game's own controls (ticket online-ui-art-and-controls-overhaul, S2a for the launcher, S2b for
/// the window family, S5 for the quick panel and the player context menu).
/// </summary>
public enum OnlineUiIntentKind
{
	/// <summary>The launcher was clicked: toggle the Online UI window.</summary>
	LauncherToggled,

	/// <summary>The pointer entered the launcher's rect — activity for the idle fade.</summary>
	LauncherHoverEntered,

	/// <summary>The pointer left the launcher's rect.</summary>
	LauncherHoverLeft,

	/// <summary>The pointer entered the WINDOW's rect. The window's own rect is the surface's fact now,
	/// and the plugin still has to know it: an in-world right-click inside the window belongs to the UI,
	/// not to the world.</summary>
	WindowHoverEntered,

	/// <summary>The pointer left the window's rect.</summary>
	WindowHoverLeft,

	/// <summary>The pointer entered the quick panel's rect.</summary>
	QuickPanelHoverEntered,

	/// <summary>The pointer left the quick panel's rect.</summary>
	QuickPanelHoverLeft,

	/// <summary>The pointer entered the in-world player context menu's rect.</summary>
	ContextMenuHoverEntered,

	/// <summary>The pointer left the in-world player context menu's rect.</summary>
	ContextMenuHoverLeft,

	/// <summary>The pointer entered the independent sleep-status HUD.</summary>
	SleepHudHoverEntered,

	/// <summary>The pointer left the independent sleep-status HUD.</summary>
	SleepHudHoverLeft,

	/// <summary>The pointer entered the local riding action HUD.</summary>
	RidingHudHoverEntered,

	/// <summary>The pointer left the local riding action HUD.</summary>
	RidingHudHoverLeft,

	/// <summary>A button was clicked — a page control or a tab (<see cref="OnlineUiIntent.ControlId"/>).</summary>
	ControlInvoked,

	/// <summary>A checkbox flipped; <see cref="OnlineUiIntent.Flag"/> is the value it now holds.</summary>
	ControlToggled,

	/// <summary>A dropdown option was selected; <see cref="OnlineUiIntent.Index"/> is the option's index.</summary>
	ControlSelected,

	/// <summary>A slider moved; <see cref="OnlineUiIntent.Number"/> is the value it now holds.</summary>
	ControlChanged,

	/// <summary>A text field's contents changed; <see cref="OnlineUiIntent.Text"/> is what it now holds.</summary>
	ControlEdited,

	/// <summary>
	/// A numeric field was COMMITTED — the player pressed Enter or left the field — rather than changed on
	/// every keystroke (<see cref="ControlEdited"/> is the other shape). <see cref="OnlineUiIntent.Text"/>
	/// is the text as it now stands, and nothing is decided here: a value that is not a number, or one
	/// outside the field's own range, is the caller's to refuse, which is what keeps a half-typed
	/// <c>-</c> or <c>0.</c> from being read as a value the player meant (ticket
	/// online-ui-paired-controls-and-page-scroll, S2).
	/// </summary>
	ControlCommitted,
}
