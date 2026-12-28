using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using Microsoft.Extensions.Logging;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

/// <summary>One menu owns its images. The native menu destroys all of the child controls on close.</summary>
internal sealed class ModMenuWidgets(OnlineUiControlTypography typography, ILogger log) : IDisposable
{
	private readonly Dictionary<(Assembly, string), Texture2D?> _images = [];

	internal static void Place(RectTransform rect, float x, float y, float width, float height)
	{
		rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
		rect.anchoredPosition = new Vector2(x, -y);
		rect.sizeDelta = new Vector2(width, height);
		rect.localScale = Vector3.one;
	}

	internal static RectTransform Fill(Transform parent, string name, Color color, bool blocks = false)
	{
		var rect = OnlineUiSurfaceParts.CreateRect(name, parent, typeof(Image));
		var image = rect.GetComponent<Image>();
		image.color = color;
		image.raycastTarget = blocks;
		OnlineUiSurfaceParts.Stretch(rect, 0, 0, 0, 0);
		return rect;
	}

	internal TextMeshProUGUI Label(Transform parent, string name, string value, float size,
		TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
	{
		var label = OnlineUiSurfaceParts.CreateLabel(name, parent, typography, OnlineUiTextStyle.Default);
		label.richText = false;
		label.parseCtrlCharacters = false;
		label.enableAutoSizing = false;
		label.fontSize = size;
		label.margin = Vector4.zero;
		label.alignment = alignment;
		label.color = Color.white;
		label.enableWordWrapping = true;
		label.overflowMode = TextOverflowModes.Overflow;
		label.text = value;
		return label;
	}

	internal Button Action(Transform parent, string name, string caption, Action clicked, float width, float height)
	{
		var frame = Fill(parent, name, Color.white, blocks: true);
		var button = frame.gameObject.AddComponent<Button>();
		button.targetGraphic = frame.GetComponent<Image>();
		var colors = button.colors;
		colors.highlightedColor = new Color(0.55f, 1f, 0.92f);
		colors.pressedColor = new Color(0.4f, 0.76f, 0.75f);
		button.colors = colors;
		var center = Fill(frame, "Fill", Color.black);
		OnlineUiSurfaceParts.Stretch(center, 3, 3, 3, 3);
		var label = Label(center, "Label", caption, 21, TextAlignmentOptions.Center);
		OnlineUiSurfaceParts.Stretch(label.rectTransform, 3, 3, 0, 0);
		button.onClick.AddListener(() =>
		{
			PlayerCamera.PlayUISound("miniClick", 1f);
			clicked();
		});
		frame.sizeDelta = new Vector2(width, height);
		return button;
	}

	internal void Arrow(Transform parent, bool external)
	{
		// The game's pixel font has no north-east arrow. Draw both arrows on the same grid.
		var mark = OnlineUiSurfaceParts.CreateRect("Arrow", parent);
		mark.anchorMin = mark.anchorMax = mark.pivot = new Vector2(0.5f, 0.5f);
		mark.anchoredPosition = Vector2.zero;
		mark.sizeDelta = new Vector2(24, 24);
		for (var i = 0; i < 7; i++)
		{
			var px = Fill(mark, "Pixel", Color.white);
			Place(px, external ? 3 * i : 4 + 3 * (3 - Math.Abs(i - 3)), external ? 18 - 3 * i : i * 3, 6, 6);
		}
		if (external)
		{
			Place(Fill(mark, "Bar", Color.white), 4, 0, 20, 5);
			Place(Fill(mark, "Bar", Color.white), 19, 0, 5, 20);
		}
	}

	internal void Icon(Transform parent, ModListing mod, float y)
	{
		var texture = mod.Icon is { Length: > 0 } resource ? Load(mod.Assembly, resource) : null;
		texture ??= Load(typeof(ModMenuWidgets).Assembly, "unknown.png");
		var rect = OnlineUiSurfaceParts.CreateRect("Icon", parent, typeof(RawImage));
		var icon = rect.GetComponent<RawImage>();
		icon.texture = texture;
		icon.raycastTarget = false;
		var aspect = texture == null ? 1f : texture.width / (float)texture.height;
		var width = 96f * Mathf.Min(1, aspect);
		var height = 96f * Mathf.Min(1, 1 / aspect);
		Place(rect, 56 - width / 2, y - height / 2, width, height);
	}

	private Texture2D? Load(Assembly assembly, string name)
	{
		if (_images.TryGetValue((assembly, name), out var value))
		{
			return value;
		}
		Texture2D? image = null;
		try
		{
			using var stream = assembly.GetManifestResourceStream(name);
			if (stream != null && stream.Length is >= 33 and <= 1048576)
			{
				using var reader = new BinaryReader(stream);
				var bytes = reader.ReadBytes((int)stream.Length);
				if (ValidPng(bytes))
				{
					image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
					if (ImageConversion.LoadImage(image, bytes, markNonReadable: true))
					{
						image.filterMode = FilterMode.Point;
						return _images[(assembly, name)] = image;
					}
				}
			}
		}
		catch (Exception ex)
		{
			log.LogWarning(ex, "Could not read an embedded mod icon.");
		}
		if (image != null)
		{
			Object.Destroy(image);
		}
		return _images[(assembly, name)] = null;
	}

	internal static bool ValidPng(byte[] bytes)
	{
		int Size(int offset) => bytes[offset] << 24 | bytes[offset + 1] << 16 | bytes[offset + 2] << 8 | bytes[offset + 3];
		return bytes.Length >= 33 && Size(0) == unchecked((int)0x89504E47) && Size(4) == 0x0D0A1A0A
			&& Size(8) == 13 && Size(12) == 0x49484452 && Size(16) is > 0 and <= 512 && Size(20) is > 0 and <= 512;
	}

	public void Dispose()
	{
		foreach (var texture in _images.Values)
		{
			if (texture != null)
			{
				Object.Destroy(texture);
			}
		}
		_images.Clear();
	}
}
