using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

/// <summary>
/// The Online UI window family on the game's own surface (ticket online-ui-art-and-controls-overhaul,
/// S2b). S2a put the launcher on the game's own control and proved the mechanism; this pin set is what
/// holds the window that rode on it: the shell, the tab row and the six pages' controls are the game's
/// own row prefabs, the plugin builds a display list and dispatches what comes back, and the pixels are
/// put where the Runtime's own rules say.
///
/// <para>
/// Like S2a's set, every pin carries a mutation of the REAL source as its negative sample — the rows of
/// <see cref="Mutations"/> — so none of them can pass vacuously, and every anchor is matched after
/// comment-stripping and whitespace flattening, so indentation, line endings and a comment that merely
/// names an API cannot decide a result.
/// </para>
///
/// <para>
/// What these pins cannot see: a rendering. Whether the game's row prefab behaves when instantiated
/// ACTIVE, whether the layout groups produce the shape the IMGUI window had, and whether the result
/// looks like this game are the user's run.
/// </para>
/// </summary>
public sealed class OnlineUiWindowSurfacePinTests
{
	[Fact]
	public void TheWindowsControlsAreTheGamesOwnRowPrefabs() =>
		Assert.True(
			UsesTheGamesRowPrefabs(Adapter("OnlineUiControlFactory.cs"), Adapter("OnlineUiWindowView.cs")),
			"every control of the window must be the game's own row prefab, and the frame's art must be read from it — a hand-built look is the gap this overhaul exists to close");

	[Fact]
	public void TheWindowIsShownOnlyWhileTheFrameCarriesAModel() =>
		Assert.True(
			TheFrameDrivesVisibility(Adapter("OnlineUiSurfaceHost.cs")),
			"a null window in the frame means the window is closed: the surface must show and hide it from the frame, and keep polling its rect either way");

	[Fact]
	public void TheWindowHangsOnTheSameCanvasAsTheLauncher() =>
		Assert.True(
			CreatedUnderCuosCanvas(Adapter("OnlineUiSurfaceHost.cs")),
			"the window is created under CUO's own canvas root, next to the launcher — the canvas that is parented under the game's own");

	[Fact]
	public void TheRowsAreWrappedByTheRuntimesOwnRule() =>
		Assert.True(
			WrappedByTheRuntimeRule(Adapter("OnlineUiWindowView.cs")),
			"whether a row fits is the Runtime's rule (OnlineUiRowLayout), not a number invented in the adapter: the adapter consumes the answer");

	[Fact]
	public void AControlIsWrittenOnlyWhereItChanged() =>
		Assert.True(
			WritesOnlyChanges(Adapter("OnlineUiControlFields.cs"), Adapter("OnlineUiControlView.cs")),
			"a steady window must not dirty the canvas every frame: text, alignment, selected state and layout are written only when they differ");

	[Fact]
	public void ATextFieldIsNotOverwrittenWhileThePlayerTypes() =>
		Assert.True(
			LeavesAFocusedFieldAlone(Adapter("OnlineUiControlFields.cs")),
			"the model carries the value the plugin holds; writing it into a focused field would fight the caret and lose keystrokes");

	[Fact]
	public void EveryInteractiveControlReportsItsOwnId() =>
		Assert.True(
			ReportsTheCurrentId(Adapter("OnlineUiControlView.cs"), Adapter("OnlineUiControlFields.cs")),
			"a control reports the id it holds NOW, not the one it was built with: a row is reused when a page or a roster changes, and a stale id would fire another member's action — and a model that gives a control no id (the colour picker's preview block) must report nothing at all");

	[Fact]
	public void ThePointerFactIsPolledFromTheWindowsRect() =>
		Assert.True(
			PollsTheWindowsRect(Adapter("OnlineUiWindowView.cs")),
			"the window's own rect is the surface's fact, and it is polled: an in-world right-click inside the window belongs to the UI, and uGUI's callbacks fire on movement only");

	[Fact]
	public void TheWindowStopsTheWorldBehindItFromBeingClicked() =>
		Assert.True(
			TheFrameSwallowsThePointer(Adapter("OnlineUiWindowView.cs")),
			"the frame's image is a raycast target: a click inside the window must land on CUO's surface and never fall through to the world");

