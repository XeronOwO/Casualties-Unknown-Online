using UnityEngine;
using UnityEngine.UI;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

internal sealed class OnlineUiPreview : MonoBehaviour
{
	private Texture2D? _texture;
	private byte[]? _pixels;

	internal void Show(byte[] pixels, int edge)
	{
		if (ReferenceEquals(pixels, _pixels) && _texture != null)
		{
			return;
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
			var image = GetComponentInChildren<RawImage>(true) ?? CreateImage();
			image.texture = _texture;
		}
		_texture.LoadRawTextureData(pixels);
		_texture.Apply(false);
		_pixels = pixels;
	}

	private RawImage CreateImage()
	{
		var rect = OnlineUiSurfaceParts.CreateRect("Pixels", transform, typeof(RawImage));
		rect.anchorMin = Vector2.zero;
		rect.anchorMax = Vector2.one;
		rect.sizeDelta = Vector2.zero;
		var image = rect.GetComponent<RawImage>();
		image.raycastTarget = false;
		return image;
	}

	private void OnDisable() => Release();

	private void Release()
	{
		if (_texture != null)
		{
			Destroy(_texture);
		}
		_texture = null;
		_pixels = null;
	}
}
