using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

/// <summary>Non-raycasting destinations around a neutral centre. Only the active drag reads them.</summary>
internal sealed class TeammateDragWheel
{
	private const float HalfWidth = 146f;
	private const float Radius = DragWheelSelection.OuterRadius;
	private TeammateWheelGraphic _ring = null!;
	private const float Row = 35f;
	private readonly List<Cell> _cells = [];
	private RectTransform? _root;
	private OnlineUiControlTypography _type;
	private const float HintHeight = 25f;
	private Image _hint = null!;
	private TextMeshProUGUI _hintText = null!;
	private float _nameAlpha;
	private Vector2 _origin;
	private int _count;
	private bool _leftCentre;

	internal bool Show(DragWheelSelection wheel, Func<ulong, string> name, Vector2 pointer,
		string backpack, string medical, string packReason, string medicalReason, string scrollHint)
	{
		if (_root == null)
		{
			var parent = OnlineUiNativeSurfaceHost.FindMainCanvasTransform();
			if (parent == null)
			{
				return false;
			}

			_cells.Clear();
			OnlineUiControlFactory.ReadRowTemplate(parent, out _type, out _, out _, out _);
			_root = OnlineUiSurfaceParts.CreateRect("CUO Teammate Wheel", parent, typeof(CanvasGroup), typeof(Canvas));
			// The choice must stay above the other world overlays.
			var canvas = _root.GetComponent<Canvas>();
			canvas.overrideSorting = true;
			canvas.sortingOrder = OnlineUiNativeSurfaceHost.SortingOrder + 1;
			_root.GetComponent<CanvasGroup>().blocksRaycasts = false;
			_root.anchorMin = _root.anchorMax = Vector2.zero;
			var ring = OnlineUiSurfaceParts.CreateRect("Action ring", _root, typeof(CanvasRenderer));
			ring.sizeDelta = new Vector2(Radius * 2, Radius * 2);
			_ring = ring.gameObject.AddComponent<TeammateWheelGraphic>();
			_ring.raycastTarget = false;
			var hint = OnlineUiSurfaceParts.CreateRect("CUO Wheel Scroll", _root, typeof(Image));
			_hint = hint.GetComponent<Image>();
			_hint.raycastTarget = false;
			_hintText = OnlineUiSurfaceParts.CreateLabel("Hint", hint, _type, OnlineUiTextStyle.Muted);
			OnlineUiSurfaceParts.Stretch(_hintText.rectTransform, 5f, 5f, 1f, 1f);
			_hintText.alignment = TextAlignmentOptions.Center;
			_hintText.enableAutoSizing = true;
			_hintText.fontSizeMax = 16f;
			_hintText.fontSizeMin = 10f;
			_hintText.color = Color.white;
		}

		_root.gameObject.SetActive(true);
		_root.SetAsLastSibling();
		_origin = pointer;
		_leftCentre = false;
		var multiple = wheel.Players.Count > 1;
		var listTop = Radius + 8f + Row * wheel.Players.Count;
		var top = listTop + (multiple ? HintHeight : 0);
		var tooltip = GlobalDark.main;
		_nameAlpha = OnlineUiControlFactory.WorldBackdrop(tooltip != null ? tooltip.hoverNameBackground : null).a;
		var descriptionAlpha = OnlineUiControlFactory.WorldBackdrop(tooltip != null ? tooltip.hoverDescriptionBackground : null).a;
		_ring.SetOpacity(descriptionAlpha);
		_hint.gameObject.SetActive(multiple);
		if (multiple)
		{
			_hint.rectTransform.sizeDelta = new Vector2(HalfWidth * 2, HintHeight - 1);
			_hint.rectTransform.anchoredPosition = new Vector2(0, listTop + HintHeight * 0.5f);
			_hint.color = new Color(0, 0, 0, descriptionAlpha);
			_hintText.text = scrollHint;
		}
		const float bottom = Radius;
		var scale = Mathf.Min(_root.GetComponent<Canvas>().rootCanvas.scaleFactor,
			(Screen.width - 16f) / (2f * HalfWidth), (Screen.height - 16f) / (top + bottom));
		var x = Mathf.Clamp(pointer.x, 8f + HalfWidth * scale, Screen.width - 8f - HalfWidth * scale);
		var y = Mathf.Clamp(pointer.y, 8f + bottom * scale, Screen.height - 8f - top * scale);
		_root.position = new Vector3(x, y, 0f);
		_root.localScale = Vector3.one * (scale / _root.GetComponent<Canvas>().rootCanvas.scaleFactor);
		_root.sizeDelta = new Vector2(HalfWidth * 2, top + bottom);
		_count = 0;
		Add(new(DragWheelPart.Backpack), backpack, -DragWheelSelection.ActionRadius, -14f, Radius - DragWheelSelection.InnerRadius);
		Add(new(DragWheelPart.Medical), medical, DragWheelSelection.ActionRadius, -14f, Radius - DragWheelSelection.InnerRadius);

		var row = 0;
		foreach (var player in wheel.Players)
		{
			Add(new(DragWheelPart.Name, player), name(player), 0f, Radius + 8f + (row++ + 0.5f) * Row, HalfWidth * 2);
		}

		for (var i = _count; i < _cells.Count; i++)
		{
			_cells[i].Box.gameObject.SetActive(false);
		}

		Highlight(default, wheel, packReason, medicalReason);
		return true;
	}