	[Fact]
	public void TheTitleBarDragsTheWindow() =>
		Assert.True(
			TheTitleBarDrags(Adapter("OnlineUiWindowView.cs"), Adapter("OnlineUiWindowDragHandler.cs")),
			"the IMGUI window was draggable and the uGUI one must be too, or a player cannot move the window off the HUD");

	[Fact]
	public void ThePluginDispatchesEveryIntentKind() =>
		Assert.True(
			DispatchesEveryIntentKind(Plugin("OnlineUiSurfaceCoordinator.cs")),
			"every intent kind the surface can report must reach the action table — an unhandled kind is a control that silently does nothing");

	/// <summary>
	/// A control's size is the LAYOUT's and the ENGINE's, never the game's authored rect: the page declares one
	/// control height, the model declares a width floor, and the engine measures the rest from the control's own
	/// content. The game's rows are authored for its own full-width screen — taking their size is what made the
	/// first cut's buttons as tall as the game's own rows and its English captions run past their buttons.
	/// </summary>
	[Fact]
	public void AControlIsSizedByTheLayoutAndTheEngine() =>
		Assert.True(
			SizesComeFromTheLayoutAndTheEngine(
				Adapter("OnlineUiControlView.cs"),
				Adapter("OnlineUiControlSizing.cs"),
				Adapter("OnlineUiControlFactory.cs")),
			"a control must take the layout's height and the engine's measured width; the game's own authored sizeDelta belongs to the game's own screen");

	[Fact]
	public void AResetActionLetsItsSettingControlTakeTheRemainingWidth() =>
		Assert.True(
			ResetActionExpandsFirstControl(
				Runtime("OnlineUiRowModel.cs"),
				Adapter("OnlineUiWindowView.cs"),
				Adapter("OnlineUiPanelView.cs"),
				Adapter("OnlineUiControlView.cs")),
			"an ordinary setting control must keep the trailing edge when its reset button appears, in both window and panel surfaces");

	[Fact]
	public void AnIntentForAControlTheWindowNoLongerOffersIsDropped() =>
		Assert.True(
			DropsIntentsForGoneControls(Plugin("OnlineUiOverlay.cs"), Plugin("OnlineUiSurfaceCoordinator.cs")),
			"an intent whose id is no longer in the frame's model is dropped and logged: the control the player clicked is gone, and the click must not be applied to whatever took its place");

	[Fact]
	public void TheCloseControlIsTheShellsAndItsMeaningIsThePlugins() =>
		Assert.True(
			ClosesThroughTheSharedId(Plugin("OnlineUiWindow.cs"), Adapter("OnlineUiWindowView.cs")),
			"the close button is chrome (the surface builds it) and its meaning is an action (the plugin registers it) — both halves must address the same id");

	[Fact]
	public void ATabSwitchResetsTheSharedScrollOnce() => Assert.True(ResetsScrollOnSwitch(Adapter("OnlineUiWindowView.cs")));

