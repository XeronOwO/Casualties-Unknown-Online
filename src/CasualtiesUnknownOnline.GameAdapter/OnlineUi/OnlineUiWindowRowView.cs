using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using UnityEngine;
using UnityEngine.UI;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

/// <summary>
/// One model row's controls on a CUO surface (ticket online-ui-art-and-controls-overhaul, S2b): a logical row
/// container carrying its wrapped line containers and the element views in model order.
///
/// <para>
/// The row owns its containers: which line an element lands on comes from the Runtime's wrapping rule, what
/// each element shows comes from the model, and the surface above reconciles both frame by frame. Only section
/// headings receive a row frame; ordinary labels and controls avoid an extra box around their native controls.
/// </para>
///
/// </summary>
internal sealed class OnlineUiWindowRowView
{
	private readonly float _lineSpacing;
	private readonly Sprite? _sprite;
	private readonly Image.Type _imageType;
	private readonly float _pixelsPerUnit;
	private Image? _frame;
	private Image? _band;
	private GameObject? _container;
	private byte? _shade;

	/// <summary>The row's indent spacer, when it has one (see <see cref="SetIndent"/>).</summary>
	private LayoutElement? _indent;

	internal OnlineUiWindowRowView(float lineSpacing, Sprite? sprite, Image.Type imageType, float pixelsPerUnit)
	{
		_lineSpacing = lineSpacing;
		_sprite = sprite;
		_imageType = imageType;
		_pixelsPerUnit = pixelsPerUnit;
	}

	/// <summary>The row's line containers, in order; one line holds the elements that fit side by side.</summary>
	internal List<GameObject> Lines { get; } = [];

	/// <summary>The row's element views, in model order.</summary>
	internal List<OnlineUiControlView> Elements { get; } = [];

	/// <summary>Which element OWNS each element's line, as the surface's last pass read it
	/// (<see cref="OnlineUiRowLayout.LineOwners"/>); empty before the first pass.</summary>
	internal IReadOnlyList<int> Owners { get; set; } = [];

	/// <summary>Only wrapping pays for an inline control's name. Its box still gets the original width.</summary>
	internal float[] WrapWidths(OnlineUiRowModel row, float[] widths)
	{
		if (!row.Inline)
		{
			return widths;
		}

		var packed = new float[widths.Length];
		for (var index = 0; index < widths.Length; index++)
		{
			packed[index] = Elements[index].InlineWidth(row.Elements[index], widths[index]);
		}

		return packed;
	}

	internal bool EnsureLines(Transform parent, int count, OnlineUiRowModel model)
	{
		var changed = false;
		if (_container == null)
		{
			_container = new GameObject("Row", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
			_container.transform.SetParent(parent, worldPositionStays: false);
			_frame = _container.GetComponent<Image>();
			_frame.enabled = false;
			_frame.raycastTarget = false;

			var rowLayout = _container.GetComponent<VerticalLayoutGroup>();
			rowLayout.spacing = _lineSpacing;
			rowLayout.childAlignment = TextAnchor.UpperLeft;
			rowLayout.childControlWidth = true;
			rowLayout.childControlHeight = true;
			rowLayout.childForceExpandWidth = true;
			rowLayout.childForceExpandHeight = false;
			changed = true;
		}

		while (Lines.Count > count)
		{
			OnlineUiSurfaceParts.DestroyView(Lines[Lines.Count - 1]);
			Lines.RemoveAt(Lines.Count - 1);
			changed = true;
		}

		while (Lines.Count < count)
		{
			var go = new GameObject("Line", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
			go.transform.SetParent(_container.transform, worldPositionStays: false);
			var group = go.GetComponent<HorizontalLayoutGroup>();
			group.spacing = _lineSpacing;
			group.childAlignment = TextAnchor.MiddleLeft;
			group.childControlWidth = true;
			group.childControlHeight = true;
			group.childForceExpandWidth = false;
			group.childForceExpandHeight = false;
			Lines.Add(go);
			changed = true;
		}

		SetIndent(model.Indent);
		var shade = OnlineUiWindowLayout.RowShade(model);
		if (changed || _shade != shade)
		{
			_shade = shade;
			ApplyBand(shade);
		}

		return changed;
	}

	// The heading frame encloses its logical row without taking pointer input.
	private void ApplyBand(byte? shade)
	{
		var frame = _frame!;
		if (shade is not { } value)
		{
			frame.enabled = false;
			if (_band != null)
			{
				_band.enabled = false;
			}

			return;
		}

		if (_band == null)
		{
			_band = OnlineUiControlFactory.MakeFrame(_container!, _sprite, _imageType, _pixelsPerUnit, OnlineUiControlFactory.Gray(value));
		}

		frame.enabled = true;
		_band.color = OnlineUiControlFactory.Gray(value);
		_band.enabled = true;
	}

	/// <summary>Gives an empty row a height of its own (the page's breathing room) or clears it (-1 = the
	/// line's own height, which is its tallest element).</summary>
	internal void SetGap(int line, float height)
	{
		var element = Lines[line].GetComponent<LayoutElement>();
		if (!element.preferredHeight.Equals(height))
		{
			element.preferredHeight = height;
		}
	}

	/// <summary>
	/// Completes layout for this row's lines after controls were added, removed or moved between them. A page
	/// keeps its full content layout deferred so its declared widths are not measured back into the page; each
	/// line already has its width and each control already has its own LayoutElement values, so rebuilding only
	/// these direct child groups applies the new geometry without re-measuring the page.
	/// </summary>
	internal void RebuildLineLayouts()
	{
		// Replacing the first control appends it after any reused siblings.
		// Restore model order without moving an indent or an owned field ahead of its label.
		foreach (var element in Elements)
		{
			element.Root.transform.SetAsLastSibling();
		}
		foreach (var line in Lines)
		{
			LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)line.transform);
		}
	}