	internal bool Hit(Vector2 pointer, out DragWheelHit hit)
	{
		hit = default;
		if (_root == null || !_root.gameObject.activeInHierarchy)
		{
			return false;
		}

		var position = _root.InverseTransformPoint(pointer);
		_leftCentre |= ((Vector2)_root.InverseTransformVector(pointer - _origin)).sqrMagnitude > 16f * 16f;
		if (!_leftCentre)
		{
			return true;
		}

		for (var i = 0; i < _count; i++)
		{
			var cell = _cells[i];
			if (cell.Hit.Part == DragWheelPart.Name && cell.Box.rect.Contains(cell.Box.InverseTransformPoint(pointer)))
			{
				hit = cell.Hit;
				return true;
			}
		}

		hit = new DragWheelHit(DragWheelSelection.PartAt(position.x, position.y));
		const float margin = Radius + 12f;
		return position.x * position.x + position.y * position.y <= margin * margin ||
			(position.y >= 0 && Mathf.Abs(position.x) <= HalfWidth && position.y <= _root.sizeDelta.y - Radius + 6f);
	}

	internal void Highlight(DragWheelHit hover, DragWheelSelection wheel, string packReason, string medicalReason)
	{
		_ring.Display(packReason.Length > 0, medicalReason.Length > 0, hover.Part, wheel.Progress);
		for (var i = 0; i < _count; i++)
		{
			var cell = _cells[i];
			if (cell.Hit.Part != DragWheelPart.Name)
			{
				var reason = cell.Hit.Part == DragWheelPart.Backpack ? packReason : medicalReason;
				if (cell.Reason != reason)
				{
					cell.Reason = reason;
					cell.Caption.text = reason.Length > 0 ? cell.Text + "\n" + reason : cell.Text;
					cell.Caption.color = reason.Length > 0 ? (Color)new Color32(202, 202, 202, 255) : Color.white;
				}

				continue;
			}

			var current = cell.Hit.Player == wheel.Target;
			var over = cell.Hit == hover;
			var shade = over ? 0.24f : 0f;
			cell.Fill.color = new Color(shade, shade, shade, _nameAlpha);
			cell.Caption.color = Color.white;
			cell.Progress.anchorMax = new Vector2(over && !current ? wheel.Progress : 0f, 0f);
			if (cell.Marker != null)
			{
				cell.Marker.enabled = current && wheel.Players.Count > 1;
			}
		}
	}

	internal void Hide()
	{
		if (_root != null && _root.gameObject.activeSelf)
		{
			_root.gameObject.SetActive(false);
		}
	}

	private void Add(DragWheelHit hit, string text, float x, float y, float width)
	{
		if (_count == _cells.Count)
		{
			var box = OnlineUiSurfaceParts.CreateRect("Destination", _root!, typeof(Image));
			var fill = box.GetComponent<Image>();
			fill.raycastTarget = false;
			var caption = OnlineUiSurfaceParts.CreateLabel("Label", box, _type, OnlineUiTextStyle.Default);
			OnlineUiSurfaceParts.Stretch(caption.rectTransform, 3f, 3f, 1f, 1f);
			caption.richText = false;
			caption.parseCtrlCharacters = false;
			caption.alignment = TextAlignmentOptions.Center;
			caption.enableAutoSizing = true;
			caption.fontSizeMin = 9f;
			caption.fontSizeMax = 18f;
			caption.enableWordWrapping = false;
			var progress = OnlineUiSurfaceParts.CreateRect("Hold", box, typeof(Image));
			progress.GetComponent<Image>().raycastTarget = false;
			progress.anchorMin = progress.anchorMax = progress.pivot = Vector2.zero;
			progress.anchoredPosition = Vector2.zero;
			progress.sizeDelta = new Vector2(0f, 3f);
			var marker = hit.Part == DragWheelPart.Name ? OnlineUiControlFactory.CreateTargetMark(box) : null;
			_cells.Add(new Cell(box, caption, fill, progress, marker));
		}

		var cell = _cells[_count++];
		cell.Box.name = "CUO Wheel " + hit.Part;
		cell.Fill.enabled = hit.Part == DragWheelPart.Name;
		cell.Progress.gameObject.SetActive(hit.Part == DragWheelPart.Name);
		cell.Box.gameObject.SetActive(true);
		cell.Box.anchoredPosition = new Vector2(x, y);
		cell.Box.sizeDelta = new Vector2(width, hit.Part == DragWheelPart.Name ? Row - 1f : Row + 4f);
		cell.Reason = null;
		cell.Text = text;
		if (hit.Part == DragWheelPart.Name)
		{
			cell.Caption.text = text;
			cell.Caption.overflowMode = TextOverflowModes.Ellipsis;
			cell.Caption.fontStyle = FontStyles.Normal;
			OnlineUiSurfaceParts.Stretch(cell.Caption.rectTransform, 12f, 12f, 1f, 1f);
		}
		cell.Hit = hit;
	}

	private sealed record Cell(RectTransform Box, TextMeshProUGUI Caption, Image Fill, RectTransform Progress, Image? Marker)
	{
		internal string? Reason;
		internal string Text = "";
		internal DragWheelHit Hit;
	}
}
