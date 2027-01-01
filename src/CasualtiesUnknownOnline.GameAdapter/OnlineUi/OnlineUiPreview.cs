using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

internal sealed class OnlineUiPreview : MonoBehaviour
{
	internal const float ButtonHeight = 212f;
	private const float PictureSize = 160f;
	private Texture2D? _texture;
	private RawImage? _image;
	private byte[]? _pixels;
	private Graphic? _button;
	private bool _requested;
	private int _created;

	internal void PrepareButton(TextMeshProUGUI? caption, float fontSize)
	{
		_button = GetComponent<Graphic>();
		_created = Time.frameCount;
		if (caption != null)
		{
			var rect = caption.rectTransform;
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.right;
			rect.offsetMin = new Vector2(10f, 6f);
			rect.offsetMax = new Vector2(-10f, 42f);
			caption.alignment = TextAlignmentOptions.Center;
			caption.enableWordWrapping = false;
			caption.enableAutoSizing = false;
			caption.richText = false;
			caption.overflowMode = TextOverflowModes.Ellipsis;
			caption.fontSize = fontSize;
		}
	}

	// Wait for the canvas to lay out and clip the row before requesting pixels.
	internal bool Show(byte[]? pixels, int edge)
	{
		if (_button != null && (Time.frameCount == _created || _button.canvasRenderer.cull))
		{
			Release();
			return false;
		}
		if (pixels == null)
		{
			if (_requested)
			{
				return false;
			}
			Release();
			_requested = true;
			return true;
		}
		if (ReferenceEquals(pixels, _pixels) && _texture != null)
		{
			return false;
		}

		if (_texture == null || _texture.width != edge)
		{
			Release();
			_texture = new Texture2D(edge, edge, TextureFormat.RGBA32, false)
			{
				filterMode = FilterMode.Point,
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.HideAndDontSave,
			};
			if (_image == null)
			{
				_image = CreateImage();
			}
			_image.texture = _texture;
			_image.enabled = true;
		}
		_texture.LoadRawTextureData(pixels);
		_texture.Apply(false);
		_pixels = pixels;
		_requested = false;
		return false;
	}

	private RawImage CreateImage()
	{
		var rect = OnlineUiSurfaceParts.CreateRect("Pixels", transform, typeof(RawImage));
		if (_button != null)
		{
			rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
			rect.sizeDelta = new Vector2(PictureSize, PictureSize);
			rect.anchoredPosition = new Vector2(0f, 42f + PictureSize / 2f);
		}
		else
		{
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.one;
			rect.sizeDelta = Vector2.zero;
		}
		var image = rect.GetComponent<RawImage>();
		image.raycastTarget = false;
		return image;
	}

	private void OnDisable() => Release();

	private void Release()
	{
		if (_texture != null)
		{
			if (_image != null)
			{
				_image.enabled = false;
				_image.texture = null;
			}
			Destroy(_texture);
		}
		_texture = null;
		_pixels = null;
		_requested = false;
	}
}
