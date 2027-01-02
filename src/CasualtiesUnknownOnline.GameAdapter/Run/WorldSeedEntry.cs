using CasualtiesUnknownOnline.GameAdapter.OnlineUi;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Runtime.Localization;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>The creator's optional seed is separate from the game's numeric difficulty settings.</summary>
internal sealed class WorldSeedEntry(ILocalizationService text)
{
	private static readonly AccessTools.FieldRef<PreRunScript, bool> CustomOpen =
		AccessTools.FieldRefAccess<PreRunScript, bool>("customSettingsActive");

	private TMP_InputField? _input;
	private TMP_Text? _caption;
	private TMP_Text? _hint;
	private string? _language;

	internal WorldSeed? Selected { get; private set; }

	internal void Update(PreRunScript menu, bool guest, bool waiting)
	{
		if (guest || menu.runSettingObjects is null || menu.runSettingObjects.Count == 0)
		{
			return;
		}
		if (_input == null || !_input.transform.IsChildOf(menu.customSettingContent))
		{
			var loot = menu.runSettingObjects.Find(row => row.associated.name == "baselootdensity");
			if (loot == null)
			{
				return;
			}
			Insert(menu.customSettingContent, (RectTransform)loot.transform);
			Refresh();
		}
		else if (_language != text.Language)
		{
			Refresh();
		}
		_input!.interactable = !waiting;
	}

	internal bool Validate(PreRunScript menu)
	{
		Update(menu, guest: false, waiting: false);
		if (_input == null || Refresh())
		{
			return true;
		}
		if (!CustomOpen(menu))
		{
			menu.ToggleCustomSettings();
		}
		var scroll = menu.customSettingContent.GetComponentInParent<ScrollRect>();
		if (scroll != null)
		{
			scroll.StopMovement();
			scroll.verticalNormalizedPosition = 1f;
		}
		_input.Select();
		_input.ActivateInputField();
		return false;
	}

	private bool Refresh()
	{
		_language = text.Language;
		_caption!.text = text.T("world.seed.title");
		var valid = WorldSeed.TryParse(_input!.text, (byte)SeasonalManager.GetSeasonalEvent(), out var selected);
		Selected = selected;
		_hint!.text = text.T(!valid ? "world.seed.invalid" : selected.HasValue ? "world.seed.replay" : "world.seed.hint");
		_hint.color = valid ? new Color(.83f, .86f, .88f) : new Color(1f, .42f, .37f);
		return valid;
	}

	private void Insert(RectTransform content, RectTransform loot)
	{
		// The game lays out this list manually with three units of overlap per row.
		const float height = 92f;
		const float offset = height - 3f;
		var index = loot.GetSiblingIndex();
		var top = loot.anchoredPosition.y + loot.sizeDelta.y * .5f;
		for (var i = index; i < content.childCount; i++)
		{
			((RectTransform)content.GetChild(i)).anchoredPosition += Vector2.down * offset;
		}
		content.sizeDelta += Vector2.up * offset;
		var row = OnlineUiSurfaceParts.CreateRect("World seed row", content);
		row.SetSiblingIndex(index);
		row.anchorMin = row.anchorMax = new Vector2(.5f, 1f);
		row.sizeDelta = new Vector2(loot.sizeDelta.x, height);
		row.anchoredPosition = new Vector2(0, top - height * .5f);

		var template = loot.GetChild(0).GetComponent<TextMeshProUGUI>();
		_caption = Label(template, row, "World seed title", 24f);
		Place(_caption.rectTransform, 10, 4, 156, 48);
		_hint = Label(template, row, "World Seed Hint", 20f);
		Place(_hint.rectTransform, 10, 51, row.sizeDelta.x - 20, 34);

		var prefab = Resources.Load<GameObject>("Special/GameSettingInt").GetComponentInChildren<TMP_InputField>(true);
		_input = Object.Instantiate(prefab, row, false);
		_input.name = "World Seed";
		_input.contentType = TMP_InputField.ContentType.Standard;
		_input.lineType = TMP_InputField.LineType.SingleLine;
		_input.richText = false;
		_input.textComponent.richText = false;
		_input.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
		_input.textComponent.fontSize = 24f;
		_input.characterLimit = 128;
		_input.SetTextWithoutNotify("");
		if (_input.placeholder != null)
		{
			_input.placeholder.gameObject.SetActive(false);
		}
		Place((RectTransform)_input.transform, 180, 5, row.sizeDelta.x - 192, 46);
		_input.onValueChanged.AddListener(_ => Refresh());
	}

	private static TMP_Text Label(TextMeshProUGUI template, Transform parent, string name, float size)
	{
		var label = Object.Instantiate(template, parent, false);
		label.name = name;
		label.raycastTarget = false;
		label.alignment = TextAlignmentOptions.MidlineLeft;
		label.enableAutoSizing = true;
		label.fontSizeMin = 16f;
		label.fontSizeMax = size;
		label.enableWordWrapping = false;
		return label;
	}

	private static void Place(RectTransform rect, float left, float top, float width, float height)
	{
		rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
		rect.anchoredPosition = new Vector2(left, -top);
		rect.sizeDelta = new Vector2(width, height);
	}
}
