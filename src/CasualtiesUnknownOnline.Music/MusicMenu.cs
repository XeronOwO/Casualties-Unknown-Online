using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using HarmonyLib;

namespace CasualtiesUnknownOnline.Music;

/// <summary>Bind only a selector opened by successful local item use. Its Play and Exit controls stay native.</summary>
internal static class MusicMenu
{
	private static MP3Menu? _menu;
	private static Item? _item;

	internal static void Reset()
	{
		_menu = null;
		_item = null;
	}

	[HarmonyPatch(typeof(MP3Menu), "LoadAllMusic")]
	private static class Catalogue
	{
		private static void Prefix() => MusicGate.Catalogue();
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
		if (item == null || item.id != "mp3player" || PlayerCamera.main == null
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
		_item = item;
	}

	[HarmonyPatch(typeof(MP3Menu), nameof(MP3Menu.Play))]
	private static class Play
	{
		private static bool Prefix(MP3Menu __instance)
		{
			if (__instance != _menu || MusicGate.Loading || MusicGate.Mod?.Room is not { } room)
			{
				return true;
			}
			var id = _item == null ? 0 : _item.GetComponent<IModItemIdentity>()?.Id ?? 0;
			if (MusicGate.Select(__instance, id, room))
			{
				Reset();
				__instance.Exit();
			}
			return false;
		}
	}
}
