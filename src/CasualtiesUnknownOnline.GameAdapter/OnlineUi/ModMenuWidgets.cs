using System;
using System.Collections.Generic;
using System.Reflection;
using CasualtiesUnknownOnline.GameAdapter.Content;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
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
		var mark = OnlineUiSurfaceParts.CreateRect("Arrow", parent);
		mark.anchorMin = mark.anchorMax = mark.pivot = new Vector2(0.5f, 0.5f);
		mark.anchoredPosition = Vector2.zero;
		if (external)
		{
			// A broken window frame keeps the outward arrow legible beside the editor chevron.
			mark.sizeDelta = new Vector2(30, 30);
			Stroke(0, 3, 12, 3);
			Stroke(0, 3, 3, 27);
			Stroke(0, 27, 27, 3);
			Stroke(24, 18, 3, 12);
			Stroke(15, 0, 15, 3);
			Stroke(27, 0, 3, 15);
			for (var step = 0; step < 6; step++)
			{
				Stroke(10 + 3 * step, 15 - 3 * step, 5, 5);
			}
			return;
		}

		mark.sizeDelta = new Vector2(24, 24);
		for (var i = 0; i < 7; i++)
		{
			Stroke(4 + 3 * (3 - Math.Abs(i - 3)), i * 3, 6, 6);
		}

		void Stroke(int x, int y, int width, int height) =>
			Place(Fill(mark, "Stroke", Color.white), x, y, width, height);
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
		return _images[(assembly, name)] = ContentSprites.LoadImage(assembly, name, log);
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