	public static TheoryData<string, string, string, string, string> Mutations => new()
	{
		{ nameof(ATabSwitchResetsTheSharedScrollOnce), "adapter/OnlineUiWindowView.cs", "tabs[index].Selected && _activeTab != tabs[index].Id", "tabs[index].Selected", "a scroll view forced back to the top every frame" },
		{ nameof(TheWindowsControlsAreTheGamesOwnRowPrefabs), "adapter/OnlineUiControlFactory.cs", "\"Special/GameSettingBool\"", "\"Special/GameSettingNonexistent\"", "a hand-built checkbox instead of the game's row" },
		{ nameof(TheWindowsControlsAreTheGamesOwnRowPrefabs), "adapter/OnlineUiWindowView.cs", "OnlineUiControlFactory.ReadRowTemplate(root.transform, out var typography", "OnlineUiControlFactory.ReadNoTemplate(out var typography", "a frame whose art and typography are guessed" },
		{ nameof(TheWindowIsShownOnlyWhileTheFrameCarriesAModel), "adapter/OnlineUiSurfaceHost.cs", "_window.SetVisible(frame.Window is not null);", "_window.SetVisible(true);", "a window that never closes" },
		{ nameof(TheWindowIsShownOnlyWhileTheFrameCarriesAModel), "adapter/OnlineUiSurfaceHost.cs", "_window.PollPointer(_intents);", "// poll removed", "a window whose pointer fact never reaches the plugin" },
		{ nameof(TheWindowHangsOnTheSameCanvasAsTheLauncher), "adapter/OnlineUiSurfaceHost.cs", "_window = OnlineUiWindowView.Create(root.transform, _log, ReportIntent);", "_window = null;", "a window that is never built on CUO's canvas" },
		{ nameof(TheRowsAreWrappedByTheRuntimesOwnRule), "adapter/OnlineUiWindowView.cs", "var lines = OnlineUiRowLayout.LineOf(row.WrapWidths(model, widths), breaks, ContentWidth, LineSpacing);", "new int[widths.Length]", "rows wrapped by no rule at all" },
		{ nameof(AControlIsWrittenOnlyWhereItChanged), "adapter/OnlineUiControlFields.cs", "if (kindChanged || _text != element.Text || _textAlignment != element.TextAlignment)", "if (true)", "a control rewritten every frame" },
		{ nameof(AControlIsWrittenOnlyWhereItChanged), "adapter/OnlineUiControlFields.cs", "dropdown.Hide();", "", "a popup still offering indices from the previous options" },
		{ nameof(ATextFieldIsNotOverwrittenWhileThePlayerTypes), "adapter/OnlineUiControlFields.cs", "if (!input.isFocused && input.text != element.Value)", "if (input.text != element.Value)", "a field that overwrites the caret while the player types" },
		{ nameof(EveryInteractiveControlReportsItsOwnId), "adapter/OnlineUiControlView.cs", "OnlineUiIntentKind.ControlToggled, _id, Flag: value", "OnlineUiIntentKind.ControlToggled, \"\", Flag: value", "a toggle whose click cannot be attributed" },
		{ nameof(EveryInteractiveControlReportsItsOwnId), "adapter/OnlineUiControlView.cs", "OnlineUiIntentKind.ControlCommitted, _id, Text: text", "OnlineUiIntentKind.ControlCommitted, \"\", Text: text", "a committed number whose field cannot be attributed" },
		{ nameof(ThePointerFactIsPolledFromTheWindowsRect), "adapter/OnlineUiWindowView.cs", "RectTransformUtility.RectangleContainsScreenPoint(_rect, Input.mousePosition, camera)", "true", "a pointer fact that never asks the pointer" },
		{ nameof(TheWindowStopsTheWorldBehindItFromBeingClicked), "adapter/OnlineUiWindowView.cs", "panel.raycastTarget = true;", "panel.raycastTarget = false;", "a frame that lets clicks fall through to the world" },
		{ nameof(TheTitleBarDragsTheWindow), "adapter/OnlineUiWindowDragHandler.cs", "var position = _target.anchoredPosition + (eventData.delta / scale);", "var position = _target.anchoredPosition + Vector2.zero;", "a title bar that does not drag" },
		{ nameof(ThePluginDispatchesEveryIntentKind), "plugin/OnlineUiSurfaceCoordinator.cs", "case OnlineUiIntentKind.ControlEdited:", "case OnlineUiIntentKind.ControlInvoked:", "an intent kind the plugin silently drops" },
		{ nameof(AControlIsSizedByTheLayoutAndTheEngine), "adapter/OnlineUiControlView.cs", "(fillsItsLine || element.NewLine) && OnlineUiControlSizing.FillsTheRow(element)", "OnlineUiControlSizing.FillsTheRow(element)", "a control that takes the whole line even when it shares one" },
		{ nameof(AResetActionLetsItsSettingControlTakeTheRemainingWidth), "runtime/OnlineUiRowModel.cs", "Elements = [.. Elements, button], HasSettingAction = true", "Elements = [.. Elements, button]", "a reset row that no longer advertises its trailing action" },
		{ nameof(AResetActionLetsItsSettingControlTakeTheRemainingWidth), "adapter/OnlineUiWindowView.cs", "(model.HasSettingAction && index == 0)", "false", "a window control that no longer expands when its reset action appears" },
		{ nameof(AResetActionLetsItsSettingControlTakeTheRemainingWidth), "adapter/OnlineUiPanelView.cs", "(model.HasSettingAction && index == 0)", "false", "a panel control that no longer expands when its reset action appears" },
		{ nameof(AControlIsSizedByTheLayoutAndTheEngine), "adapter/OnlineUiControlFactory.cs", "group.childForceExpandWidth = false;", "group.childForceExpandWidth = true;", "a content group that stretches its caption instead of measuring it" },
		{ nameof(AControlIsSizedByTheLayoutAndTheEngine), "adapter/OnlineUiControlSizing.cs", "OnlineUiControlBox.EffectiveWidth(WithMinimum(element.Width), 0f)", "OnlineUiControlBox.EffectiveWidth(element.Width, 0f)", "a field with no floor under it, which a model that declares no width would size at zero" },
		{ nameof(AnIntentForAControlTheWindowNoLongerOffersIsDropped), "plugin/OnlineUiOverlay.cs", "if (!_actions.TryGetValue(intent.ControlId, out var action))", "if (false)", "an intent applied without checking that its control still exists" },
		{ nameof(TheCloseControlIsTheShellsAndItsMeaningIsThePlugins), "plugin/OnlineUiWindow.cs", "actions[OnlineUiControlIds.WindowClose] = _ => _state.Visible = false;", "actions[\"window.dismiss\"] = _ => _state.Visible = false;", "a close control whose two halves disagree about its id" },
	};

