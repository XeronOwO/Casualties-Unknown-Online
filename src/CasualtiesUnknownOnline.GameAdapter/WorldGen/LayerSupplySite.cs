using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>One stack of independently collectible chips or anaesthetic doses at the native supply point.</summary>
internal sealed class LayerSupplySite
{
	private static readonly AccessTools.FieldRef<WorldGeneration, Transform> NativeChip =
		AccessTools.FieldRefAccess<WorldGeneration, Transform>("chip");

	private readonly SortedDictionary<ulong, SitePickup> _remaining = [];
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

	// The native injector lives under the scene root. ItemLock interprets
	// any parent as a pickup, so detach just that dose before binding ids.
	internal static void PrepareInjector(WaterContainerItem injector)
	{
		if (injector != null && WorldGeneration.world != null
			&& injector.TryGetComponent<Item>(out var item) && LayerSupplies.IsLabDose(WorldGeneration.world.biomeDepth, item.id)
			&& injector.AmountOf("localanesthetic") > 0f && item.GetComponent<ItemLock>() == null)
		{
			item.transform.SetParent(null, true);
			item.gameObject.AddComponent<ItemLock>();
		}
	}

	// Only a fresh host publication creates copies. Reconciliation restores
	// exactly what remained, even when everyone has already picked one up.
	internal static IEnumerable<Item> ExtraCopies(ISessionControl session)
	{
		var world = WorldGeneration.world;
		var lab = EndLabScript.instance;
		var injector = world.biomeDepth == 11 && lab != null ? lab.injector : null;
		var original = injector != null ? injector.transform : NativeChip(world);
		if (original == null || !original.TryGetComponent<Item>(out var source) || source.GetComponent<ItemLock>() == null)
		{
			yield break;
		}

		if (injector != null ? !LayerSupplies.IsLabDose(world.biomeDepth, source.id)
			: !world.isMercRun || !LayerSupplies.IsSiteChip(world.biomeDepth, source.id))
		{
			yield break;
		}

		var count = LayerSupplies.CopiesPerSite(session.Role == SessionRole.Host, session.LocalSteamId, session.Members);
		for (var index = 1; index < count; index++)
		{
			var copy = Utils.Create(source.id, original.position, original.eulerAngles.z).GetComponent<Item>();
			if (injector != null)
			{
				var dose = copy.GetComponent<WaterContainerItem>();
				dose.DrainAll();
				dose.AddLiquid("localanesthetic", injector.AmountOf("localanesthetic"));
			}
			copy.gameObject.AddComponent<ItemLock>();
			yield return copy;
		}
	}

	internal void Observe(ulong id, Item item)
	{
		if (!LayerSupplies.CanStack(WorldGeneration.world.biomeDepth, item.id) || item.transform.parent != null
			|| item.GetComponent<ItemLock>() == null || (_remaining.TryGetValue(id, out var known) && known.Item == item))
		{
			return;
		}

		// Snapshot order can differ on join. The same lowest live id is
		// exposed on every peer, regardless of which copy the game created.
		var pickup = new SitePickup(item);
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
		if (world != null && world.biomeDepth != 11 && world.isMercRun && _remaining.Count == 0)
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
			&& (world.biomeDepth == 11 || (NativeChip(world) == _target.transform
				&& (!world.isMercRun || camera.chipHeight == (Vector2)_target.transform.position))))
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
				if (world.biomeDepth == 11)
				{
					var lab = EndLabScript.instance;
					if (lab != null)
					{
						lab.injector = item.GetComponent<WaterContainerItem>();
						if (lab.doTimer && item.GetComponent<FreshItemDrop>() == null)
						{
							item.gameObject.AddComponent<FreshItemDrop>();
						}
					}
					return;
				}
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
		if (world.biomeDepth != 11)
		{
			NativeChip(world) = null!;
			camera.SetChipIndicatorPos(null);
		}
	}
}
