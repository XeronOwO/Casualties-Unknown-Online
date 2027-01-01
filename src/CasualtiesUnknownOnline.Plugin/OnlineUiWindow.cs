using System;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.OnlineUi;

namespace CasualtiesUnknownOnline;

/// <summary>
/// The CUO Online UI window: its shell state and the page it shows, built into the display list the
/// game's own controls render (ticket online-ui-art-and-controls-overhaul, S2b).
///
/// <para>
/// This class no longer draws anything. It knows which page is open, builds the tab row and the page's
/// rows through <see cref="OnlineUiPageBuilder"/>, and registers every control's action in the frame's
/// shared action table — the same pairing the IMGUI controls used to make inline (S5 moved the table up to
/// <see cref="OnlineUiOverlay"/>, because the player context menu registers in it too).
/// The shell's own chrome (its frame, its close control, its scroll) belongs to the surface, so nothing
/// here knows about pixels.
/// </para>
///
/// <para>
/// The tab row and the page dispatch stay in this file on purpose: the console page's removal is pinned
/// as exactly one tab per surviving page, in page order, and exactly one case per page here, and that
/// contract has to hold in the uGUI world exactly as it did in the IMGUI one.
/// </para>
/// </summary>
internal sealed class OnlineUiWindow
{
	private readonly OnlineUiWindowState _state = new();

	internal OnlineUiWindowState State => _state;

	/// <summary>
	/// The window's model for this frame, or null when the window is not shown. It is rebuilt every frame
	/// the window is open (the pages show live session facts, as their IMGUI rows did) and the actions are
	/// registered with it, so an intent always meets the registration that produced its control.
	/// </summary>
	internal OnlineUiWindowModel? Build(OnlineUiContext ctx, Dictionary<string, Action<OnlineUiIntent>> actions)
	{
		if (!_state.Visible || _state.Page != OnlineUiPage.Admin || !OnlineUiAdminDrawer.CanEdit(ctx))
		{
			_state.Templates = null;
		}

		if (!_state.Visible || _state.Page != OnlineUiPage.Worlds)
		{
			_state.PendingWorldAction = null;
		}

		if (!_state.Visible || _state.Page != OnlineUiPage.Preferences)
		{
			_state.PlayerColorPreview = null;
		}

		if (!_state.Visible)
		{
			// A closed window abandons the colour field's half-typed text with it: the field is rebuilt from
			// the stored colour when the window comes back, so the edit must not outlive the window that
			// started it (the model would otherwise show an edit nobody can see or finish).
			_state.PlayerColorInput = null;
			return null;
		}

		// The shell's own close control: the surface owns the button (it is chrome), this is what its
		// click means.
		actions[OnlineUiControlIds.WindowClose] = _ => _state.Visible = false;

		var page = new OnlineUiPageBuilder(ctx, actions);
		var registered = ctx.ModUi.Layouts;
		var layouts = registered.Where(item => !item.IsTab).ToArray();
		var selected = registered.FirstOrDefault(item => item.IsTab && item.TabKey == _state.ModTab);
		if (selected is null)
		{
			_state.ModTab = null;
		}
		if (selected is null && layouts.Length == 0 && _state.Page == OnlineUiPage.Mods)
		{
			_state.Page = OnlineUiPage.Preferences;
		}

		BuildTabs(page, layouts.Length > 0, registered, selected);
		switch (_state.Page)
		{
			case OnlineUiPage.Home:
				OnlineUiHomeDrawer.Build(ctx, page);
				break;
			case OnlineUiPage.Players:
				OnlineUiPlayersDrawer.Build(ctx, page);
				break;
			case OnlineUiPage.Network:
				OnlineUiNetworkDrawer.Build(ctx, page);
				break;
			case OnlineUiPage.Admin:
				OnlineUiAdminDrawer.Build(ctx, page);
				break;
			case OnlineUiPage.Worlds:
				OnlineUiWorldsDrawer.Build(ctx, page);
				break;
			case OnlineUiPage.Preferences:
				OnlineUiPreferencesDrawer.Build(ctx, page);
				break;
			case OnlineUiPage.Mods:
				page.ModSections(selected is null ? layouts : [selected]);
				break;
		}

		return new OnlineUiWindowModel(ctx.T("window.title"), page.Tabs, page.Rows)
		{
			ScrollPage = selected?.ScrollPage ?? "",
		};
	}

	private void BuildTabs(OnlineUiPageBuilder page, bool hasLayouts, IReadOnlyList<ModUiSection> registered, ModUiSection? selected)
	{
		BuildTab(page, OnlineUiPage.Home, "tab.home", page.T("tab.home"));
		BuildTab(page, OnlineUiPage.Players, "tab.players", page.T("tab.players"));
		BuildTab(page, OnlineUiPage.Network, "tab.network", page.T("tab.network"));
		BuildTab(page, OnlineUiPage.Admin, "tab.admin", page.T("tab.admin"));
		BuildTab(page, OnlineUiPage.Worlds, "tab.worlds", page.T("tab.worlds"));
		BuildTab(page, OnlineUiPage.Preferences, "tab.preferences", page.T("tab.preferences"));
		if (hasLayouts)
		{
			BuildTab(page, OnlineUiPage.Mods, "tab.mods", page.T("tab.mods"));
		}
		foreach (var tab in registered)
		{
			if (tab.IsTab)
			{
				page.Tab(tab.TabKey, page.T(tab.Title), _state.Page == OnlineUiPage.Mods && selected == tab,
					() => SelectTab(tab));
			}
		}
	}

	internal void SelectTab(ModUiSection tab)
	{
		_state.ModTab = tab.TabKey;
		_state.Page = OnlineUiPage.Mods;
		_state.Visible = true;
	}

	private void BuildTab(OnlineUiPageBuilder page, OnlineUiPage target, string id, string label) =>
		page.Tab(id, label, _state.Page == target && (target != OnlineUiPage.Mods || _state.ModTab is null), () =>
		{
			_state.ModTab = null;
			_state.Page = target;
		});
}
