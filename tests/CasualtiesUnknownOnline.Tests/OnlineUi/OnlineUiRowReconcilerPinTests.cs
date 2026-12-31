using System;
using Xunit;
using static CasualtiesUnknownOnline.Tests.OnlineUi.OnlineUiWindowSurfacePinTests;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

public sealed class OnlineUiRowReconcilerPinTests
{
	[Fact]
	public void TheRowsAreWrappedByTheRuntimesOwnRule() =>
		Assert.True(
			WrappedByTheRuntimeRule(Adapter("OnlineUiWindowView.cs"), Adapter("OnlineUiRowReconciler.cs")),
			"whether a row fits is the Runtime's rule (OnlineUiRowLayout), not a number invented in the adapter: the adapter consumes the answer");

	[Fact]
	public void AResetActionLetsItsSettingControlTakeTheRemainingWidth() =>
		Assert.True(
			ResetActionExpandsFirstControl(
				Read("runtime/OnlineUiRowModel.cs"),
				Adapter("OnlineUiWindowView.cs"),
				Adapter("OnlineUiPanelView.cs"),
				Adapter("OnlineUiRowReconciler.cs"),
				Adapter("OnlineUiControlView.cs")),
			"an ordinary setting control must keep the trailing edge when its reset button appears, in both window and panel surfaces");

	[Fact]
	public void ReplacedControlsLeaveTheCurrentLayoutBeforeDeferredDestruction()
	{
		var parts = Flatten(Adapter("OnlineUiSurfaceParts.cs"));
		Assert.Contains("view.SetActive(false); Object.Destroy(view);", parts, StringComparison.Ordinal);
		foreach (var type in new[] { "OnlineUiControlView.cs", "OnlineUiPanelView.cs" })
		{
			Assert.Contains("OnlineUiSurfaceParts.DestroyView(_root);", Adapter(type), StringComparison.Ordinal);
		}
		var row = Adapter("OnlineUiWindowRowView.cs");
		Assert.Contains("OnlineUiSurfaceParts.DestroyView(_container);", row, StringComparison.Ordinal);
		Assert.Contains("OnlineUiSurfaceParts.DestroyView(Lines[Lines.Count - 1]);", row, StringComparison.Ordinal);
		Assert.Contains("OnlineUiSurfaceParts.DestroyView(leftover.gameObject);", row, StringComparison.Ordinal);
	}

	[Fact]
	public void RemovedControlsAndNewLinesAreReconciledInModelOrder()
	{
		var source = Flatten(Adapter("OnlineUiRowReconciler.cs"));
		Assert.Contains("while (_rows.Count > rows.Count) { _rows[_rows.Count - 1].Destroy(); _rows.RemoveAt(_rows.Count - 1);", source, StringComparison.Ordinal);
		Assert.Contains("changed |= ApplyRow(_rows[index], rows[index], width, packInline, popup);", source, StringComparison.Ordinal);
		Assert.Contains("return gapChanged | row.DestroyElementsFrom(0);", source, StringComparison.Ordinal);
		Assert.Contains("changed |= row.DestroyElementsFrom(elements.Count);", source, StringComparison.Ordinal);
		Assert.Contains("foreach (var row in _rows) { foreach (var line in row.Lines) { line.transform.SetAsLastSibling(); } }", source, StringComparison.Ordinal);
	}

