using System.Collections.Generic;
using System.Globalization;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>A world-only presentation hint. The host checks ownership independently.</summary>
internal sealed class StartingGift : MonoBehaviour
{
	private SitePickup? _pickup;
	internal ulong Peer { get; private set; }

	internal static void Apply(Item item, CharacterItemMsg data, ulong local)
	{
		if (item.id != "present" || item.transform.parent != null)
		{
			return;
		}

		var component = data.Components.Find(c => c.TypeName == nameof(StartingGift));
		var field = component?.Fields.Find(f => f.Name == nameof(Peer) && f.Kind == SaveableFieldKind.String);
		if (field is not null && ulong.TryParse(field.StringValue, NumberStyles.None, CultureInfo.InvariantCulture, out var peer))
		{
			Bind(item, peer, local);
		}
	}

	internal static void Bind(Item item, ulong peer, ulong local)
	{
		if (!item.TryGetComponent<StartingGift>(out var gift))
		{
			gift = item.gameObject.AddComponent<StartingGift>();
			gift._pickup = new SitePickup(item);
			item.gameObject.AddComponent<ItemLock>();
		}

		gift.Peer = peer;
		gift._pickup?.Expose(peer == local);
	}

	internal void Capture(List<ComponentStateMsg> states)
	{
		if (_pickup is null || transform.parent != null)
		{
			return;
		}

		states.Add(new ComponentStateMsg
		{
			TypeName = nameof(StartingGift),
			Fields = [new ComponentFieldMsg
			{
				Name = nameof(Peer),
				Kind = SaveableFieldKind.String,
				StringValue = Peer.ToString(CultureInfo.InvariantCulture),
			}],
		});
	}

	private void OnTransformParentChanged()
	{
		if (transform.parent != null)
		{
			_pickup?.Expose(true);
			_pickup = null;
			Destroy(this);
		}
	}
}