	/// <summary>
	/// Every pin of this class, against a broken source: the anchor must be in the real file (so a text
	/// drift cannot turn the sample into a tautology), the replacement must change it, and the pin's own
	/// matcher must then be false.
	/// </summary>
	[Theory]
	[MemberData(nameof(Mutations))]
	public void EveryPinRejectsItsMutation(string pin, string file, string anchor, string replacement, string why)
	{
		var source = Read(file);
		Assert.True(
			source.Contains(anchor, StringComparison.Ordinal),
			$"{pin}: the mutation anchor `{anchor}` is not in {file} — re-anchor this mutation before trusting it");

		var broken = source.Replace(anchor, replacement);
		Assert.NotEqual(source, broken);
		Assert.False(Matcher(pin)(broken), $"{pin}: {why}");
	}

	private static Func<string, bool> Matcher(string pin) => pin switch
	{
		nameof(ATabSwitchResetsTheSharedScrollOnce) => ResetsScrollOnSwitch,
		// Two mutation rows point at this pin — one for the factory, one for the window view — while the
		// matcher has two slots, so the broken source is routed by the type it declares: feeding a mutated
		// window view into the factory slot would make the row pass on the wrong clause instead of the one it
		// claims to control (the hole the S5 review found, kept closed here).
		nameof(TheWindowsControlsAreTheGamesOwnRowPrefabs) => broken => broken.Contains("internal static class OnlineUiControlFactory", StringComparison.Ordinal)
			? UsesTheGamesRowPrefabs(broken, Adapter("OnlineUiWindowView.cs"))
			: UsesTheGamesRowPrefabs(Adapter("OnlineUiControlFactory.cs"), broken),
		nameof(TheWindowIsShownOnlyWhileTheFrameCarriesAModel) => TheFrameDrivesVisibility,
		nameof(TheWindowHangsOnTheSameCanvasAsTheLauncher) => CreatedUnderCuosCanvas,
		nameof(TheRowsAreWrappedByTheRuntimesOwnRule) => WrappedByTheRuntimeRule,
		// The value writes moved to the fields type (ticket online-ui-paired-controls-and-page-scroll); the
		// layout comparison stayed with the view. A broken source is routed by the type it declares.
		nameof(AControlIsWrittenOnlyWhereItChanged) => broken => WritesOnlyChanges(
			Is(broken, "internal sealed class OnlineUiControlFields") ? broken : Adapter("OnlineUiControlFields.cs"),
			Adapter("OnlineUiControlView.cs")),
		nameof(ATextFieldIsNotOverwrittenWhileThePlayerTypes) => LeavesAFocusedFieldAlone,
		nameof(EveryInteractiveControlReportsItsOwnId) => broken => ReportsTheCurrentId(
			Is(broken, "internal sealed class OnlineUiControlFields") ? Adapter("OnlineUiControlView.cs") : broken,
			Is(broken, "internal sealed class OnlineUiControlFields") ? broken : Adapter("OnlineUiControlFields.cs")),
		nameof(ThePointerFactIsPolledFromTheWindowsRect) => PollsTheWindowsRect,
		nameof(TheWindowStopsTheWorldBehindItFromBeingClicked) => TheFrameSwallowsThePointer,
		nameof(TheTitleBarDragsTheWindow) => broken => TheTitleBarDrags(Adapter("OnlineUiWindowView.cs"), broken),
		nameof(AControlIsSizedByTheLayoutAndTheEngine) => broken => SizesComeFromTheLayoutAndTheEngine(
			Is(broken, "internal sealed class OnlineUiControlView") ? broken : Adapter("OnlineUiControlView.cs"),
			Is(broken, "internal static class OnlineUiControlSizing") ? broken : Adapter("OnlineUiControlSizing.cs"),
			Is(broken, "internal static class OnlineUiControlFactory") ? broken : Adapter("OnlineUiControlFactory.cs")),
		nameof(AResetActionLetsItsSettingControlTakeTheRemainingWidth) => broken => ResetActionExpandsFirstControl(
			Is(broken, "record struct OnlineUiRowModel") ? broken : Runtime("OnlineUiRowModel.cs"),
			Is(broken, "internal sealed class OnlineUiWindowView") ? broken : Adapter("OnlineUiWindowView.cs"),
			Is(broken, "internal sealed class OnlineUiPanelView") ? broken : Adapter("OnlineUiPanelView.cs"),
			Is(broken, "internal sealed class OnlineUiControlView") ? broken : Adapter("OnlineUiControlView.cs")),
		nameof(ThePluginDispatchesEveryIntentKind) => DispatchesEveryIntentKind,
		nameof(AnIntentForAControlTheWindowNoLongerOffersIsDropped) => broken => DropsIntentsForGoneControls(broken, Plugin("OnlineUiSurfaceCoordinator.cs")),
		nameof(TheCloseControlIsTheShellsAndItsMeaningIsThePlugins) => broken => ClosesThroughTheSharedId(broken, Adapter("OnlineUiWindowView.cs")),
		_ => throw new InvalidOperationException($"no matcher is registered for the pin `{pin}`"),
	};

