using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// One frame of a native Mods section. Give interactive controls stable, non-empty ids
/// unique within this section. Keep state in the mod; handlers receive player input,
/// not a notification each time the section is drawn. Do not retain this builder.
/// </summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public interface IModUiLayout
{
	/// <summary>Group controls on a wrapping line. Rows cannot nest. Other controls get their own line.</summary>
	void Row(Action<IModUiLayout> draw);

	/// <summary>Show a square pixel-art preview. Pass the same immutable, bottom-up RGBA32
	/// buffer until the image changes. The edge must be between 1 and 256 pixels.</summary>
	void Preview(byte[] rgba, int edge);

	/// <summary>Give an Online tab subpage its own scroll position. Call once before drawing
	/// rows with a stable, nonempty name shared by all items in this view.</summary>
	void ScrollPage(string id);

	/// <summary>A labelled, selectable picture. For a null buffer the visible control requests
	/// a preview. Keep that request idempotent. Only a press invokes the click handler.</summary>
	void PreviewButton(string id, string text, byte[]? rgba, int edge, bool selected, Action clicked, Action requestPreview);

	/// <summary>Display a line of text or a flexible label inside a row.</summary>
	void Label(string text);

	/// <summary>Invoke <paramref name="clicked"/> when the button is pressed.</summary>
	void Button(string id, string text, Action clicked);

	/// <summary>A single-line field. Pass a positive character limit and keep the edited text.</summary>
	void TextField(string id, string label, string value, Action<string> edited, int maxLength = 64);

	/// <summary>A checkbox. The handler receives its new state.</summary>
	void Toggle(string id, string label, bool value, Action<bool> changed);

	/// <summary>Display a non-empty list. Both the initial and reported indices are zero-based.</summary>
	void Dropdown(string id, string label, IReadOnlyList<string> options, int index, Action<int> selected);

	/// <summary>A finite, increasing range. Outside a row the slider also has a numeric entry field.</summary>
	void Slider(string id, string label, float value, float minimum, float maximum, Action<float> changed);
}
