using System;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

/// <summary>
/// Draws the drag-use cue on the game's own typography: the row label's font, material and size, cloned from
/// the game's own prefab (the same route every Online UI label takes — a programmatic TMP in this build parses
/// its string into zero glyphs, measured 2026-10-25). The label is parented under the game's MAIN canvas, the
/// same parent every other Online UI surface uses, so it takes the canvas scaler's scale with it: a label of the
/// game's own font size drawn on a plain overlay canvas comes out noticeably larger (reported 2026-11-07).
/// The plugin decides WHEN and WHAT; this type only owns the surface.
/// </summary>
internal sealed class DragUseCuePresenter : IDragUseCuePresenter
{
	private const float CursorOffset = 22f;
	private const float Margin = 8f;
	private const float MaxWidth = 380f;

	private RectTransform? _frame;
	private TextMeshProUGUI? _label;
	private Vector2 _preferred;
	private float _measuredWidth;
	private float _height;

	public void Show(string text, float screenX, float screenY)
	{
		if (string.IsNullOrEmpty(text))
		{
			Hide();
			return;
		}

		if (!Ensure())
		{
			return;
		}

		var frame = _frame!;
		if (!frame.gameObject.activeSelf)
		{
			frame.gameObject.SetActive(true);
		}

		var changed = _label!.text != text;
		if (changed)
		{
			_label.text = text;
			_preferred = _label.GetPreferredValues(text);
		}

		var scale = ParentCanvasScale();
		var horizontal = Place(screenX / scale, Screen.width / scale, Math.Min(MaxWidth, Mathf.Ceil(_preferred.x) + 24f));
		if (changed || _measuredWidth != horizontal.Size)
		{
			_measuredWidth = horizontal.Size;
			var width = Math.Max(1f, _measuredWidth - 20f);
			var wrapped = _label.GetPreferredValues(text, width, Mathf.Infinity);
			_height = CueHeight(_preferred.y, wrapped.y);
		}

		var vertical = Place(screenY / scale, Screen.height / scale, _height);
		frame.sizeDelta = new Vector2(horizontal.Size, vertical.Size);
		frame.anchoredPosition = new Vector2(horizontal.Start, vertical.Start);
	}

	// Use canvas units for the offset as well as the label. Flip before clamping so the cursor stays clear.
	internal static (float Start, float Size) Place(float cursor, float extent, float preferred)
	{
		var margin = Math.Min(Margin, extent / 2f);
		var size = Math.Min(extent - 2f * margin, preferred);
		var last = extent - margin - size;
		var start = cursor + CursorOffset <= last ? cursor + CursorOffset : cursor - CursorOffset - size;
		return (Math.Max(margin, Math.Min(last, start)), size);
	}

	internal static float CueHeight(float line, float wrapped) =>
		(float)Math.Ceiling(Math.Max(line, Math.Min(3f * line, wrapped))) + 12f;

	public void Hide()
	{
		if (_frame != null && _frame.gameObject.activeSelf)
		{
			_frame.gameObject.SetActive(false);
		}
	}

	private float ParentCanvasScale()
	{
		var canvas = _label != null ? _label.GetComponentInParent<Canvas>() : null;
		return canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
	}

	private bool Ensure()
	{
		if (_label != null && _frame != null && _frame.parent != null)
		{
			return true;
		}

		// The game's own canvas, the parent every Online UI surface takes: it carries the CanvasScaler, the
		// layer and the sorting order the player's eye already knows. A label under it is the same size as the
		// game's own text by construction, not by copying numbers.
		var parent = OnlineUiNativeSurfaceHost.FindMainCanvasTransform();
		if (parent == null)
		{
			return false;
		}

		OnlineUiControlFactory.ReadRowTemplate(parent, out var typography, out var sprite, out var imageType, out var pixelsPerUnit);
		var frame = OnlineUiSurfaceParts.CreateRect("CUO Drag Cue", parent, typeof(Image), typeof(CanvasGroup));
		frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.zero;
		frame.GetComponent<CanvasGroup>().blocksRaycasts = false;
		frame.GetComponent<Image>().raycastTarget = false;
		OnlineUiControlFactory.MakeFrame(frame.gameObject, sprite, imageType, pixelsPerUnit,
			OnlineUiControlFactory.Gray(OnlineUiWindowLayout.SettingShade));
		var label = OnlineUiSurfaceParts.CreateLabel("CUO Drag Use Cue Label", frame, typography, OnlineUiTextStyle.Default);
		label.raycastTarget = false;
		label.richText = false;
		label.parseCtrlCharacters = false;
		label.enableWordWrapping = true;
		label.overflowMode = TextOverflowModes.Ellipsis;
		label.alignment = TextAlignmentOptions.Center;
		OnlineUiSurfaceParts.Stretch(label.rectTransform, 10f, 10f, 4f, 4f);
		_frame = frame;
		_label = label;
		return true;
	}
}