	private static bool ResetsScrollOnSwitch(string source) => Flatten(source).Contains(
		"if (tabs[index].Selected && _activeTab != tabs[index].Id) { _activeTab = tabs[index].Id; _scroll.StopMovement(); _content.anchoredPosition = Vector2.zero; }",
		StringComparison.Ordinal);

	/// <summary>The game's own row prefabs, one per kind, and the frame's art read from the same family — the
	/// reader moved into the factory in S5, because a panel reads the same template for its own frame.</summary>
	private static bool UsesTheGamesRowPrefabs(string controlSource, string windowSource)
	{
		var flat = Flatten(controlSource);

		return flat.Contains("internal const string ButtonRowPrefabPath = \"Special/GameSettingLanguage\";", StringComparison.Ordinal)
			&& flat.Contains("OnlineUiElementKind.Toggle => \"Special/GameSettingBool\",", StringComparison.Ordinal)
			&& flat.Contains("OnlineUiElementKind.Dropdown => \"Special/GameSettingDropdown\",", StringComparison.Ordinal)
			&& flat.Contains("OnlineUiElementKind.TextField => \"Special/GameSettingInt\",", StringComparison.Ordinal)
			&& flat.Contains("OnlineUiElementKind.Slider => \"Special/GameSettingFloat\",", StringComparison.Ordinal)
			&& Flatten(windowSource).Contains("OnlineUiControlFactory.ReadRowTemplate(root.transform, out var typography", StringComparison.Ordinal);
	}

	/// <summary>The frame is the only thing that opens and closes the window, and its rect is polled even
	/// while it is closed.</summary>
	private static bool TheFrameDrivesVisibility(string hostSource)
	{
		var flat = Flatten(hostSource);

		return flat.Contains("_window.SetVisible(frame.Window is not null);", StringComparison.Ordinal)
			&& flat.Contains("_window.Apply(model);", StringComparison.Ordinal)
			&& flat.Contains("_window.PollPointer(_intents);", StringComparison.Ordinal);
	}

	private static bool CreatedUnderCuosCanvas(string hostSource) =>
		Flatten(hostSource).Contains(
			"_window = OnlineUiWindowView.Create(root.transform, _log, ReportIntent);",
			StringComparison.Ordinal);

	/// <summary>The wrap is the Runtime's rule — the fit and the model's own breaks together — against the
	/// content width the window declares: the band less the frame's padding and less the room the page's bar
	/// takes, because that room is not the rows' to lay out in.</summary>
	private static bool WrappedByTheRuntimeRule(string windowSource)
	{
		var flat = Flatten(windowSource);

		return flat.Contains("internal const float ContentWidth = Width - (2f * Padding) - OnlineUiSettingsScrollbar.GutterWidth;", StringComparison.Ordinal)
			&& flat.Contains("var lines = OnlineUiRowLayout.LineOf(row.WrapWidths(model, widths), breaks, ContentWidth, LineSpacing);", StringComparison.Ordinal);
	}

