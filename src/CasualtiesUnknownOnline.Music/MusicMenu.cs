using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CasualtiesUnknownOnline.Music;

/// <summary>Extend only selectors opened by using a working MP3 item on the local body.</summary>
internal static class MusicMenu
{
	private static MP3Menu? _menu;
	private static Button? _share;
	private static Button? _stop;
	private static TMP_Text? _shareText;
	private static bool? _active;
	private static TMP_Text? _stopText;

	[HarmonyPatch(typeof(MP3Menu), "LoadAllMusic")]
	private static class Catalogue
	{
		private static void Prefix(string folderPath) => MusicGate.Catalogue(folderPath);
	}

	[HarmonyPatch(typeof(Body), nameof(Body.UseItem))]
	private static class Use
	{
		private static void Postfix(Body __instance, Item item) => Attach(__instance, item);
	}

	[HarmonyPatch(typeof(Body), nameof(Body.UseItemInHand))]
	private static class Hand
	{
		private static void Postfix(Body __instance)
		{
			if (__instance.conscious && __instance.HoldingItem(__instance.handSlot) && __instance.GetItem(__instance.handSlot) is { id: "mp3player" } item
				&& item.Stats.usableWithLMB)
			{
				Attach(__instance, item);
			}
		}
	}

	private static void Attach(Body body, Item item)
	{
		if (item == null || item.id != "mp3player" || item.condition <= 0 || PlayerCamera.main == null
			|| body != PlayerCamera.main.body || MusicGate.Mod?.Room == null)
		{
			return;
		}

		var menu = PlayerCamera.main.mainCanvas.GetComponentsInChildren<MP3Menu>().LastOrDefault();
		if (menu == null || menu == _menu)
		{
			return;
		}

		_menu = menu;
		_share = _stop = null;
		_active = null;
	}

	[HarmonyPatch(typeof(MP3Menu), nameof(MP3Menu.Play))]
	private static class Local
	{
		private static void Prefix(MP3Menu __instance)
		{
			if (__instance == _menu && !MusicGate.Loading)
			{
				MusicGate.Reset();
				MusicGate.Mod?.Room?.Cancel();
			}
		}
	}

	private static bool IsPlay(Button button)
	{
		for (var i = 0; i < button.onClick.GetPersistentEventCount(); i++)
		{
			if (button.onClick.GetPersistentTarget(i) == _menu && button.onClick.GetPersistentMethodName(i) == nameof(MP3Menu.Play))
			{
				return true;
			}
		}
		return false;
	}

	private static void Place(Button button, float x, float width)
	{
		var rect = (RectTransform)button.transform;
		rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
		rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
	}

	private static Button Clone(Button source, string name, out TMP_Text label)
	{
		var button = Object.Instantiate(source, source.transform.parent);
		button.name = name;
		button.onClick = new Button.ButtonClickedEvent();
		foreach (Transform child in button.transform)
		{
			child.gameObject.SetActive(false);
		}

		label = Object.Instantiate(_menu!.dropdown.captionText, button.transform);
		var rect = label.rectTransform;
		rect.anchorMin = Vector2.zero;
		rect.anchorMax = Vector2.one;
		rect.offsetMin = new Vector2(6, 2);
		rect.offsetMax = new Vector2(-6, -2);
		label.raycastTarget = false;
		label.alignment = TextAlignmentOptions.Center;
		label.enableAutoSizing = true;
		label.fontSizeMin = 14;
		label.fontSizeMax = 20;
		label.enableWordWrapping = true;
		label.gameObject.SetActive(true);
		return button;
	}

	internal static void Refresh()
	{
		if (_menu == null || MusicGate.Mod?.Room is not { } room)
		{
			return;
		}

		if (_share == null)
		{
			var buttons = _menu.GetComponentsInChildren<Button>(true);
			var play = buttons.FirstOrDefault(IsPlay);
			var exit = buttons.FirstOrDefault(button => button.name == "ExitButton");
			if (play == null || exit == null || _menu.dropdown.captionText == null)
			{
				return;
			}

			_share = Clone(play, "CUO MP3 Share", out _shareText);
			_stop = Clone(play, "CUO MP3 Stop", out _stopText);
			Place(exit, -227, 78);
			Place(play, -141, 78);
			Place(_stop, 180, 172);
			_share.onClick.AddListener(Share);
			_stop.onClick.AddListener(Stop);
		}

		var loading = MusicGate.Loading || MusicGate.Reading;
		_share.interactable = !loading && MusicGate.Selection(_menu) != null;
		_shareText!.text = MusicGate.Text(loading ? "loading" : _share.interactable ? "share" : "pick");
		if (_active != room.Active)
		{
			_active = room.Active;
			Place(_share, room.Active ? -4 : 86, room.Active ? 180 : 360);
			_stop!.gameObject.SetActive(room.Active);
		}
		if (room.Active)
		{
			_stopText!.text = room.Playing ? MusicGate.Text(room.Mine || room.Hosting ? "stop" : "leave") : MusicGate.Text("progress", room.Percent);
		}
	}

	private static void Share()
	{
		if (_menu == null || _share == null || !_share.interactable)
		{
			return;
		}
		MusicGate.Share(_menu);
		if (MusicGate.Reading)
		{
			_menu.Exit();
		}
	}

	private static void Stop()
	{
		MusicGate.Reset();
		MusicGate.Mod?.Room?.Cancel();
	}
}
