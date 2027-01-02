using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>Keep the game's character transform as the shared anchor for pod motion and layer light.</summary>
internal sealed class LoadingPartyView(ISessionControl session, IWorldControl world, CharacterDataSync characters)
{
	private readonly List<Image> _seats = [];
	private Image? _native;

	internal void Draw(GameObject? loading)
	{
		var game = WorldGeneration.world;
		var people = world.LoadingParticipants;
		if (loading == null || !loading.activeInHierarchy || !session.SessionActive || people.Count < 2
			|| game == null || game.genRects is not { Length: > 2 } rects || rects[2] == null
			|| game.podImages is not { Length: >= CharacterIndex.Count * 2 } sprites)
		{
			Release();
			return;
		}

		var anchor = rects[2];
		if (_native == null || _native.rectTransform != anchor)
		{
			Release();
			_native = anchor.GetComponent<Image>();
			if (_native == null)
			{
				return;
			}
		}

		if (_native.sprite == null)
		{
			Release();
			return;
		}

		var pod = game.biomeDepth == 0 && game.biomeOverride == WorldGeneration.OverrideSceneType.None;
		var size = anchor.rect.size;
		for (var i = 0; i < people.Count; i++)
		{
			if (i == _seats.Count)
			{
				var image = new GameObject("CUO Loading Seat", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
				image.rectTransform.SetParent(anchor, false);
				image.raycastTarget = false;
				image.rectTransform.anchorMin = Vector2.zero;
				image.rectTransform.anchorMax = Vector2.one;
				image.rectTransform.sizeDelta = Vector2.zero;
				image.rectTransform.pivot = new Vector2(LoadingPartyLayout.FootX / 320f, 1f - LoadingPartyLayout.FootY / 180f);
				_seats.Add(image);
			}

			var seat = _seats[i];
			seat.enabled = true;
			var (x, y, scale, mirror) = LoadingPartyLayout.Seat(i, people.Count, pod);
			seat.rectTransform.localScale = new Vector3(mirror ? -scale : scale, scale, 1f);
			seat.rectTransform.anchoredPosition = new Vector2(
				(x - LoadingPartyLayout.FootX) * size.x / 320f, (LoadingPartyLayout.FootY - y) * size.y / 180f);

			var local = people[i] == session.LocalSteamId;
			var choice = characters.CloneData.TryGetValue(people[i], out var data)
				? CharacterIndex.FromWire(data.Character) : CharacterIndex.Unknown;
			if (choice == CharacterIndex.Unknown && world.Readiness.Committed)
			{
				choice = world.Readiness.Character(people[i]);
			}
			var sprite = local ? _native.sprite : choice == CharacterIndex.Unknown
				? null : sprites[(pod ? 0 : sprites.Length / 2) + choice];
			seat.enabled = sprite != null;
			seat.sprite = sprite;
			seat.color = _native.color;
		}

		for (var i = people.Count; i < _seats.Count; i++)
		{
			_seats[i].enabled = false;
		}
		_native.enabled = false;
	}

	internal void Release()
	{
		if (_native != null)
		{
			_native.enabled = true;
		}
		_native = null;
		foreach (var seat in _seats)
		{
			if (seat != null)
			{
				seat.enabled = false;
				Object.Destroy(seat.gameObject);
			}
		}
		_seats.Clear();
	}
}
