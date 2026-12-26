using System;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

/// <summary>
/// The picker owns the whole pointer gesture, including the release over another row.
/// All geometry lives on the same popup canvas as the game's dropdowns, outside the
/// scrolling mask. Only a completed edit can change the stored or shared colour.
/// </summary>
internal sealed class OnlineUiColorPopup : MonoBehaviour,
	IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
{
	private const float Width = 500f;
	private const float Height = 288f;
	private const float Margin = 8f;

	private enum DragTarget { None, Field, Hue, Outside }

	private readonly Vector3[] _corners = new Vector3[4];
	private readonly TextMeshProUGUI[] _channels = new TextMeshProUGUI[3];
	private RectTransform _owner = null!;
	private RectTransform _panel = null!;
	private RectTransform _shield = null!;
	private RectTransform _canvas = null!;
	private RectTransform _field = null!;
	private RectTransform _strip = null!;
	private RectTransform _cursor = null!;
	private RectTransform _tick = null!;
	private Texture2D? _fieldTexture;
	private Texture2D? _stripTexture;
	private TextMeshProUGUI _hex = null!;
	private Image _sample = null!;
	private OnlineUiControlTypography _type;
	private Action<OnlineUiIntent> _report = null!;
	private string _id = "";
	private string _saved = "";
	private Color32 _value;
	private float _hue;
	private float _saturation;
	private float _brightness;
	private DragTarget _drag;
	private bool _closed;

	internal static OnlineUiColorPopup Open(RectTransform layer, RectTransform owner,
		OnlineUiControlTypography typography, OnlineUiNativeRgba color, string id, Action<OnlineUiIntent> report)
	{
		var shield = OnlineUiSurfaceParts.CreateRect("CUO Color Picker", layer, typeof(Image));
		shield.GetComponent<Image>().color = Color.clear;
		var popup = shield.gameObject.AddComponent<OnlineUiColorPopup>();
		popup._shield = shield;
		popup._canvas = (RectTransform)layer.GetComponent<Canvas>().rootCanvas.transform;
		popup._owner = owner;
		popup._type = typography;
		popup._id = id;
		popup._report = report;
		popup._value = new Color(color.R, color.G, color.B, color.A);
		popup.Build();
		popup.Place();
		popup.ReadChannels();
		popup._saved = popup._hex.text;
		if (EventSystem.current != null)
		{
			EventSystem.current.SetSelectedGameObject(null);
		}
		return popup;
	}

	private void Build()
	{
		_panel = Box("Color Panel", _shield, 0, 0, Width, Height, new Color32(194, 194, 194, 255));
		Box("Background", _panel, 2, 2, Width - 4, Height - 4, new Color32(23, 23, 23, 255));

		_fieldTexture = Gradient(2, 2);
		_field = Surface("Saturation and brightness", 16, 256, _fieldTexture);
		_cursor = Box("Color cursor", _field, 0, 0, 14, 14, Color.black);
		Box("Light edge", _cursor, 2, 2, 10, 10, Color.white);
		_sample = Box("Sample", _panel, 330, 16, 154, 63, Color.white).GetComponent<Image>();

		_stripTexture = Gradient(1, 7);
		for (var i = 0; i <= 6; i++)
		{
			_stripTexture.SetPixel(0, i, Color.HSVToRGB(i / 6f, 1f, 1f));
		}
		_stripTexture.Apply(false, true);
		_strip = Surface("Hue", 288, 26, _stripTexture);
		_tick = Box("Hue cursor", _strip, 0, 0, 36, 8, Color.black);
		Box("Light edge", _tick, 1, 2, 34, 4, Color.white);
		_hex = Label("Hex", _panel, 330, 82, 154, 36);
		for (var i = 0; i < 3; i++)
		{
			var channel = i;
			var top = 126 + 54 * i;
			var name = "RGB"[i].ToString();
			StepButton(name + " down", 330, top, "-", () => Step(channel, -1));
			_channels[i] = Label(name, _panel, 369, top, 76, 38);
			StepButton(name + " up", 446, top, "+", () => Step(channel, 1));
		}
	}

	private static RectTransform Box(string name, RectTransform parent, float x, float top, float width, float height, Color color)
	{
		var rect = OnlineUiSurfaceParts.CreateRect(name, parent, typeof(Image));
		var image = rect.GetComponent<Image>();
		image.color = color;
		image.raycastTarget = false;
		Position(rect, x, top, width, height);
		return rect;
	}

	private static void Position(RectTransform rect, float x, float top, float width, float height)
	{
		rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
		rect.anchoredPosition = new Vector2(x, -top);
		rect.sizeDelta = new Vector2(width, height);
	}

	private TextMeshProUGUI Label(string name, RectTransform parent, float x, float top, float width, float height)
	{
		var text = OnlineUiSurfaceParts.CreateLabel(name, parent, _type, OnlineUiTextStyle.Default);
		Position(text.rectTransform, x, top, width, height);
		text.alignment = TextAlignmentOptions.Center;
		text.fontSize = 20f;
		text.margin = Vector4.zero;
		text.color = Color.white;
		text.richText = false;
		return text;
	}

	private void StepButton(string name, float x, float top, string glyph, Action clicked)
	{
		var rect = Box(name, _panel, x, top, 38, 38, new Color32(82, 82, 82, 255));
		var image = rect.GetComponent<Image>();
		image.raycastTarget = true;
		var button = rect.gameObject.AddComponent<Button>();
		button.targetGraphic = image;
		button.navigation = new Navigation { mode = Navigation.Mode.None };
		button.onClick.AddListener(() => clicked());
		Label("Step", rect, 0, 0, 38, 38).text = glyph;
	}

	private static Texture2D Gradient(int width, int height) => new(width, height, TextureFormat.RGBA32, false)
	{
		filterMode = FilterMode.Bilinear,
		wrapMode = TextureWrapMode.Clamp,
	};

	private RectTransform Surface(string name, float x, float width, Texture2D texture)
	{
		var rect = OnlineUiSurfaceParts.CreateRect(name, _panel, typeof(RawImage));
		var image = rect.GetComponent<RawImage>();
		image.texture = texture;
		image.raycastTarget = false;
		// Keep the gradient endpoints at texel centres, including the two ends of red.
		var u = 0.5f / texture.width;
		var v = 0.5f / texture.height;
		image.uvRect = new Rect(u, v, 1f - 2f * u, 1f - 2f * v);
		Position(rect, x, 16, width, 256);
		return rect;
	}

	private void LateUpdate()
	{
		if (_owner == null || !_owner.gameObject.activeInHierarchy)
		{
			Close();
			return;
		}
		Place();
	}

	private void Place()
	{
		var layer = (RectTransform)_shield.parent;
		_canvas.GetWorldCorners(_corners);
		var low = layer.InverseTransformPoint(_corners[0]);
		var high = layer.InverseTransformPoint(_corners[2]);
		_shield.localPosition = (low + high) / 2f;
		_shield.sizeDelta = high - low;
		var bounds = _shield.rect;
		var scale = Mathf.Min(1f, (bounds.width - 2 * Margin) / Width, (bounds.height - 2 * Margin) / Height);
		_panel.localScale = new Vector3(scale, scale, 1f);
		_owner.GetWorldCorners(_corners);
		var corner = _shield.InverseTransformPoint(_corners[1]);
		var x = Mathf.Clamp(corner.x - Width * scale - Margin, bounds.xMin + Margin, bounds.xMax - Width * scale - Margin);
		var y = Mathf.Clamp(corner.y + Height * scale + Margin, bounds.yMin + Height * scale + Margin, bounds.yMax - Margin);
		_panel.anchoredPosition = new Vector2(x - bounds.xMin, y - bounds.yMax);
	}

	public void OnInitializePotentialDrag(PointerEventData data) => data.useDragThreshold = false;

	public void OnPointerDown(PointerEventData data)
	{
		if (data.button != PointerEventData.InputButton.Left || _drag != DragTarget.None)
		{
			return;
		}

		bool Contains(RectTransform rect) =>
			RectTransformUtility.RectangleContainsScreenPoint(rect, data.position, data.pressEventCamera);

		_drag = Contains(_field) ? DragTarget.Field
			: Contains(_strip) ? DragTarget.Hue
			: Contains(_panel) ? DragTarget.None : DragTarget.Outside;
		OnDrag(data);
	}

	public void OnDrag(PointerEventData data)
	{
		if (data.button != PointerEventData.InputButton.Left || _drag is not (DragTarget.Field or DragTarget.Hue))
		{
			return;
		}

		var area = _drag == DragTarget.Field ? _field : _strip;
		if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, data.position, data.pressEventCamera, out var point))
		{
			return;
		}

		var y = Mathf.InverseLerp(area.rect.yMin, area.rect.yMax, point.y);
		if (_drag == DragTarget.Hue)
		{
			_hue = y;
		}
		else
		{
			_saturation = Mathf.InverseLerp(area.rect.xMin, area.rect.xMax, point.x);
			_brightness = y;
		}

		var alpha = _value.a;
		_value = Color.HSVToRGB(_hue, _saturation, _brightness);
		_value.a = alpha;
		Draw();
		_report(new OnlineUiIntent(OnlineUiIntentKind.ControlEdited, _id, Text: _hex.text));
	}

	public void OnPointerUp(PointerEventData data)
	{
		if (data.button != PointerEventData.InputButton.Left || _closed)
		{
			return;
		}
		if (_drag == DragTarget.Outside)
		{
			Close();
			return;
		}
		if (_drag is DragTarget.Field or DragTarget.Hue)
		{
			OnDrag(data);
			_drag = DragTarget.None;
			Commit();
		}
	}

	private void Step(int channel, int direction)
	{
		_value[channel] = (byte)Mathf.Clamp(_value[channel] + direction, 0, 255);
		ReadChannels();
		Commit();
	}

	private void Commit()
	{
		if (_saved != _hex.text)
		{
			_saved = _hex.text;
			_report(new OnlineUiIntent(OnlineUiIntentKind.ControlCommitted, _id, Text: _saved));
		}
		else
		{
			CancelPreview();
		}
	}

	private void CancelPreview() => _report(new OnlineUiIntent(OnlineUiIntentKind.ControlEdited, _id));

	private void ReadChannels()
	{
		Color.RGBToHSV(_value, out var hue, out var saturation, out _brightness);
		if (saturation > 0f)
		{
			_hue = hue;
		}
		if (_brightness > 0f)
		{
			_saturation = saturation;
		}
		Draw();
	}

	private float _paintedHue = -1f;

	private void Draw()
	{
		if (_fieldTexture != null && !_paintedHue.Equals(_hue))
		{
			_paintedHue = _hue;
			_fieldTexture.SetPixel(0, 0, Color.black);
			_fieldTexture.SetPixel(1, 0, Color.black);
			_fieldTexture.SetPixel(0, 1, Color.white);
			_fieldTexture.SetPixel(1, 1, Color.HSVToRGB(_hue, 1f, 1f));
			_fieldTexture.Apply(false);
		}

		_cursor.anchoredPosition = new Vector2(_field.rect.width * _saturation - 7f, _field.rect.height * (_brightness - 1f) + 7f);
		_tick.anchoredPosition = new Vector2(-5f, _strip.rect.height * (_hue - 1f) + 4f);
		_sample.color = _value;
		_hex.text = new PlayerColorValue(_value.r / 255f, _value.g / 255f, _value.b / 255f, _value.a / 255f).ToHexString();
		for (var i = 0; i < 3; i++)
		{
			_channels[i].text = $"{"RGB"[i]} {_value[i]}";
		}
	}

	private void OnApplicationFocus(bool focused)
	{
		if (!focused)
		{
			Close();
		}
	}

	private void OnDisable() => Close();

	internal void Close()
	{
		if (_closed)
		{
			return;
		}
		_closed = true;
		if (_drag is DragTarget.Field or DragTarget.Hue)
		{
			CancelPreview();
		}
		_drag = DragTarget.None;
		gameObject.SetActive(false);
		Destroy(gameObject);
	}

	private void OnDestroy()
	{
		if (_fieldTexture != null)
		{
			Destroy(_fieldTexture);
		}
		if (_stripTexture != null)
		{
			Destroy(_stripTexture);
		}
	}
}
