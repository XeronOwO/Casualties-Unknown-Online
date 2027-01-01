using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>
/// Holds a runtime world item's CUO instance id — (local counter, spawner
/// account id), globally unique without host allocation so the spawner can
/// apply its own item immediately (local compute). Attached by the Item.Start
/// hook when a runtime-generated item appears; remote applications attach it
/// first, which is how the hook recognizes them and does not re-report.
/// Generation-time items get theirs from the host's publish at the end of a
/// world generation (`GeneratedItemAuthority`), and a guest binds its copies
/// with the host's item snapshot.
/// </summary>
public sealed class ItemInstanceId : MonoBehaviour, IModItemIdentity
{
	/// <summary>
	/// Runtime id → component index. The previous item-domain lookup scanned
	/// every <c>Item</c> in the scene (and, on a miss, every
	/// <c>Object.FindObjectsOfType</c> result) for every followed id every
	/// frame — O(items × followedItems) guest-side work that showed up as a
	/// low guest frame rate. This component is the natural owner of the id it
	/// carries, so it registers/unregisters itself here and lookup becomes O(1).
	/// </summary>
	private static readonly Dictionary<ulong, ItemInstanceId> ById = [];

	private ulong _id;
	private Item? _item;

	internal int? RemoteSpawnFrame { get; set; }
	internal Vector2? PickupOrigin { get; set; }
	internal bool ExhaustedByUse { get; set; }

	// Unity keeps a consumed shell or ingredient parented until the end of the frame.
	// Only the actual instance that paid for this operation leaves all inventory reads.
	private bool ConsumedByCraft { get; set; }

	internal static void MarkConsumed(Item item)
	{
		if (item.TryGetComponent<ItemInstanceId>(out var holder))
		{
			holder.ConsumedByCraft = true;
		}
	}

	internal static bool IsConsumed(Item item) =>
		item.TryGetComponent<ItemInstanceId>(out var holder) && holder.ConsumedByCraft;

	internal GuestLaunch? Launch { get; set; }

	internal static bool IsAheadOfSample(ulong id, float x, float y, float vx, float vy)
	{
		if (!ById.TryGetValue(id, out var holder) || holder == null || holder.Launch is not { } launch)
		{
			return false;
		}
		var here = holder.transform;
		if (here.parent == null && launch.Ahead(here.position.x, here.position.y, x, y, vx, vy, Environment.TickCount))
		{
			return true;
		}
		holder.Launch = null;
		return false;
	}

	/// <summary>
	/// Zero the instance ids of an item object and everything it carries, so the DEFERRED
	/// <c>Object.Destroy</c> that follows cannot be reported as a player destroy. The object goes;
	/// the item's identity is stated by whoever moves or re-creates it (a remote deletion, a
	/// definition swap, a restore that re-states the snapshot's ids). The whole subtree is zeroed
	/// because Unity destroys a container's children with it, and a child's id still set would
	/// report ITS end the same way.
	/// </summary>
	internal static void ZeroSubtree(Item item)
	{
		foreach (var carried in item.GetComponentsInChildren<Item>(true)) // the root is included — zeroing twice is harmless
		{
			var id = carried.GetComponent<ItemInstanceId>();
			if (id != null) // Unity object — ==
			{
				id.Id = 0;
			}
		}
	}

	/// <summary>
	/// The instance id. Setting it registers the live scene object in the
	/// runtime index; zeroing it (remote kill) unregisters it; destroying the
	/// object unregisters it. The index is the authoritative scene-side
	/// lookup for <see cref="RemoteItemSceneOps.FindWorldItem"/> and replaces
	/// the per-frame linear scans.
	/// </summary>
	public ulong Id
	{
		get => _id;
		set
		{
			if (_id == value)
			{
				return;
			}

			Unregister();
			Launch = null;
			PickupOrigin = null;
			ExhaustedByUse = false;
			ConsumedByCraft = false;
			_id = value;
			Register();
		}
	}

	internal static ulong Read(Item item)
	{
		var holder = item.GetComponent<ItemInstanceId>();
		return holder != null ? holder.Id : 0; // Unity object — ==
	}

	/// <summary>
	/// O(1) id → scene object lookup for the item domain. Returns the <see cref="Item"/>
	/// component that owns this instance id, or false when the id is unknown /
	/// stale. Unity destroyed objects are detected via the operator overload and
	/// removed lazily so a stale entry cannot be returned.
	/// </summary>
	public static bool TryFindItem(ulong id, out Item item)
	{
		item = null!;
		if (id == 0 || !ById.TryGetValue(id, out var holder))
		{
			return false;
		}

		// Unity object — ==: a destroyed MonoBehaviour compares null even though
		// the managed reference is still in the dictionary. Remove it lazily so
		// the index self-heals if OnDestroy could not run.
		if (holder == null)
		{
			ById.Remove(id);
			return false;
		}

		if (holder._item != null) // Unity object — ==
		{
			item = holder._item!;
			return true;
		}

		var candidate = holder.GetComponent<Item>();
		if (candidate == null) // Unity object — ==
		{
			ById.Remove(id);
			return false;
		}

		holder._item = candidate;
		item = candidate!;
		return true;
	}

	private void Register()
	{
		if (_id != 0)
		{
			if (ById.ContainsKey(_id))
			{
				WorldItemLandingLookup.InvalidateOnDisplacement();
			}

			ById[_id] = this;
		}
	}

	private void Unregister()
	{
		if (_id == 0)
		{
			return;
		}

		// Only remove our own mapping. If another component with the same id
		// was registered after us (id reuse after a remote kill / rejoin), we
		// must not delete the current owner.
		if (ById.TryGetValue(_id, out var current) && current == this)
		{
			ById.Remove(_id);
		}
	}

	private void OnDestroy() => Unregister();
}