	/// <summary>Every write of a control's own state is behind a comparison: a steady frame must not dirty the
	/// layout. The width is the exception the rework introduced — it is written by the row's geometry every
	/// frame, and the comparison is on the LayoutElement there.</summary>
	private static bool WritesOnlyChanges(string fieldsSource, string viewSource)
	{
		var fields = Flatten(fieldsSource);

		return fields.Contains("if (kindChanged || _text != element.Text || _textAlignment != element.TextAlignment)", StringComparison.Ordinal)
			&& fields.Contains("if (kindChanged || _selected != element.Selected)", StringComparison.Ordinal)
			&& fields.Contains("if (dropdown.IsExpanded) { dropdown.Hide(); } dropdown.ClearOptions();", StringComparison.Ordinal)
			&& Flatten(viewSource).Contains("if (!_layout.flexibleWidth.Equals(flexible))", StringComparison.Ordinal);
	}

	private static bool LeavesAFocusedFieldAlone(string fieldsSource)
	{
		var flat = Flatten(fieldsSource);

		return flat.Contains("if (!input.isFocused && input.text != element.Value)", StringComparison.Ordinal)
			&& flat.Contains("input.SetTextWithoutNotify(element.Value);", StringComparison.Ordinal);
	}

	/// <summary>Every listener reports the view's CURRENT id and the value the control now holds, and a
	/// control whose element carries no id reports nothing: there is no action it could belong to. The two
	/// doors a value comes through — the drag (the view's own slider listener) and the typed commit (the
	/// fields type) — both carry the id the element holds NOW.</summary>
	private static bool ReportsTheCurrentId(string controlSource, string fieldsSource)
	{
		var flat = Flatten(controlSource);
		var fields = Flatten(fieldsSource);

		return flat.Contains("if (_id.Length > 0)", StringComparison.Ordinal)
			&& flat.Contains(
				"_report(new OnlineUiIntent(OnlineUiIntentKind.ControlInvoked, _id));",
				StringComparison.Ordinal)
			&& flat.Contains(
				"_report(new OnlineUiIntent(OnlineUiIntentKind.ControlToggled, _id, Flag: value)));",
				StringComparison.Ordinal)
			&& flat.Contains(
				"_report(new OnlineUiIntent(OnlineUiIntentKind.ControlSelected, _id, Index: index)));",
				StringComparison.Ordinal)
			&& flat.Contains(
				"_report(new OnlineUiIntent(OnlineUiIntentKind.ControlChanged, _id, Number: value)));",
				StringComparison.Ordinal)
			&& flat.Contains(
				"_report(new OnlineUiIntent(OnlineUiIntentKind.ControlEdited, _id, Text: text)));",
				StringComparison.Ordinal)
			&& flat.Contains(
				"_report(new OnlineUiIntent(OnlineUiIntentKind.ControlCommitted, _id, Text: text));",
				StringComparison.Ordinal)
			&& fields.Contains("internal void ReturnToModel()", StringComparison.Ordinal);
	}

	private static bool PollsTheWindowsRect(string windowSource)
	{
		var flat = Flatten(windowSource);

		return flat.Contains("var hovered = _root.activeInHierarchy", StringComparison.Ordinal)
			&& flat.Contains(
				"&& RectTransformUtility.RectangleContainsScreenPoint(_rect, Input.mousePosition, camera);",
				StringComparison.Ordinal)
			&& flat.Contains(
				"hovered ? OnlineUiIntentKind.WindowHoverEntered : OnlineUiIntentKind.WindowHoverLeft",
				StringComparison.Ordinal)
			&& flat.Contains("if (hovered == _hovered) { return; }", StringComparison.Ordinal);
	}

	private static bool TheFrameSwallowsThePointer(string windowSource) =>
		Flatten(windowSource).Contains("panel.raycastTarget = true;", StringComparison.Ordinal);

