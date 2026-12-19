using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

/// <summary>
/// The paired control of a page (ticket online-ui-paired-controls-and-page-scroll, S3): a row whose NAME is
/// on one line and whose control — a slider, with the editable value bound to the same number — is on the
/// next. A one-line label/control pair uses the label's remaining row width so its control ends at that
/// row's trailing inset; rows do not share a page-wide label column.
///
/// <para>
/// The shape is the user's ask of 2026-10-15 in their own words: a slider row read as
/// <c>背负重量系数 [slider] 0.80</c> with the control right-aligned against a label of any length, and
/// "this kind of paired control could be made into a template: the name on the first line, the slider and the
/// value on the second; squeezing it onto one line is not pretty, and when the names differ in length it
/// looks ragged".
/// </para>
///
/// <para>
/// Every pin carries a mutation of the REAL source as its negative sample, and the anchors are matched after
/// comment-stripping and whitespace flattening, so indentation, line endings and a comment that merely names
/// an API cannot decide a result. What no pin here can see is a rendering: whether the two lines read as one
/// control on screen is the acceptance run's. The settings scrollbar binding is covered by
/// <see cref="OnlineUiDropdownErgonomicsPinTests"/>; slider geometry by <see cref="OnlineUiSliderInteriorPinTests"/>.
/// </para>
/// </summary>
public sealed class OnlineUiPairedControlPinTests
{
	[Fact]
	public void APairedControlCarriesItsNameOnItsOwnLine() =>
		Assert.True(
			PairedIsTwoLines(
				Runtime("OnlineUiElementModel.cs"),
				Runtime("OnlineUiRowLayout.cs"),
				Adapter("OnlineUiWindowView.cs"),
				Adapter("OnlineUiRowGeometry.cs"),
				Plugin("OnlineUiPageBuilder.cs")),
			"a paired control is a row of TWO lines — the name above, the slider and its value below — so the model carries the break, the Runtime's wrap honours it and the adapter stacks the row");

	[Fact]
	public void LabeledControlsAlignToRowEnd() =>
		Assert.True(
			LabelsExpandAndControlsUseTrailingInset(
				Adapter("OnlineUiWindowRowView.cs"),
				Adapter("OnlineUiRowGeometry.cs"),
				Adapter("OnlineUiWindowView.cs"),
				Adapter("OnlineUiPanelView.cs")),
			"a labeled row expands its label and places the associated control against that row's trailing inset, without a page-wide label column");

	[Fact]
	public void APairedRowOwnsTheLineItsControlWasSentTo() =>
		Assert.True(
			PairedRowOwnsItsLine(
				Runtime("OnlineUiRowLayout.cs"),
				Adapter("OnlineUiRowGeometry.cs"),
				Adapter("OnlineUiControlView.cs"),
				Adapter("OnlineUiWindowRowView.cs"),
				Adapter("OnlineUiWindowView.cs"),
				Adapter("OnlineUiPanelView.cs")),
			"the row the model sent its control to takes that line WHOLE — the Runtime's own rule says which element holds a line, the row's box is flexible and its control takes what the line has left, and the elements the model put beside the control are laid out INSIDE that row: the acceptance reading of batch `20261015-c` is a paired row 132 units wide inside a 984-unit page with its value field drawn outside it");

	[Fact]
	public void ARowsWidthIsDeclaredRatherThanRebuilt() =>
		Assert.True(
			WidthsAreDeclaredNotRebuilt(
				Adapter("OnlineUiWindowView.cs"),
				Adapter("OnlineUiPanelView.cs"),
				Adapter("OnlineUiControlView.cs"),
				Adapter("OnlineUiRowGeometry.cs")),
			"a row's width is DECLARED to the engine — the row that owns its line is flexible and inline labels use the remaining row width — so no pass forces the page's layout to be rebuilt for the rows to take their width");

