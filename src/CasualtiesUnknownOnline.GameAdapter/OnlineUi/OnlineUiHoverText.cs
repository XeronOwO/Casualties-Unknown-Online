using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

/// <summary>A non-interactive explanation above the CUO window. Scroll masks still own hit testing.</summary>
internal sealed class OnlineUiHoverText : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
	private TextMeshProUGUI? _source;
	private string? _description;
	private RectTransform? _box;
	private Camera? _camera;
	private RectTransform? _content;
	private Vector2 _scrollPosition;
	private bool _originalRaycast;

	internal void Bind(TextMeshProUGUI? source, string? description)
	{
		if (_source == source && _description == description)
		{
			return;
		}

		Hide();
		if (_source != null)
		{
			_source.raycastTarget = _originalRaycast;
		}
		_source = source;
		_description = description;
		if (_source != null)
		{
			_originalRaycast = _source.raycastTarget;
			_source.raycastTarget = _originalRaycast || !string.IsNullOrWhiteSpace(description);
		}
	}

	public void OnPointerEnter(PointerEventData data)
	{
		if (_box != null || string.IsNullOrWhiteSpace(_description) || _source == null)
		{
			return;
		}
		var surface = GetComponentInParent<OnlineUiSurfaceMarker>();
		if (surface == null || surface.transform is not RectTransform parent)
		{
			return;
		}

		_camera = data.enterEventCamera;
		_content = GetComponentInParent<ScrollRect>()?.content;
		if (_content != null)
		{
			_scrollPosition = _content.anchoredPosition;
		}
		var frame = new GameObject("CUO Hover Text", typeof(RectTransform), typeof(Image)) { layer = gameObject.layer };
		_box = (RectTransform)frame.transform;
		_box.SetParent(parent, false);
		_box.pivot = new Vector2(0f, 1f);
		var background = frame.GetComponent<Image>();
		background.raycastTarget = false;
		background.color = new Color(0.055f, 0.065f, 0.08f, 1f);
		var label = new GameObject("Explanation", typeof(RectTransform), typeof(TextMeshProUGUI)) { layer = gameObject.layer };
		var text = label.GetComponent<TextMeshProUGUI>();
		var rect = text.rectTransform;
		rect.SetParent(_box, false);
		rect.anchorMin = Vector2.zero;
		rect.anchorMax = Vector2.one;
		rect.offsetMin = new Vector2(12f, 9f);
		rect.offsetMax = -rect.offsetMin;
		text.font = _source.font;
		text.fontSize = Mathf.Clamp(_source.fontSize, 16f, 20f);
		text.color = Color.white;
		text.raycastTarget = false;
		text.richText = false;
		text.text = _description;
		var width = Mathf.Min(365f, parent.rect.width - 44f);
		var size = text.GetPreferredValues(_description, width, Mathf.Infinity);
		_box.sizeDelta = new Vector2(width + 24f, Mathf.Ceil(size.y) + 20f);
		Position(data.position);
	}

	private void LateUpdate()
	{
		if (_box == null)
		{
			return;
		}

		// A short scroll can leave the pointer inside the same button. The
		// previous explanation must go away even without a pointer-exit event.
		if ((_content != null && _content.anchoredPosition != _scrollPosition)
			|| Input.GetMouseButton(0) || Input.GetMouseButton(1))
		{
			Hide();
			return;
		}
		Position(Input.mousePosition);
	}

	private void Position(Vector2 pointer)
	{
		if (_box == null || _box.parent is not RectTransform parent
			|| !RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, pointer, _camera, out var point))
		{
			return;
		}
		var area = parent.rect;
		var x = point.x + 16f;
		var y = point.y - 22f;
		if (x + _box.rect.width > area.xMax)
		{
			x = point.x - 16f - _box.rect.width;
		}
		if (y - _box.rect.height < area.yMin)
		{
			y = point.y + 18f + _box.rect.height;
		}
		_box.anchoredPosition = new Vector2(
			Mathf.Clamp(x, area.xMin + 6f, area.xMax - _box.rect.width - 6f),
			Mathf.Clamp(y, area.yMin + _box.rect.height + 6f, area.yMax - 6f));
	}

	public void OnPointerExit(PointerEventData data) => Hide();

	private void OnDisable() => Hide();

	private void Hide()
	{
		if (_box != null)
		{
			_box.gameObject.SetActive(false);
			Destroy(_box.gameObject);
			_box = null;
			_content = null;
		}
	}
}
