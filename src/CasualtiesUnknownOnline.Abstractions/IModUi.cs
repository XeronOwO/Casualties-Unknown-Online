using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// The local mod UI registry. A mod may register floating windows via
/// <see cref="Register"/> and native settings sections via <see cref="RegisterLayout"/>.
/// The two kinds share ids within this mod, and are drawn only while visible.
///
/// This surface is deliberately LOCAL-ONLY: it draws on the local client and
/// never touches network, session, or game-authoritative state, so every mod is
/// allowed to use it (there is no corresponding permission flag). A mod that
/// needs a shared UI state must coordinate through
/// <see cref="IModNetwork"/> or <see cref="IModCommands"/> and then project the
/// result into its local window.
/// </summary>
public interface IModUi
{
	/// <summary>
	/// Register a window for this mod. Returns false (with a framework log) when
	/// the id/title is empty, the draw handler is null, or the id is already
	/// registered by this mod. Register during <see cref="ICuoMod.Bind"/>.
	/// </summary>
	bool Register(string id, string title, Action<IModUiWindow> draw);

	/// <summary>
	/// Register a section built each frame the Mods page is visible. The tab appears while
	/// any section is registered. Returns false for an empty id or title, a null callback
	/// or a duplicate id. Register during <see cref="ICuoMod.Bind"/>.
	/// </summary>
	[ApiStability(ApiStabilityLevel.Experimental)]
	bool RegisterLayout(string id, string title, Action<IModUiLayout> draw);

	/// <summary>Register a dedicated Online page under this mod's id. Supply a title key from
	/// the mod's language catalogue. Only the selected page is drawn.</summary>
	[ApiStability(ApiStabilityLevel.Experimental)]
	bool RegisterOnlineTab(string id, string titleKey, Action<IModUiLayout> draw);

	/// <summary>Request a local page from a user action, such as a registered shortcut.</summary>
	[ApiStability(ApiStabilityLevel.Experimental)]
	bool ToggleOnlineTab(string id);

	/// <summary>Remove a window or section by id. Returns false when no such id exists.</summary>
	bool Unregister(string id);

	/// <summary>True when a window or section with this exact id is registered by this mod.</summary>
	bool IsRegistered(string id);

	/// <summary>A snapshot of this mod's registered window and section ids.</summary>
	IReadOnlyCollection<string> WindowIds { get; }
}