	private static bool TheTitleBarDrags(string windowSource, string handlerSource)
	{
		var flat = Flatten(windowSource);

		return flat.Contains("titleBar.gameObject.AddComponent<OnlineUiWindowDragHandler>().Bind(rect);", StringComparison.Ordinal)
			&& Flatten(handlerSource).Contains("var position = _target.anchoredPosition + (eventData.delta / scale);", StringComparison.Ordinal)
			&& Flatten(handlerSource).Contains("OnlineUiWindowDrag.Clamp(", StringComparison.Ordinal)
			&& Flatten(handlerSource).Contains("_target.anchoredPosition = position;", StringComparison.Ordinal);
	}

	/// <summary>
	/// Every member of <see cref="OnlineUiIntentKind"/> — enumerated from the enum itself, never listed by
	/// hand — must appear as a case label in the plugin's drain, and the control kinds must reach the
	/// action table. A further kind added to the vocabulary therefore fails here instead of being dropped
	/// silently at runtime, and a kind this test does not know about cannot be forgotten.
	/// </summary>
	private static bool DispatchesEveryIntentKind(string coordinatorSource)
	{
		var flat = Flatten(coordinatorSource);

		foreach (var kind in Enum.GetValues(typeof(OnlineUiIntentKind)).Cast<OnlineUiIntentKind>())
		{
			if (!flat.Contains($"case OnlineUiIntentKind.{kind}:", StringComparison.Ordinal))
			{
				return false;
			}
		}

		return flat.Contains("ApplyControlIntent(intent);", StringComparison.Ordinal);
	}

	/// <summary>Whether a source is the file a mutation row says it is — the routing a pin with more than one
	/// file needs, since only one side of it is the broken one.</summary>
	private static bool Is(string source, string declaration) => source.Contains(declaration, StringComparison.Ordinal);

	/// <summary>A control's height is the layout's own and its width is DECLARED — the model's hint under the
	/// caption's own measured text — and never measured from the control's own content, which reports the box a
	/// layout group just wrote (the feedback the acceptance pass of batch 20261001-k caught). The width rule
	/// itself lives with every other width of this surface (<c>OnlineUiControlSizing</c>), so the wrap the window
	/// asks and the width an element is laid out at are one answer.</summary>
	private static bool SizesComeFromTheLayoutAndTheEngine(string controlSource, string sizingSource, string factorySource)
	{
		var flat = Flatten(controlSource);
		var sizing = Flatten(sizingSource);
		var factory = Flatten(factorySource);

		return flat.Contains("_layout.preferredHeight = OnlineUiWindowLayout.ControlHeight;", StringComparison.Ordinal)
			&& flat.Contains("(fillsItsLine || element.NewLine) && OnlineUiControlSizing.FillsTheRow(element)", StringComparison.Ordinal)
			&& flat.Contains("OnlineUiControlSizing.EffectiveWidth(element, _caption, _typography.Size, _controlAuthoredWidth);", StringComparison.Ordinal)
			&& sizing.Contains("OnlineUiControlBox.CaptionedWidth(element.Width, CaptionTextWidthOrZero(caption), 2f * typographySize)", StringComparison.Ordinal)
			&& sizing.Contains("OnlineUiControlBox.EffectiveWidth(WithMinimum(element.Width), 0f)", StringComparison.Ordinal)
			&& factory.Contains("AddContentGroup(root, InnerPaddingOf(root, rect, prefab));", StringComparison.Ordinal)
			&& factory.Contains("group.childForceExpandWidth = false;", StringComparison.Ordinal)
			&& !flat.Contains("LayoutUtility.GetPreferredSize(_rect", StringComparison.Ordinal)
			&& !flat.Contains("_rect.sizeDelta.y", StringComparison.Ordinal);
	}

	private static bool ResetActionExpandsFirstControl(string rowSource, string windowSource, string panelSource, string controlSource)
	{
		var row = Flatten(rowSource);
		var window = Flatten(windowSource);
		var panel = Flatten(panelSource);
		var control = Flatten(controlSource);

		return row.Contains("public bool HasSettingAction { get; init; }", StringComparison.Ordinal)
			&& row.Contains("Elements = [.. Elements, button], HasSettingAction = true", StringComparison.Ordinal)
			&& window.Contains("AloneOnItsLine(lines, index) || (model.HasSettingAction && index == 0)", StringComparison.Ordinal)
			&& panel.Contains("AloneOnItsLine(lines, index) || (model.HasSettingAction && index == 0)", StringComparison.Ordinal)
			&& control.Contains("internal void Apply(OnlineUiElementModel element, bool fillsItsLine = false)", StringComparison.Ordinal)
			&& control.Contains("((fillsItsLine || element.NewLine) && OnlineUiControlSizing.FillsTheRow(element))", StringComparison.Ordinal);
	}