	public static TheoryData<string, string, string, string, string> Mutations => new()
	{
		{ nameof(APairedControlCarriesItsNameOnItsOwnLine), "runtime/OnlineUiElementModel.cs", "control with { NewLine = true },", "control,", "a paired row whose two halves never ask for their own lines" },
		{ nameof(APairedControlCarriesItsNameOnItsOwnLine), "runtime/OnlineUiRowLayout.cs", "if (index > 0 && index < newLine.Count && newLine[index] && fitted[index] + shift <= previous)", "if (false)", "a wrap that ignores the model's own breaks, which is the one-line row the user rejected" },
		{ nameof(APairedControlCarriesItsNameOnItsOwnLine), "runtime/OnlineUiRowLayout.cs", "lines[index] = fitted[index] + shift;", "lines[index] = fitted[index];", "a break that moves its own element down but leaves every element after it behind, so a row's lines collide" },
		{ nameof(APairedControlCarriesItsNameOnItsOwnLine), "adapter/OnlineUiWindowView.cs", "var lines = OnlineUiRowLayout.LineOf(row.WrapWidths(model, widths), breaks, ContentWidth, LineSpacing);", "var lines = OnlineUiRowLayout.LineOf(row.WrapWidths(model, widths), ContentWidth, LineSpacing);", "a page that wraps by the fit alone, which puts the name and its control back on one line" },
		{ nameof(APairedControlCarriesItsNameOnItsOwnLine), "adapter/OnlineUiRowGeometry.cs", "LayOutControlRow(root, label, control, controlWidth, OnlineUiWindowLayout.ControlHeight, prefabValue, ownsItsLine: true);", "LayOutControlRow(root, label, control, controlWidth, OnlineUiWindowLayout.ControlHeight, prefabValue, ownsItsLine: false);", "a paired row shaped as one that only shares its line" },
		{ nameof(APairedControlCarriesItsNameOnItsOwnLine), "plugin/OnlineUiPageBuilder.cs", "_rows.Add(OnlineUiElementModel.Paired(", "_rows.Add(OnlineUiRowModel.Of(", "a numeric rule that goes back to the one-line row shape" },
		{ nameof(APairedRowOwnsTheLineItsControlWasSentTo), "runtime/OnlineUiRowLayout.cs", "owners[index] = owner;", "owners[index] = -1;", "a rule that names no owner, so a paired row's value field goes back to floating on the line" },
		{ nameof(APairedRowOwnsTheLineItsControlWasSentTo), "adapter/OnlineUiRowGeometry.cs", "trailingRoom: ownsItsLine ? 0 : (int)RowPadding);", "trailingRoom: (int)RowPadding);", "a paired row keeping the page's room at its trailing edge as well, which stops its value box six units short of the page's edge" },
		{ nameof(APairedRowOwnsTheLineItsControlWasSentTo), "adapter/OnlineUiRowGeometry.cs", "SetPartOfTheRow(label, partOfIt: false);", "SetPartOfTheRow(label, partOfIt: true);", "a paired row whose empty label remains in the group and displaces the control from the row's leading inset" },
		{ nameof(APairedRowOwnsTheLineItsControlWasSentTo), "adapter/OnlineUiRowGeometry.cs", "if (ownsItsLine)", "if (false)", "a paired row's label treated as an inline name instead of being excluded from its control row" },
		{ nameof(APairedRowOwnsTheLineItsControlWasSentTo), "adapter/OnlineUiRowGeometry.cs", "LayOut(control, flexibleWidth: ownsItsLine ? 1f : 0f, width: width, height: height);", "LayOut(control, flexibleWidth: 0f, width: width, height: height);", "a control that keeps its own width on a line it owns, so the value beside it never reaches the page's edge" },
		{ nameof(APairedRowOwnsTheLineItsControlWasSentTo), "adapter/OnlineUiControlView.cs", "OwnsItsLine = element.NewLine && _controlRect != null;", "OwnsItsLine = false;", "a paired row that never holds the elements beside its control" },
		{ nameof(APairedRowOwnsTheLineItsControlWasSentTo), "adapter/OnlineUiControlView.cs", "|| ((aloneOnItsLine || element.NewLine) && OnlineUiControlSizing.FillsTheRow(element)) ? 1f : 0f;", "|| (aloneOnItsLine && OnlineUiControlSizing.FillsTheRow(element)) ? 1f : 0f;", "a paired row that keeps the width of its own content instead of taking its line" },
		{ nameof(APairedRowOwnsTheLineItsControlWasSentTo), "adapter/OnlineUiWindowRowView.cs", "return Elements[owner].Root.transform;", "return Lines[line].transform;", "a row view that lays a paired row's value field out beside it rather than inside it" },
		{ nameof(APairedRowOwnsTheLineItsControlWasSentTo), "adapter/OnlineUiWindowRowView.cs", "var owner = index < owners.Count ? owners[index] : -1;", "var owner = -1;", "a paired value that no longer follows the control which owns its line" },
		{ nameof(APairedRowOwnsTheLineItsControlWasSentTo), "adapter/OnlineUiWindowView.cs", "view.SetParent(row.ParentOf(index, lines[index], owners));", "view.SetParent(row.Lines[lines[index]].transform);", "the window putting every element back on the line, which is the reading of batch `20261015-c`" },
		{ nameof(APairedRowOwnsTheLineItsControlWasSentTo), "adapter/OnlineUiPanelView.cs", "view.SetParent(row.ParentOf(index, lines[index], owners));", "view.SetParent(row.Lines[lines[index]].transform);", "a panel that keeps the window's fix away from its own rows" },
		{ nameof(ARowsWidthIsDeclaredRatherThanRebuilt), "adapter/OnlineUiWindowView.cs", "_structureDirty = false;", "LayoutRebuilder.ForceRebuildLayoutImmediate(_content);", "the forced rebuild the last cycle added, which re-measures the very numbers that were wrong" },
		{ nameof(ARowsWidthIsDeclaredRatherThanRebuilt), "adapter/OnlineUiPanelView.cs", "LayoutRebuilder.ForceRebuildLayoutImmediate(_rect);", "// the panel reads its own height without one", "a panel whose placement reads a height no layout has written" },
		{ nameof(ARowsWidthIsDeclaredRatherThanRebuilt), "adapter/OnlineUiControlView.cs", "if (!_layout.flexibleWidth.Equals(flexible))", "if (true)", "a width written every frame, which dirties the layout of a steady page" },
		{ nameof(LabeledControlsAlignToRowEnd), "adapter/OnlineUiRowGeometry.cs", "flexibleWidth: 1f,", "flexibleWidth: 0f,", "a label that no longer expands to place its control at the row's trailing edge" },
		{ nameof(LabeledControlsAlignToRowEnd), "adapter/OnlineUiWindowView.cs", "view.LayOutRow(elements[index], widths[index]);", "view.LayOutRow(elements[index], 0f);", "page controls bypass the row's measured width" },
		{ nameof(LabeledControlsAlignToRowEnd), "adapter/OnlineUiPanelView.cs", "view.LayOutRow(elements[index], widths[index]);", "view.LayOutRow(elements[index], 0f);", "panel controls bypass the row's measured width" },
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
		Assert.False(Matcher(pin, file)(broken), $"{pin}: {why}");
	}