	public static TheoryData<string, string, string, string, string> Mutations => new()
	{
		{ nameof(TheRowsAreWrappedByTheRuntimesOwnRule), "adapter/OnlineUiRowReconciler.cs", "var lines = OnlineUiRowLayout.LineOf(wrapWidths, breaks, width, lineSpacing);", "new int[widths.Length]", "rows wrapped by no rule at all" },
		{ nameof(AResetActionLetsItsSettingControlTakeTheRemainingWidth), "runtime/OnlineUiRowModel.cs", "Elements = [.. Elements, button], HasSettingAction = true", "Elements = [.. Elements, button]", "a reset row that no longer advertises its trailing action" },
		{ nameof(AResetActionLetsItsSettingControlTakeTheRemainingWidth), "adapter/OnlineUiRowReconciler.cs", "(model.HasSettingAction && index == 0)", "false", "a control that no longer expands when its reset action appears" },
		{ nameof(AResetActionLetsItsSettingControlTakeTheRemainingWidth), "adapter/OnlineUiWindowView.cs", "_rows.Apply(model.Rows, ContentWidth, packInline: true, popup: _popup);", "false;", "the window skips current settings" },
		{ nameof(AResetActionLetsItsSettingControlTakeTheRemainingWidth), "adapter/OnlineUiPanelView.cs", "_rows.Apply(model.Rows, ContentWidth, packInline: false);", "false;", "the panel skips current settings" },
	};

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
		nameof(TheRowsAreWrappedByTheRuntimesOwnRule) => broken => WrappedByTheRuntimeRule(Adapter("OnlineUiWindowView.cs"), broken),
		nameof(AResetActionLetsItsSettingControlTakeTheRemainingWidth) => broken => ResetActionExpandsFirstControl(
			Is(broken, "record struct OnlineUiRowModel") ? broken : Read("runtime/OnlineUiRowModel.cs"),
			Is(broken, "internal sealed class OnlineUiWindowView") ? broken : Adapter("OnlineUiWindowView.cs"),
			Is(broken, "internal sealed class OnlineUiPanelView") ? broken : Adapter("OnlineUiPanelView.cs"),
			Is(broken, "internal sealed class OnlineUiRowReconciler") ? broken : Adapter("OnlineUiRowReconciler.cs"),
			Is(broken, "internal sealed class OnlineUiControlView") ? broken : Adapter("OnlineUiControlView.cs")),
		_ => throw new InvalidOperationException($"no matcher is registered for the pin `{pin}`"),
	};

	/// <summary>The wrap is the Runtime's rule — the fit and the model's own breaks together — against the
	/// content width the window declares: the band less the frame's padding and less the room the page's bar
	/// takes, because that room is not the rows' to lay out in.</summary>
	private static bool WrappedByTheRuntimeRule(string windowSource, string reconcilerSource)
	{
		var flat = Flatten(windowSource);

		return flat.Contains("internal const float ContentWidth = Width - (2f * Padding) - OnlineUiSettingsScrollbar.GutterWidth;", StringComparison.Ordinal)
			&& flat.Contains("new OnlineUiRowReconciler(content, _views, LineSpacing, GapHeight,", StringComparison.Ordinal)
			&& flat.Contains("_rows.Apply(model.Rows, ContentWidth, packInline: true, popup: _popup);", StringComparison.Ordinal)
			&& flat.Contains("_rows.Reorder();", StringComparison.Ordinal)
			&& Flatten(reconcilerSource).Contains("var lines = OnlineUiRowLayout.LineOf(wrapWidths, breaks, width, lineSpacing);", StringComparison.Ordinal);
	}

	private static bool ResetActionExpandsFirstControl(string rowSource, string windowSource, string panelSource,
		string reconcilerSource, string controlSource)
	{
		var row = Flatten(rowSource);
		var window = Flatten(windowSource);
		var panel = Flatten(panelSource);
		var control = Flatten(controlSource);

		return row.Contains("public bool HasSettingAction { get; init; }", StringComparison.Ordinal)
			&& row.Contains("Elements = [.. Elements, button], HasSettingAction = true", StringComparison.Ordinal)
			&& window.Contains("_rows.Apply(model.Rows, ContentWidth, packInline: true, popup: _popup);", StringComparison.Ordinal)
			&& panel.Contains("_rows.Apply(model.Rows, ContentWidth, packInline: false);", StringComparison.Ordinal)
			&& Flatten(reconcilerSource).Contains("AloneOnItsLine(lines, index) || (model.HasSettingAction && index == 0)", StringComparison.Ordinal)
			&& control.Contains("internal void Apply(OnlineUiElementModel element, bool fillsItsLine = false)", StringComparison.Ordinal)
			&& control.Contains("((fillsItsLine || element.NewLine) && OnlineUiControlSizing.FillsTheRow(element))", StringComparison.Ordinal);
	}
}