	/// <summary>
	/// The line-0 spacer that steps the whole row in from its line's left edge: a row's indent is a
	/// layout fact, so it is one empty LayoutElement at the head of the first line, never a run of
	/// spaces inside the first label (a label takes the remaining width and pushes its neighbours to
	/// the right edge — measured 2026-11-08 on the save-point block).
	/// </summary>
	private void SetIndent(float indent)
	{
		if (indent <= 0f)
		{
			if (_indent is { } leftover)
			{
				OnlineUiSurfaceParts.DestroyView(leftover.gameObject);
				_indent = null;
			}

			return;
		}

		if (Lines.Count == 0)
		{
			return;
		}

		if (_indent is null)
		{
			var go = new GameObject("Indent", typeof(RectTransform), typeof(LayoutElement));
			go.transform.SetParent(Lines[0].transform, worldPositionStays: false);
			go.transform.SetAsFirstSibling();
			_indent = go.GetComponent<LayoutElement>();
		}

		_indent.minWidth = indent;
		_indent.preferredWidth = indent;
		_indent.flexibleWidth = 0f;
	}

	/// <summary>
	/// What the element at <paramref name="index"/> is laid out UNDER: the line the wrap gave it, or the row
	/// that owns that line. An element the model sent to a line of its own owns it
	/// (<see cref="OnlineUiRowLayout.LineOwners"/>), and the elements the fit put beside it are laid out INSIDE
	/// its box — which is what makes that row the page's own width and puts the value field beside its slider
	/// at the row's trailing edge (ticket online-ui-paired-controls-and-page-scroll; the acceptance reading of
	/// batch `20261015-c` is a paired row 132 units wide inside a 984-unit page, its value field a row of its
	/// own drawn 268 units past that box).
	///
	/// <para>
	/// The owner lays its own box out FIRST — the surface walks a row's elements in model order — so the answer
	/// is this frame's rather than the last one's, and a row that cannot hold anything (a placeholder for a
	/// moved prefab) answers false and leaves its line-mates where they were.
	/// </para>
	/// </summary>
	internal Transform ParentOf(int index, int line, IReadOnlyList<int> owners)
	{
		var owner = index < owners.Count ? owners[index] : -1;
		if (owner >= 0 && owner != index && owner < Elements.Count && Elements[owner].OwnsItsLine)
		{
			return Elements[owner].Root.transform;
		}

		return Lines[line].transform;
	}

	internal bool DestroyElementsFrom(int keep)
	{
		if (Elements.Count <= keep)
		{
			return false;
		}

		for (var index = keep; index < Elements.Count; index++)
		{
			Elements[index].Destroy();
		}

		Elements.RemoveRange(keep, Elements.Count - keep);
		return true;
	}

	internal void Destroy()
	{
		if (_container != null)
		{
			OnlineUiSurfaceParts.DestroyView(_container);
		}

		Lines.Clear();
		_container = null;
		_frame = null;
		_band = null;
		DestroyElementsFrom(0);
	}
}