	private static Func<string, bool> Matcher(string pin, string file) => pin switch
	{
		nameof(APairedControlCarriesItsNameOnItsOwnLine) => broken => PairedIsTwoLines(
			Is(file, "OnlineUiElementModel") && Is(broken, "record struct OnlineUiElementModel") ? broken : Runtime("OnlineUiElementModel.cs"),
			Is(file, "OnlineUiRowLayout") && Is(broken, "static class OnlineUiRowLayout") ? broken : Runtime("OnlineUiRowLayout.cs"),
			Is(file, "OnlineUiWindowView") ? broken : Adapter("OnlineUiWindowView.cs"),
			Is(file, "OnlineUiRowGeometry") ? broken : Adapter("OnlineUiRowGeometry.cs"),
			Is(file, "OnlineUiPageBuilder") ? broken : Plugin("OnlineUiPageBuilder.cs")),
		nameof(LabeledControlsAlignToRowEnd) => broken => LabelsExpandAndControlsUseTrailingInset(
			Adapter("OnlineUiWindowRowView.cs"),
			Is(file, "OnlineUiRowGeometry") ? broken : Adapter("OnlineUiRowGeometry.cs"),
			Is(file, "OnlineUiWindowView") ? broken : Adapter("OnlineUiWindowView.cs"),
			Is(file, "OnlineUiPanelView") ? broken : Adapter("OnlineUiPanelView.cs")),
		nameof(APairedRowOwnsTheLineItsControlWasSentTo) => broken => PairedRowOwnsItsLine(
			Is(file, "OnlineUiRowLayout") ? broken : Runtime("OnlineUiRowLayout.cs"),
			Is(file, "OnlineUiRowGeometry") ? broken : Adapter("OnlineUiRowGeometry.cs"),
			Is(file, "OnlineUiControlView") ? broken : Adapter("OnlineUiControlView.cs"),
			Is(file, "OnlineUiWindowRowView") ? broken : Adapter("OnlineUiWindowRowView.cs"),
			Is(file, "OnlineUiWindowView") ? broken : Adapter("OnlineUiWindowView.cs"),
			Is(file, "OnlineUiPanelView") ? broken : Adapter("OnlineUiPanelView.cs")),
		nameof(ARowsWidthIsDeclaredRatherThanRebuilt) => broken => WidthsAreDeclaredNotRebuilt(
			Is(file, "OnlineUiWindowView") ? broken : Adapter("OnlineUiWindowView.cs"),
			Is(file, "OnlineUiPanelView") ? broken : Adapter("OnlineUiPanelView.cs"),
			Is(file, "OnlineUiControlView") ? broken : Adapter("OnlineUiControlView.cs"),
			Is(file, "OnlineUiRowGeometry") ? broken : Adapter("OnlineUiRowGeometry.cs")),
		_ => throw new InvalidOperationException($"no matcher is registered for the pin `{pin}`"),
	};

