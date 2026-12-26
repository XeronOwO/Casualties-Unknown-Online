using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>One generated site with individually collectible, host-owned chips.</summary>
internal sealed class MercenaryChipSite
{
	private static readonly AccessTools.FieldRef<WorldGeneration, Transform> NativeChip =
		AccessTools.FieldRefAccess<WorldGeneration, Transform>("chip");
	// ItemLock freezes motion, but leaves physics queries and sprite drawing
	// active. Only the top chip participates in either. Native Item.Update
	// independently switches rigidbody simulation as chunks enter view.
	private sealed class Pickup(Item item)
	{
		internal Item Item { get; } = item;
		private readonly Collider2D[] _colliders = item.GetComponentsInChildren<Collider2D>().Where(c => c.enabled).ToArray();
		private readonly Renderer[] _renderers = item.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();

		internal void Expose(bool exposed)
		{
			foreach (var collider in _colliders)
			{
				if (collider != null)
				{
					collider.enabled = exposed;
				}
			}

			foreach (var renderer in _renderers)
			{
				if (renderer != null)
				{
					renderer.enabled = exposed;
				}
			}
		}
	}

	private readonly SortedDictionary<ulong, Pickup> _remaining = [];
	private ulong _pointed;
	private Item? _target;

	internal void Clear()
	{
		foreach (var pickup in _remaining.Values)
		{
			pickup.Expose(true);
		}
		_remaining.Clear();
		_pointed = 0;
		_target = null;
	}

	// Only the authority publishes a new site. The game's original chip
	// counts as the first copy. Never advance the world generation random stream.
	internal static IEnumerable<Item> ExtraChips(ISessionControl session)
	{
		var world = WorldGeneration.world;
		var original = NativeChip(world);
		if (original == null || !world.isMercRun || !original.TryGetComponent<Item>(out var source)
			|| !MercenarySupplies.IsSiteChip(world.biomeDepth, source.id) || source.GetComponent<ItemLock>() == null)
		{
			yield break;
		}

		var count = MercenarySupplies.ChipsPerSite(session.Role == SessionRole.Host, session.LocalSteamId, session.Members);
		for (var index = 1; index < count; index++)
		{
			var copy = Utils.Create(source.id, original.position, 0f).GetComponent<Item>();
			copy.gameObject.AddComponent<ItemLock>();
			yield return copy;
		}
	}

	internal void Observe(ulong id, Item item)
	{
		if (!MercenarySupplies.IsSiteChip(WorldGeneration.world.biomeDepth, item.id) || item.transform.parent != null
			|| item.GetComponent<ItemLock>() == null || (_remaining.TryGetValue(id, out var known) && known.Item == item))
		{
			return;
		}

		// Snapshot order can differ on join. The same lowest live id is
		// exposed on every peer, regardless of which copy the game created.
		var pickup = new Pickup(item);
		_remaining[id] = pickup;
		if (_pointed != 0 && id > _pointed)
		{
			pickup.Expose(false);
			return;
		}

		if (id < _pointed && _remaining.TryGetValue(_pointed, out var previous))
		{
			previous.Expose(false);
		}
		_pointed = id;
		_target = null;
	}

	internal void PickedUp(ulong id)
	{
		if (_remaining.TryGetValue(id, out var pickup) && _remaining.Remove(id) && id == _pointed)
		{
			if (pickup.Item != null && pickup.Item.transform.parent == null)
			{
				// Remote destruction is deferred until the end of the frame.
				pickup.Expose(false);
			}
			_target = null;
			Refresh();
		}
	}

	internal void FinishReconciliation()
	{
		var world = WorldGeneration.world;
		if (world != null && world.isMercRun && _remaining.Count == 0)
		{
			// The regenerated original was already taken in the saved world.
			NativeChip(world) = null!;
			PlayerCamera.main?.SetChipIndicatorPos(null);
		}
		else
		{
			Refresh();
		}
	}

	// Local pickup reparents the object. Remote pickup may destroy its
	// counterpart at the end of the frame. Only locked ground items qualify.
	internal void Refresh()
	{
		if (_pointed == 0 && _remaining.Count == 0)
		{
			return;
		}

		var world = WorldGeneration.world;
		var camera = PlayerCamera.main;
		if (world == null || world.generatingWorld || camera == null)
		{
			return;
		}

		if (_target != null && _target.transform.parent == null && _target.GetComponent<ItemLock>() != null
			&& NativeChip(world) == _target.transform
			&& (!world.isMercRun || camera.chipHeight == (Vector2)_target.transform.position))
		{
			return;
		}

		while (_remaining.Count > 0)
		{
			using var first = _remaining.GetEnumerator();
			first.MoveNext();
			var (id, pickup) = first.Current;
			var item = pickup.Item;
			if (item != null && item.transform.parent == null && item.GetComponent<ItemLock>() != null)
			{
				pickup.Expose(true);
				_pointed = id;
				_target = item;
				NativeChip(world) = item.transform;
				if (world.isMercRun)
				{
					camera.SetChipIndicatorPos(item.transform.position);
				}
				return;
			}
			_remaining.Remove(id);
		}

		_pointed = 0;
		_target = null;
		NativeChip(world) = null!;
		camera.SetChipIndicatorPos(null);
	}
}
