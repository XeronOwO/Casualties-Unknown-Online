using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Rebuildable index. No scene references survive the station or a layer transition.</summary>
internal sealed class BatteryChargerBindings
{
	private static readonly AccessTools.FieldRef<BatteryRecharger, Item[]> Items = AccessTools.FieldRefAccess<BatteryRecharger, Item[]>("items");
	private static readonly AccessTools.FieldRef<BatteryRecharger, FixedJoint2D[]> Joints = AccessTools.FieldRefAccess<BatteryRecharger, FixedJoint2D[]>("joints");
	private readonly Dictionary<BatterySocket, ulong> _slots = [];
	private readonly HashSet<ulong> _awaitingAttachment = [];

	internal void Clear()
	{
		_slots.Clear();
		_awaitingAttachment.Clear();
	}

	internal void Set(BatterySocket socket, ulong id)
	{
		_slots[socket] = id;
		_awaitingAttachment.Add(id);
	}

	internal void Remove(ulong id)
	{
		_awaitingAttachment.Remove(id);
		foreach (var pair in _slots)
		{
			if (pair.Value == id)
			{
				_slots.Remove(pair.Key);
				return;
			}
		}
	}

	internal void Reconcile(BatteryRecharger charger, ItemKernelAuthority kernel)
	{
		var items = Items(charger);
		var joints = Joints(charger);
		var pos = charger.transform.position;
		for (var slot = 0; slot < 2; slot++)
		{
			var socket = new BatterySocket(pos.x, pos.y, slot);
			_slots.TryGetValue(socket, out var id);
			var current = items[slot];
			if (current != null && id != 0 && ItemInstanceId.Read(current) == id
				&& current.transform.parent == null && joints[slot] != null)
			{
				_awaitingAttachment.Remove(id);
				continue;
			}

			if (joints[slot] != null)
			{
				Object.Destroy(joints[slot]);
				joints[slot] = null!;
			}
			items[slot] = null!;
			if (id == 0 || !ItemInstanceId.TryFindItem(id, out var item)
				|| item.Stats is not BatteryInfo || ItemWorldSync.IsDisplayProxy(item))
			{
				continue;
			}

			// An insertion can arrive after the actor moved the item. Once attached, a new parent
			// instead means a local pickup is in progress: never pull it out of the hand again.
			if (_awaitingAttachment.Contains(id))
			{
				Release(item);
			}
			if (item.transform.parent != null)
			{
				continue;
			}

			_awaitingAttachment.Remove(id);
			// A checkpoint may have been followed by charge updates before the scene item existed.
			if (kernel.FindItem(id) is { } row && row.Location.Socket == socket)
			{
				item.condition = row.Data.Condition;
			}
			joints[slot] = Attach(charger, item, slot);
			items[slot] = item;
		}
	}

	internal static void Release(Item item)
	{
		using var scope = CallContext.Enter(CallContext.Origin.RemoteApply);
		if (item.TryGetParentContainer(out var container))
		{
			container.UnloadItem(item);
		}
		else if (PlayerCamera.main != null && PlayerCamera.main.body != null && PlayerCamera.main.body.HoldingItem(item))
		{
			PlayerCamera.main.body.DropItem(item);
		}
	}

	internal void RecordCharge(BatteryRecharger charger, BatteryChargerAuthority authority)
	{
		if (_slots.Count == 0)
		{
			return;
		}

		var items = Items(charger);
		var pos = charger.transform.position;
		for (var slot = 0; slot < 2; slot++)
		{
			var socket = new BatterySocket(pos.x, pos.y, slot);
			if (items[slot] != null && _slots.TryGetValue(socket, out var id) && ItemInstanceId.Read(items[slot]) == id)
			{
				authority.RecordCharge(id, socket, items[slot].condition);
			}
		}
	}

	// BatteryRecharger.OnUse attaches the item at firstAvailable. A restored station can have slot 1 alone.
	private static FixedJoint2D Attach(BatteryRecharger charger, Item item, int slot)
	{
		var target = charger.targets[slot].position;
		item.transform.localScale = Vector3.one;
		item.transform.rotation = Quaternion.identity;
		item.transform.position = target;
		item.rb.simulated = true;
		item.rb.rotation = 0f;
		item.rb.position = target;
		var sprite = item.GetComponent<SpriteRenderer>();
		sprite.enabled = true;
		sprite.sortingOrder = charger.GetComponent<SpriteRenderer>().sortingOrder + 1;
		var joint = item.gameObject.AddComponent<FixedJoint2D>();
		joint.frequency = 20f;
		// Keep the native socket as the world anchor when a guest's frozen item resumes physics.
		joint.autoConfigureConnectedAnchor = false;
		joint.connectedAnchor = target;
		return joint;
	}
}
