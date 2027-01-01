using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CasualtiesUnknownOnline.RecursiveCrafting;

/// <summary>Place a wrench in the missing glyph's footprint. Keep the sprite slot for the native item previews.</summary>
internal sealed class CraftingMaterialIcons : MonoBehaviour
{
	private const string Row = "<color=#FFFFFF>";
	private const string Missing = "<sprite index=24>";
	private const string Wrench = "<sprite index=24 color=#FFFFFF00>";
	private readonly List<Image> _icons = [];
	private TextMeshProUGUI _label = null!;
	private string? _previous;
	private static Sprite? _sprite;

	internal static string Mark(PlayerCamera camera, Recipe recipe, bool condensed, string text)
	{
		if (!text.Contains(Missing, StringComparison.Ordinal) || CraftingPanelState.AvailableIngredients(recipe) is not { } available)
		{
			return text;
		}

		if (condensed)
		{
			// The pin folds identical requirements. A wrench means the whole outstanding quantity fits.
			available = recipe.items.Select((line, index) => (line, index)).GroupBy(entry =>
				(entry.line.specific, entry.line.isLiquid, entry.line.specificId, entry.line.minimumCondition,
					entry.line.quality?.id, entry.line.quality?.amount))
				.Select(group => group.All(entry => available[entry.index])).ToArray();
		}

		var lines = text.Split([Row], StringSplitOptions.None);
		if (lines.Length != available.Length + 1)
		{
			return text;
		}
		var changed = false;
		for (var i = 0; i < available.Length; i++)
		{
			if (available[i] && lines[i + 1].StartsWith(Missing, StringComparison.Ordinal))
			{
				lines[i + 1] = Wrench + lines[i + 1].Substring(Missing.Length).Replace("<color=#FF0000>", "<color=#FFD34F>");
				changed = true;
			}
		}
		if (!changed)
		{
			return text;
		}

		var label = condensed ? camera.pinRecipeText : camera.craftingPanel.transform.GetChild(8).GetComponent<TextMeshProUGUI>();
		if (!label)
		{
			return text;
		}
		if (!label.TryGetComponent<CraftingMaterialIcons>(out _))
		{
			label.gameObject.AddComponent<CraftingMaterialIcons>();
		}
		return string.Join(Row, lines);
	}

	private void Awake() => _label = GetComponent<TextMeshProUGUI>();

	private void OnRectTransformDimensionsChange() => _previous = null;

	private void OnEnable() => _previous = null;

	private void LateUpdate()
	{
		var text = _label.text;
		if (text == _previous)
		{
			return;
		}
		_previous = text;
		var count = 0;
		if (_label.enabled && !string.IsNullOrEmpty(text) && text.Contains(Wrench, StringComparison.Ordinal))
		{
			_label.ForceMeshUpdate();
			var info = _label.textInfo;
			for (var i = 0; i < info.characterCount; i++)
			{
				var glyph = info.characterInfo[i];
				if (glyph.isVisible && glyph.elementType == TMP_TextElementType.Sprite && glyph.spriteIndex == 24
					&& string.CompareOrdinal(text, glyph.index, Wrench, 0, Wrench.Length) == 0)
				{
					Place(count++, glyph);
				}
			}
		}
		for (var i = count; i < _icons.Count; i++)
		{
			_icons[i].enabled = false;
		}
	}

	private void Place(int slot, TMP_CharacterInfo glyph)
	{
		if (slot == _icons.Count)
		{
			var icon = new GameObject("Craftable material", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
			icon.rectTransform.SetParent(_label.rectTransform, false);
			icon.raycastTarget = false;
			icon.sprite = _sprite ? _sprite : _sprite = CreateWrench();
			_icons.Add(icon);
		}

		var view = _icons[slot];
		view.enabled = true;
		view.rectTransform.localPosition = (glyph.bottomLeft + glyph.topRight) * 0.5f;
		view.rectTransform.sizeDelta = Vector2.one * (glyph.topLeft.y - glyph.bottomLeft.y);
	}

	private static Sprite CreateWrench()
	{
		string[] rows =
		[
			".......####...",
			"......#+++o...",
			".....#+++o...#",
			".....#++oo..#+",
			".....#++ooo++o",
			"......#++ooo#.",
			".....#++o###..",
			"....#++o#.....",
			"...#++o#......",
			"..#++o#.......",
			".#++o#........",
			"#++oo#........",
			"#ooo#.........",
			".###..........",
		];
		var size = rows.Length;
		var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
		for (var y = 0; y < size; y++)
		{
			for (var x = 0; x < size; x++)
			{
				texture.SetPixel(x, size - 1 - y, rows[y][x] switch
				{
					'+' => new Color32(255, 223, 87, 255),
					'o' => new Color32(239, 168, 40, 255),
					'#' => new Color32(87, 57, 18, 255),
					_ => new Color32(0, 0, 0, 0),
				});
			}
		}
		texture.Apply(false, true);
		return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f);
	}
}
