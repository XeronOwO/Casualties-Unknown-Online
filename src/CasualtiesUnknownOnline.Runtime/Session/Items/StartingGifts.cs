using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Persistence;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>Host-only reservations. Public peer numbers are presentation hints, never save keys.</summary>
internal sealed class StartingGifts(ITransportIdentity? identity)
{
	private readonly Dictionary<string, ulong> _allocations = new(StringComparer.Ordinal);
	private readonly Dictionary<ulong, string> _pending = [];
	internal (float X, float Y)? Site { get; private set; }

	internal void Start(float x, float y) => Site ??= (x, y);

	internal string? Owner(ulong peer)
	{
		if (Site is null || identity is null)
		{
			return null;
		}

		var keys = identity.CharacterOwners(peer == 0 ? identity.LocalPeerId : peer);
		string? match = null;
		foreach (var key in keys)
		{
			if (_allocations.ContainsKey(key))
			{
				if (match is not null && match != key)
				{
					return null;
				}

				match = key;
			}
		}

		return match ?? keys.FirstOrDefault(PlayerKey.IsValid);
	}

	internal bool TryFind(string owner, out ulong itemId) => _allocations.TryGetValue(owner, out itemId);

	internal bool Reserve(string owner, ulong id)
	{
		if (Site is null || id == 0 || !PlayerKey.IsValid(owner) || _allocations.ContainsKey(owner) || _pending.ContainsKey(id))
		{
			return false;
		}

		_allocations.Add(owner, id);
		_pending.Add(id, owner);
		return true;
	}

	internal bool AllowsPickup(ulong id, ulong actor, ulong recipient) =>
		!_pending.TryGetValue(id, out var owner) || (actor == recipient && Owner(actor) == owner);

	internal void Collected(ulong id)
	{
		if (_pending.TryGetValue(id, out var owner))
		{
			_pending.Remove(id);
			_allocations[owner] = 0;
		}
	}

	internal SaveStartingGifts? Capture() => Site is { } point
		? new SaveStartingGifts { X = point.X, Y = point.Y, Allocations = new(_allocations) }
		: null;

	internal void Restore(SaveStartingGifts? saved)
	{
		Site = null;
		_allocations.Clear();
		_pending.Clear();
		if (saved is null)
		{
			return;
		}

		Start(saved.X, saved.Y);
		foreach (var pair in saved.Allocations)
		{
			if (pair.Value == 0 && PlayerKey.IsValid(pair.Key))
			{
				_allocations.Add(pair.Key, 0);
			}
			else
			{
				Reserve(pair.Key, pair.Value);
			}
		}
	}
}
