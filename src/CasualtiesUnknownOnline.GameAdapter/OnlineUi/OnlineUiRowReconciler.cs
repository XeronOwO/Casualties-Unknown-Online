using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using UnityEngine;
using UnityEngine.UI;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

/// <summary>Owns the native rows of exactly one window or panel for its full lifetime.</summary>
internal sealed class OnlineUiRowReconciler(
	Transform content,
	OnlineUiViewSource views,
	float lineSpacing,
	float gapHeight,
	Sprite? sprite,
	Image.Type imageType,
	float pixelsPerUnit)
{
	private readonly List<OnlineUiWindowRowView> _rows = [];

	internal float ButtonRowWidth { get; private set; }

	/// <summary>All actions of a point menu share the width of the longest visible caption.</summary>
	internal float FitMenuColumn(IReadOnlyList<OnlineUiRowModel> rows, float minimum, float available)
	{
		var width = minimum;
		for (var i = 0; i < rows.Count; i++)
		{
			if (rows[i].Elements is [var element])
			{
				var view = _rows[i].Elements[0];
				width = Mathf.Max(width, view.InlineWidth(element, view.EffectiveWidth(element)));
			}
		}
		width = Mathf.Min(width, available);
		for (var i = 0; i < rows.Count; i++)
		{
			if (rows[i].Elements is [{ Kind: OnlineUiElementKind.Button } button])
			{
				_rows[i].Elements[0].FitMenuButton(button, width);
			}
		}
		return width;
	}

	internal float NameWidth(int rowIndex, int index, OnlineUiElementModel element) =>
		rowIndex < _rows.Count && index < _rows[rowIndex].Elements.Count
			? _rows[rowIndex].Elements[index].NameWidthOf(element)
			: 0f;

	/// <summary>Return whether the caller needs to restore sibling order after laying out its own chrome.</summary>
	internal bool Apply(IReadOnlyList<OnlineUiRowModel> rows, float width, bool packInline, OnlineUiDropdownPopup? popup = null)
	{
		var changed = false;
		while (_rows.Count > rows.Count)
		{
			_rows[_rows.Count - 1].Destroy();
			_rows.RemoveAt(_rows.Count - 1);
			changed = true;
		}

		for (var index = 0; index < rows.Count; index++)
		{
			if (index >= _rows.Count)
			{
				_rows.Add(new OnlineUiWindowRowView(lineSpacing, sprite, imageType, pixelsPerUnit));
				changed = true;
			}

			changed |= ApplyRow(_rows[index], rows[index], width, packInline, popup);
		}

		return changed;
	}

	private bool ApplyRow(OnlineUiWindowRowView row, OnlineUiRowModel model, float width,
		bool packInline, OnlineUiDropdownPopup? popup)
	{
		var elements = model.Elements;
		if (elements.Count == 0)
		{
			var gapChanged = row.EnsureLines(content, 1, model);
			row.SetGap(0, model.Gap > 0f ? model.Gap : gapHeight);
			return gapChanged | row.DestroyElementsFrom(0);
		}

		// Bind labels before measuring. The game's own font determines each control's width.
		var rebuildLineLayouts = views.Sync(row.Elements, elements, content);
		var changed = rebuildLineLayouts;
		var widths = new float[elements.Count];
		var breaks = new bool[elements.Count];
		for (var index = 0; index < elements.Count; index++)
		{
			row.Elements[index].Apply(elements[index], fillsItsLine: false);
			widths[index] = row.Elements[index].EffectiveWidth(elements[index]);
			breaks[index] = elements[index].NewLine;
		}

		if (!packInline && _rows.Count == 1)
		{
			ButtonRowWidth = OnlineUiRowLayout.ButtonRowWidth(widths, lineSpacing, width);
		}

		var wrapWidths = packInline ? row.WrapWidths(model, widths) : widths;
		var lines = OnlineUiRowLayout.LineOf(wrapWidths, breaks, width, lineSpacing);
		var owners = OnlineUiRowLayout.LineOwners(breaks, lines);
		row.Owners = owners;
		var lineCount = lines[lines.Length - 1] + 1;
		var linesChanged = row.EnsureLines(content, lineCount, model);
		changed |= linesChanged;
		rebuildLineLayouts |= linesChanged;
		for (var index = 0; index < lineCount; index++)
		{
			row.SetGap(index, -1f);
		}

		for (var index = 0; index < elements.Count; index++)
		{
			var view = row.Elements[index];
			// A paired control owns the remaining elements on its line. Bind again once the
			// actual line is known so only a lone control stretches into spare room.
			rebuildLineLayouts |= view.SetParent(row.ParentOf(index, lines[index], owners));
			var fillsItsLine = AloneOnItsLine(lines, index) || (model.HasSettingAction && index == 0);
			view.Apply(elements[index], fillsItsLine);
			view.LayOutRow(elements[index], widths[index]);
			if (popup is not null)
			{
				view.AdoptPopup(popup);
			}
		}

		changed |= row.DestroyElementsFrom(elements.Count);
		if (rebuildLineLayouts)
		{
			row.RebuildLineLayouts();
		}

		return changed;
	}

	private static bool AloneOnItsLine(int[] lines, int index)
	{
		for (var other = 0; other < lines.Length; other++)
		{
			if (other != index && lines[other] == lines[index])
			{
				return false;
			}
		}

		return true;
	}

	/// <summary>Unity appends new lines to the end. Restore the model order after structural changes.</summary>
	internal void Reorder()
	{
		foreach (var row in _rows)
		{
			foreach (var line in row.Lines)
			{
				line.transform.SetAsLastSibling();
			}
		}
	}
}
