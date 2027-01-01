using System;
using System.Collections.Generic;
using System.Globalization;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using UnityEngine;

namespace CasualtiesUnknownOnline;

/// <summary>
/// The Online UI's display-list builder: what a page drawer — and, since S5, a panel — writes to instead
/// of drawing (ticket online-ui-art-and-controls-overhaul, S2b for the window, S5 for the two panels). A
/// builder appends rows and controls, and every interactive control registers the action its id carries —
/// the model goes to the game's own surface as a value, and the intent that comes back is dispatched to
/// the action registered under the same id.
///
/// <para>
/// This is the one place that knows the pairing, and it exists because both halves live in the plugin:
/// the <see cref="OnlineUiContext"/> the drawers already read, and the action delegates the previous
/// IMGUI controls called inline. Ids are rebuilt together with the model on every frame a surface is up,
/// so an intent from the frame before always finds the action that produced its control; an id that is
/// gone by the time the intent arrives is dropped by <see cref="OnlineUiOverlay.Apply"/>, never guessed
/// at.
/// </para>
///
/// <para>
/// The optional <paramref name="idPrefix"/> namespaces a surface's ids within the shared action table.
/// Each surface registers only its own controls. The Players page uses a read-only roster and registers
/// no member-interaction actions.
/// </para>
/// </summary>
internal sealed class OnlineUiPageBuilder
{
	private readonly Dictionary<string, Action<OnlineUiIntent>> _actions;
	private readonly string _idPrefix;
	private readonly List<OnlineUiRowModel> _rows = [];
	private readonly List<OnlineUiElementModel> _tabs = [];

	internal OnlineUiPageBuilder(
		OnlineUiContext context,
		Dictionary<string, Action<OnlineUiIntent>> actions,
		string idPrefix = "")
	{
		Context = context;
		_actions = actions;
		_idPrefix = idPrefix;
	}

	/// <summary>The runtime facts and action delegates the drawers read.</summary>
	internal OnlineUiContext Context { get; }

	/// <summary>The window's tab row, in page order.</summary>
	internal IReadOnlyList<OnlineUiElementModel> Tabs => _tabs;

	/// <summary>The page's rows, in the order they were added.</summary>
	internal IReadOnlyList<OnlineUiRowModel> Rows => _rows;

	/// <summary>The catalogue lookup, so a drawer does not spell <c>Context.T</c> at every line.</summary>
	internal string T(string key) => Context.T(key);

	/// <summary>The formatted catalogue lookup, so a drawer does not spell <c>Context.F</c> at every line.</summary>
	internal string F(string key, params object?[] args) => Context.F(key, args);

	/// <summary>
	/// The width one tab asks for at least, including the optional Mods tab. The value is a
	/// FLOOR in the window's canvas units like every other width here (ticket
	/// online-ui-layout-and-input-detail-pass, S2): the surface measures the caption and takes the wider of
	/// the two, which is what keeps a tab whose label is longer than a Chinese one — <c>Preferences</c>, in an
	/// English UI — from running past its own button.
	/// </summary>
	internal const float TabWidth = 112f;

	/// <summary>Adds one tab to the window's tab row; the click selects <paramref name="select"/>'s page.</summary>
	internal void Tab(string id, string label, bool selected, Action select)
	{
		var key = Key(id);
		_actions[key] = _ => select();
		_tabs.Add(OnlineUiElementModel.Button(key, label, width: TabWidth, selected: selected));
	}

	/// <summary>One row holding <paramref name="elements"/>, in order.</summary>
	internal void Row(params OnlineUiElementModel[] elements) => _rows.Add(OnlineUiRowModel.Of(elements));

	internal void ModSettings(ModSettingScope scope, string? modId = null)
	{
		foreach (var mod in Context.ModConfiguration.Mods)
		{
			if (!mod.Has(scope) || (modId != null && mod.Id != modId))
			{
				continue;
			}
			if (modId == null)
			{
				Section($"{mod.DisplayName} ({mod.Id})");
			}
			_rows.AddRange(mod.Build(scope, _actions, () => Status(T("mods.layout_error"), OnlineUiTheme.Error)));
		}
	}

	internal void ModSections(IReadOnlyList<ModUiSection> layouts)
	{
		foreach (var section in layouts)
		{
			var rows = section.Build(_actions);
			if (!section.IsTab)
			{
				Section($"{section.Title} ({section.ModId})");
			}
			if (rows is null)
			{
				Status(T("mods.layout_error"), OnlineUiTheme.Error);
			}
			else
			{
				_rows.AddRange(rows);
			}
		}
	}

	/// <summary>A row stepped in from the page's left edge by <paramref name="indent"/> canvas units (a block's rows under its own heading).</summary>
	internal void IndentedRow(float indent, params OnlineUiElementModel[] elements) =>
		_rows.Add(OnlineUiRowModel.Of(elements).WithIndent(indent));