	private static bool DropsIntentsForGoneControls(string overlaySource, string coordinatorSource)
	{
		// S5 moved the action table up to the overlay, because the two panels register in it as well: the
		// window's "is this control still offered" check is the table's own lookup now.
		var flat = Flatten(overlaySource);

		return flat.Contains("if (!_actions.TryGetValue(intent.ControlId, out var action))", StringComparison.Ordinal)
			&& flat.Contains("{ return false; } action(intent);", StringComparison.Ordinal)
			&& Flatten(coordinatorSource).Contains("if (_onlineUi.Apply(intent)) { return; } _log.LogInformation(", StringComparison.Ordinal);
	}

	private static bool ClosesThroughTheSharedId(string windowSource, string windowViewSource)
	{
		var flat = Flatten(windowSource);
		var view = Flatten(windowViewSource);

		return flat.Contains("actions[OnlineUiControlIds.WindowClose] = _ => _state.Visible = false;", StringComparison.Ordinal)
			&& view.Contains("OnlineUiElementModel.Button(OnlineUiControlIds.WindowClose, CloseCaption, CloseWidth)", StringComparison.Ordinal);
	}

	private static string Read(string file)
	{
		var separator = file.IndexOf('/');
		Assert.True(separator > 0, $"the mutation's file `{file}` must be written as `<tree>/<name>.cs`");
		var tree = file.Substring(0, separator);
		var name = file.Substring(separator + 1);
		return tree switch
		{
			"plugin" => Plugin(name),
			"adapter" => Adapter(name),
			"runtime" => Runtime(name),
			_ => throw new InvalidOperationException($"unknown tree `{tree}` in `{file}`"),
		};
	}

	internal static string Plugin(string fileName) => ReadNormalised(Path.Combine(PluginDirectory, fileName));

	private static string Adapter(string fileName) => ReadNormalised(Path.Combine(GameAdapterDirectory, "OnlineUi", fileName));

	private static string Runtime(string fileName) => ReadNormalised(Path.Combine(RuntimeDirectory, "OnlineUi", fileName));

	/// <summary>Comments cut and whitespace collapsed, so indentation and line endings cannot decide a
	/// pin; the file is read with its line endings normalised for the same reason (<c>dotnet format</c>
	/// rewrites the tree to CRLF).</summary>
	internal static string Flatten(string source) =>
		string.Join(" ", StripComments(source).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

	private static string StripComments(string source)
	{
		var kept = new List<string>();
		var inBlock = false;
		foreach (var line in source.Split('\n'))
		{
			var text = line;
			if (inBlock)
			{
				var end = text.IndexOf("*/", StringComparison.Ordinal);
				if (end < 0)
				{
					kept.Add(string.Empty);
					continue;
				}

				text = text.Substring(end + 2);
				inBlock = false;
			}

			var block = text.IndexOf("/*", StringComparison.Ordinal);
			var lineComment = text.IndexOf("//", StringComparison.Ordinal);
			if (block >= 0 && (lineComment < 0 || block < lineComment))
			{
				kept.Add(text.Substring(0, block));
				if (text.IndexOf("*/", block, StringComparison.Ordinal) < 0)
				{
					inBlock = true;
				}

				continue;
			}

			kept.Add(lineComment < 0 ? text : text.Substring(0, lineComment));
		}

		return string.Join("\n", kept);
	}

	private static string ReadNormalised(string path) => File.ReadAllText(path).Replace("\r\n", "\n");

	private static string GameAdapterDirectory =>
		Path.Combine(FindRepositoryRoot(), "src", "CasualtiesUnknownOnline.GameAdapter");

	private static string PluginDirectory =>
		Path.Combine(FindRepositoryRoot(), "src", "CasualtiesUnknownOnline.Plugin");

	private static string RuntimeDirectory =>
		Path.Combine(FindRepositoryRoot(), "src", "CasualtiesUnknownOnline.Runtime");

	private static string FindRepositoryRoot()
	{
		var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CasualtiesUnknownOnline.slnx")))
		{
			directory = directory.Parent;
		}

		if (directory is null)
		{
			throw new InvalidOperationException("could not locate repository root (CasualtiesUnknownOnline.slnx)");
		}

		return directory.FullName;
	}
}