	/// <summary>Whether the mutation's file is the one this argument of the pin stands for.</summary>
	private static bool Is(string file, string name) => file.Contains(name, StringComparison.Ordinal);

	/// <summary>
	/// The two-line shape, from the model that asks for it to the row that holds it: the factory that writes a
	/// paired row marks its control, the Runtime's wrap turns that mark into a line of its own, and the adapter
	/// gives that whole line to the row — the name is an element of its own on the line above it, and the row
	/// is the line below.
	/// </summary>
	private static bool PairedIsTwoLines(string modelSource, string layoutSource, string windowSource, string geometrySource, string builderSource)
	{
		var model = Flatten(modelSource);
		var layout = Flatten(layoutSource);
		var window = Flatten(windowSource);
		var geometry = Flatten(geometrySource);
		var builder = Flatten(builderSource);

		return model.Contains("public static OnlineUiRowModel Paired(string name, OnlineUiElementModel control, params OnlineUiElementModel[] beside)", StringComparison.Ordinal)
			&& model.Contains("control with { NewLine = true },", StringComparison.Ordinal)
			&& layout.Contains("public static int[] LineOf(IReadOnlyList<float> widths, IReadOnlyList<bool> newLine, float contentWidth, float spacing = 0f)", StringComparison.Ordinal)
			&& layout.Contains("if (index > 0 && index < newLine.Count && newLine[index] && fitted[index] + shift <= previous)", StringComparison.Ordinal)
			&& layout.Contains("lines[index] = fitted[index] + shift;", StringComparison.Ordinal)
			&& window.Contains("var lines = OnlineUiRowLayout.LineOf(row.WrapWidths(model, widths), breaks, ContentWidth, LineSpacing);", StringComparison.Ordinal)
			&& window.Contains("breaks[index] = elements[index].NewLine;", StringComparison.Ordinal)
			&& geometry.Contains("internal static void LayOutPairedRow(GameObject root, LayoutElement layout, RectTransform? label, RectTransform? control, float controlWidth, RectTransform? prefabValue = null)", StringComparison.Ordinal)
			&& geometry.Contains("LayOutControlRow(root, label, control, controlWidth, OnlineUiWindowLayout.ControlHeight, prefabValue, ownsItsLine: true);", StringComparison.Ordinal)
			&& builder.Contains("_rows.Add(OnlineUiElementModel.Paired(", StringComparison.Ordinal);
	}