	/// <summary>
	/// A vertical gap with no meaning of its own: the room between two blocks that carry no heading. A HEADING
	/// does not need this — <see cref="Section"/> brings the room it owns.
	/// </summary>
	internal void Space() => _rows.Add(OnlineUiRowModel.Space(OnlineUiWindowLayout.BlockGap));

	/// <summary>A full-width line of body text.</summary>
	internal void Label(string text) =>
		Row(OnlineUiElementModel.Label(text, OnlineUiTextStyle.Default, OnlineUiTheme.ToRgba(OnlineUiTheme.Text)));

	/// <summary>A full-width line of secondary text (hints, small print).</summary>
	internal void Muted(string text) =>
		Row(OnlineUiElementModel.Label(text, OnlineUiTextStyle.Muted, OnlineUiTheme.ToRgba(OnlineUiTheme.Muted)));

	/// <summary>
	/// A section heading: what the rows below it belong to. The heading OWNS the room around itself — a
	/// block's room above it (unless it opens the page) and a smaller room below it, both from the layout's own
	/// rhythm — so no drawer has to remember a gap before a heading. That memory was the defect the acceptance
	/// pass found: some headings sat flush against the row above them because the gap lived in the caller.
	///
	/// <para>
	/// <paramref name="trailing"/> are the controls that belong on the heading's own line (the Worlds page's
	/// Refresh): a heading built as a plain row would lose the room the heading owns, which is how one of them
	/// kept the defect after the rest were fixed.
	/// </para>
	/// </summary>
	internal void Section(string text, params OnlineUiElementModel[] trailing)
	{
		if (_rows.Count > 0)
		{
			_rows.Add(OnlineUiRowModel.Space(OnlineUiWindowLayout.SectionGap));
		}

		var elements = new OnlineUiElementModel[trailing.Length + 1];
		elements[0] = OnlineUiElementModel.Label(text, OnlineUiTextStyle.Section, OnlineUiTheme.ToRgba(OnlineUiTheme.Accent));
		trailing.CopyTo(elements, 1);
		_rows.Add(OnlineUiRowModel.Of(elements));
		_rows.Add(OnlineUiRowModel.Space(OnlineUiWindowLayout.SectionBodyGap));
	}

	/// <summary>A line of status text in one of the theme's status colours.</summary>
	internal void Status(string text, Color color) =>
		Row(OnlineUiElementModel.Label(text, OnlineUiTextStyle.Default, OnlineUiTheme.ToRgba(color)));

	/// <summary>A push button; <paramref name="clicked"/> runs when its id comes back as an intent.</summary>
	internal void Button(string id, string text, Action clicked, float width = 0f, bool selected = false, string? hoverText = null)
	{
		var key = Key(id);
		_actions[key] = _ => clicked();
		_rows.Add(new OnlineUiRowModel([OnlineUiElementModel.Button(key, text, width, selected) with { HoverText = hoverText }]));
	}

	/// <summary>A push button appended to <paramref name="elements"/>, for a row built by the caller.
	/// <paramref name="selected"/> marks the current choice of a small switch drawn as buttons (the Home
	/// page's transport selector), the way the tab row marks the current page.</summary>
	internal OnlineUiElementModel ButtonElement(
		string id,
		string text,
		Action clicked,
		float width = 0f,
		bool selected = false,
		string? hoverText = null)
	{
		var key = Key(id);
		_actions[key] = _ => clicked();
		return OnlineUiElementModel.Button(key, text, width, selected) with { HoverText = hoverText };
	}

	/// <summary>A label appended to <paramref name="elements"/>, for a row built by the caller.</summary>
	internal OnlineUiElementModel LabelElement(
		string text,
		OnlineUiTextStyle style = OnlineUiTextStyle.Default,
		Color? color = null,
		OnlineUiTextAlignment alignment = OnlineUiTextAlignment.Leading) =>
		OnlineUiElementModel.Label(text, style, color is { } value ? OnlineUiTheme.ToRgba(value) : null, alignment: alignment);

	/// <summary>A text field appended to <paramref name="elements"/>, for a row built by the caller.</summary>
	internal OnlineUiElementModel TextFieldElement(string id, string label, string value, int maxLength, Action<string> edited, float width = 0f)
	{
		var key = Key(id);
		_actions[key] = intent => edited(intent.Text);
		return OnlineUiElementModel.TextField(key, label, value, width, maxLength);
	}

	/// <summary>A number the player types, judged against its own range: the ceiling the save page edits.</summary>
	internal OnlineUiElementModel NumberFieldElement(string id, float number, float minimum, float maximum, Action<float> edited, float width = 0f)
	{
		var key = Key(id);
		_actions[key] = intent => edited(intent.Number);
		return OnlineUiElementModel.NumberField(key, number.ToString(CultureInfo.InvariantCulture), number, minimum, maximum, width);
	}

	/// <summary>
	/// A block of <paramref name="color"/> appended to <paramref name="elements"/>, for a row built by the
	/// caller — the colour picker's swatch. <paramref name="clicked"/> null, or an empty id, makes it a
	/// PREVIEW rather than a control: nothing is registered, so the block reports nothing when it is
	/// clicked, exactly as the model says an element with no id does.
	/// </summary>
	internal OnlineUiElementModel ColorSwatchElement(
		string id,
		PlayerColorValue color,
		Action? clicked = null,
		float width = 0f)
	{
		var key = Key(id);
		if (clicked is not null && key.Length > 0)
		{
			_actions[key] = _ => clicked();
		}

		return OnlineUiElementModel.ColorSwatch(key, color.ToRgba(), width);
	}

	internal OnlineUiElementModel ColorPickerElement(
		string id,
		PlayerColorValue color,
		Action<OnlineUiIntent> edit,
		float width)
	{
		var key = Key(id);
		_actions[key] = edit;
		return OnlineUiElementModel.ColorSwatch(key, color.ToRgba(), width) with { EditsColor = true };
	}

	/// <summary>
	/// A checkbox with its caption; <paramref name="toggled"/> gets the value it now holds. A real click arrives as
	/// <see cref="OnlineUiIntentKind.ControlToggled"/> carrying the native checkbox's new value; a synthetic
	/// activation (the acceptance driver's click, which carries no flag) means "flip what is on screen", so the
	/// builder inverts the value it was built with instead of passing the flag's default false.
	/// </summary>
	internal void Toggle(string id, string text, bool value, Action<bool> toggled, OnlineUiElementModel? action = null, string? hoverText = null)
	{
		var key = Key(id);
		_actions[key] = intent => toggled(
			intent.Kind == OnlineUiIntentKind.ControlToggled ? intent.Flag : !value);
		_rows.Add(OnlineUiRowModel.Of(OnlineUiElementModel.Toggle(key, text, value) with { HoverText = hoverText }).WithSettingAction(action));
	}

	/// <summary>A row of label plus dropdown; <paramref name="selected"/> gets the chosen option's index.</summary>
	internal void Dropdown(
		string id,
		string label,
		IReadOnlyList<string> options,
		int optionIndex,
		Action<int> selected,
		float width = 0f,
		OnlineUiElementModel? action = null,
		string? hoverText = null)
	{
		var key = Key(id);
		_actions[key] = intent => selected(intent.Index);
		var element = OnlineUiElementModel.Dropdown(key, label, options, optionIndex, width) with { HoverText = hoverText };
		_rows.Add(OnlineUiRowModel.Of(element).WithSettingAction(action));
	}

	/// <summary>A row of label plus slider; <paramref name="changed"/> gets the value it now holds.</summary>
	internal void Slider(
		string id,
		string label,
		float value,
		float minimum,
		float maximum,
		string valueText,
		Action<float> changed,
		float width = 0f)
	{
		var key = Key(id);
		_actions[key] = intent => changed(intent.Number);
		_rows.Add(new OnlineUiRowModel([OnlineUiElementModel.Slider(key, label, value, minimum, maximum, valueText, width)]));
	}

	/// <summary>
	/// A paired numeric rule (ticket online-ui-paired-controls-and-page-scroll, S2 and S3): the rule's name
	/// on its own line, and below it the game's own slider with an editable field beside it. The two halves
	/// report SEPARATE ids — the slider as a moved value, the field as a committed text — so each has exactly
	/// one action and the value they share has exactly one writer.
	///
	/// <para>
	/// The field's text is the number's own reading (<paramref name="format"/>), which is what keeps the
	/// field, the slider and the value the caller holds from being three spellings of one thing, and it
	/// defaults to <see cref="OnlineUiNumberField.Format"/>. A committed value that is not a number, or one
	/// outside the range, is REFUSED: <paramref name="changed"/> is not called, nothing is committed, and the
	/// field shows the model's own value again on the next frame.
	/// </para>
	/// </summary>
	internal void NumberRule(
		string id,
		string label,
		float value,
		float minimum,
		float maximum,
		Action<float> changed,
		float fieldWidth = 0f,
		Func<float, string>? format = null,
		OnlineUiElementModel? action = null,
		string? hoverText = null)
	{
		var read = format ?? OnlineUiNumberField.Format;
		var key = Key(id);
		var fieldKey = $"{key}.field";
		_actions[key] = intent => changed(intent.Number);
		_actions[fieldKey] = intent =>
		{
			if (OnlineUiNumberField.Parse(intent.Text, minimum, maximum) is { } number)
			{
				changed(number);
			}
		};

		_rows.Add(OnlineUiElementModel.Paired(
			label,
			OnlineUiElementModel.Slider(key, label: "", value, minimum, maximum, read(value)) with { HoverText = hoverText },
			OnlineUiElementModel.NumberField(fieldKey, read(value), value, minimum, maximum, fieldWidth) with { HoverText = hoverText }).WithSettingAction(action));
	}

	/// <summary>
	/// One control's id as this builder's surface carries it: the caller's id, namespaced. An EMPTY id stays
	/// empty — the model's "this element is no control at all" (the colour picker's preview block) — because
	/// prefixing it would turn nothing into a control the surface reports.
	/// </summary>
	private string Key(string id) => id.Length == 0 ? "" : _idPrefix + id;
}