	/// <summary>
	/// A row that owns the line its control was sent to, end to end: the Runtime's rule says which element
	/// HOLDS a line, the geometry makes that row's box take the line and its control take what the line has
	/// left, the control view declares the flexible width and answers whether it can hold anything at all, the
	/// row view answers where an element is laid out, and BOTH surfaces ask it — a fix that lands on the window
	/// and not on its panel is the drift this file exists to stop.
	/// </summary>
	private static bool PairedRowOwnsItsLine(
		string layoutSource,
		string geometrySource,
		string controlSource,
		string rowSource,
		string windowSource,
		string panelSource)
	{
		var layout = Flatten(layoutSource);
		var geometry = Flatten(geometrySource);
		var control = Flatten(controlSource);
		var row = Flatten(rowSource);
		var window = Flatten(windowSource);
		var panel = Flatten(panelSource);

		return layout.Contains("public static int[] LineOwners(IReadOnlyList<bool> newLine, IReadOnlyList<int> lines)", StringComparison.Ordinal)
			&& layout.Contains("owners[index] = owner;", StringComparison.Ordinal)
			&& geometry.Contains("private static void LayOutControlRow(", StringComparison.Ordinal)
			&& geometry.Contains("GameObject row, RectTransform? label, RectTransform? control, float controlFloor, float height, RectTransform? prefabValue, bool ownsItsLine)", StringComparison.Ordinal)
			&& geometry.Contains("trailingRoom: ownsItsLine ? 0 : (int)RowPadding);", StringComparison.Ordinal)
			&& geometry.Contains("LayOut(control, flexibleWidth: ownsItsLine ? 1f : 0f, width: width, height: height);", StringComparison.Ordinal)
			// A row that owns its line carries no NAME of its own: the model put the name on the line above, so
			// the label the game's own row prefab ships sits out of the row and the control starts at the
			// page's own margin instead of after an empty label slot (the user's second point of
			// 2026-10-15).
			&& geometry.Contains("private static void SetPartOfTheRow(RectTransform part, bool partOfIt)", StringComparison.Ordinal)
			&& geometry.Contains("if (ownsItsLine)", StringComparison.Ordinal)
			&& geometry.Contains("SetPartOfTheRow(label, partOfIt: false);", StringComparison.Ordinal)
			&& control.Contains("internal bool OwnsItsLine { get; private set; }", StringComparison.Ordinal)
			&& control.Contains("OwnsItsLine = element.NewLine && _controlRect != null;", StringComparison.Ordinal)
			&& control.Contains("|| ((aloneOnItsLine || element.NewLine) && OnlineUiControlSizing.FillsTheRow(element)) ? 1f : 0f;", StringComparison.Ordinal)
			&& row.Contains("internal Transform ParentOf(int index, int line, IReadOnlyList<int> owners)", StringComparison.Ordinal)
			&& row.Contains("return Elements[owner].Root.transform;", StringComparison.Ordinal)
			&& row.Contains("internal IReadOnlyList<int> Owners { get; set; } = [];", StringComparison.Ordinal)
			&& row.Contains("var owner = index < owners.Count ? owners[index] : -1;", StringComparison.Ordinal)
			&& window.Contains("var owners = OnlineUiRowLayout.LineOwners(breaks, lines);", StringComparison.Ordinal)
			&& window.Contains("row.Owners = owners;", StringComparison.Ordinal)
			&& window.Contains("view.SetParent(row.ParentOf(index, lines[index], owners));", StringComparison.Ordinal)
			&& panel.Contains("var owners = OnlineUiRowLayout.LineOwners(breaks, lines);", StringComparison.Ordinal)
			&& panel.Contains("row.Owners = owners;", StringComparison.Ordinal)
			&& panel.Contains("view.SetParent(row.ParentOf(index, lines[index], owners));", StringComparison.Ordinal);
	}

	/// <summary>
	/// The width a row takes on its line is DECLARED to the engine rather than discovered by a rebuild: the
	/// window's page forces no rebuild at all, the panel keeps exactly the one its point-anchored placement
	/// needs (it reads its own height there), and the one width a view writes is written behind a comparison,
	/// so a steady frame dirties nothing.
	/// </summary>
	private static bool WidthsAreDeclaredNotRebuilt(string windowSource, string panelSource, string controlSource, string geometrySource)
	{
		var window = Flatten(windowSource);
		var panel = Flatten(panelSource);

		return !window.Contains("LayoutRebuilder.ForceRebuildLayoutImmediate(_content)", StringComparison.Ordinal)
			&& window.Contains("_structureDirty = false;", StringComparison.Ordinal)
			&& Count(panel, "LayoutRebuilder.ForceRebuildLayoutImmediate") == 1
			&& panel.Contains("private void PlaceAtPoint()", StringComparison.Ordinal)
			&& Flatten(controlSource).Contains("if (!_layout.flexibleWidth.Equals(flexible))", StringComparison.Ordinal)
			// A RectOffset compares by reference, so an unguarded write of one would mark the page's layout
			// dirty every frame: the engine's own IL is what the review of this cycle read that off.
			&& Flatten(geometrySource).Contains("if (group.padding.left != (int)RowPadding || group.padding.right != trailingRoom)", StringComparison.Ordinal);
	}

	/// <summary>How many times one anchor appears in a flattened source.</summary>
	private static int Count(string source, string needle)
	{
		var count = 0;
		for (var at = source.IndexOf(needle, StringComparison.Ordinal); at >= 0; at = source.IndexOf(needle, at + needle.Length, StringComparison.Ordinal))
		{
			count++;
		}

		return count;
	}

	/// <summary>
	/// A labeled control uses the remaining width of its own row for the label; the associated control therefore
	/// lands at the row's trailing inset on both the window and panel surfaces.
	/// </summary>
	private static bool LabelsExpandAndControlsUseTrailingInset(string rowSource, string geometrySource, string windowSource, string panelSource)
	{
		var row = Flatten(rowSource);
		var geometry = Flatten(geometrySource);
		var window = Flatten(windowSource);
		var panel = Flatten(panelSource);

		return row.Contains("private void ApplyBand(", StringComparison.Ordinal)
			&& !row.Contains("ColumnWidthOf", StringComparison.Ordinal)
			&& !row.Contains("AlignToColumn", StringComparison.Ordinal)
			&& geometry.Contains("flexibleWidth: 1f, width: -1f,", StringComparison.Ordinal)
			&& geometry.Contains("trailingRoom: ownsItsLine ? 0 : (int)RowPadding", StringComparison.Ordinal)
			&& geometry.Contains("LayOut(control, flexibleWidth: ownsItsLine ? 1f : 0f, width: width, height: height);", StringComparison.Ordinal)
			&& window.Contains("view.LayOutRow(elements[index], widths[index]);", StringComparison.Ordinal)
			&& panel.Contains("view.LayOutRow(elements[index], widths[index]);", StringComparison.Ordinal)
			&& !window.Contains("ColumnWidthOf", StringComparison.Ordinal)
			&& !panel.Contains("ColumnWidthOf", StringComparison.Ordinal)
			&& !window.Contains("AlignToColumn", StringComparison.Ordinal)
			&& !panel.Contains("AlignToColumn", StringComparison.Ordinal);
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

	private static string Plugin(string fileName) => ReadNormalised(Path.Combine(PluginDirectory, fileName));

	private static string Adapter(string fileName) => ReadNormalised(Path.Combine(GameAdapterDirectory, "OnlineUi", fileName));

	private static string Runtime(string fileName) => ReadNormalised(Path.Combine(RuntimeDirectory, "OnlineUi", fileName));

	/// <summary>Comments cut and whitespace collapsed, so indentation, line endings and a comment that merely
	/// names an API cannot decide a pin.</summary>
	private static string Flatten(string source) =>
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
