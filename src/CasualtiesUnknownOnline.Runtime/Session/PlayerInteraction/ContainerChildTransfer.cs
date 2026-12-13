using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>One Shift release. Freeze the direct children in native order and ask about one at a time.</summary>
internal sealed class ContainerChildTransfer
{
	private readonly PlayerCharacterAccess _characters;
	private readonly ItemKernelAuthority _kernel;
	private readonly RunEpoch _epoch;
	private readonly int? _layer;
	private readonly Bag _source;
	private readonly Bag _target;
	private readonly Queue<Child> _remaining = [];
	private Child _current;
	private Child[] _beforeLoad = [];
	private bool _dispatching;
	private bool _waiting;

	private readonly record struct Child(ulong Id, string Definition, float Condition)
	{
		internal static Child Of(CharacterItemMsg item) => new(item.InstanceId, item.ItemId, item.Condition);
	}

	private readonly record struct Bag(ulong Owner, ulong Id, string Definition, int Slot);

	internal ContainerChildTransfer(ulong requester, RemoteInventoryIntentMsg request, CharacterItemMsg source,
		CharacterItemMsg target, PlayerCharacterAccess characters, ItemKernelAuthority kernel)
	{
		Requester = requester;
		Request = request;
		_characters = characters;
		_kernel = kernel;
		_epoch = kernel.CurrentRunEpoch;
		_layer = kernel.QueryRun()?.LayerIndex;
		_source = new Bag(request.OwnerSteamId, source.InstanceId, source.ItemId, source.SlotIndex);
		_target = new Bag(request.TargetBodySteamId, target.InstanceId, target.ItemId, target.SlotIndex);
		foreach (var child in source.Contents)
		{
			// A non-empty bag cannot itself be loaded. Its children are not part of this release.
			if (child.InstanceId != 0 && child.InstanceId != _source.Id && child.InstanceId != _target.Id && child.Contents.Count == 0)
			{
				_remaining.Enqueue(Child.Of(child));
			}
		}
	}

	internal ulong Requester { get; }
	internal RemoteInventoryIntentMsg Request { get; }
	internal bool Moved { get; private set; }

	/// <summary>A host receiver can synchronously report the outcome inside the commit. Resume the loop after publication.</summary>
	internal bool Advance(Func<ContainerChildTransfer, RemoteInventoryIntentMsg, CharacterItemMsg, bool> ask,
		Action<ulong, RemoteInventoryIntentMsg, string> refuse, bool placed = false)
	{
		Moved |= placed;
		_waiting = false;
		if (_dispatching)
		{
			return true;
		}

		_dispatching = true;
		try
		{
			while (_remaining.TryDequeue(out _current))
			{
				if (CheckChild(capture: true) is not { } child)
				{
					refuse(Requester, Request, "the source item or one of the selected containers changed.");
					return false;
				}

				var release = new RemoteInventoryIntentMsg
				{
					Kind = Requester == _source.Owner ? RemoteInventoryIntentKind.GiveToBody : RemoteInventoryIntentKind.TransferToBody,
					OwnerSteamId = _source.Owner,
					ItemInstanceId = child.InstanceId,
					TargetBodySteamId = _target.Owner,
					TargetContainerInstanceId = _target.Id,
				};
				_waiting = true;
				if (!ask(this, release, child))
				{
					return false;
				}

				if (_waiting)
				{
					return true;
				}
			}

			if (!Moved)
			{
				refuse(Requester, Request, "the destination could not take any items from this container.");
			}

			return Moved;
		}
		finally
		{
			_dispatching = false;
		}
	}

	internal bool CanCommit() => CheckChild(capture: false) is not null;

	// An intervening body report may already omit the refused child. Only the exact committed
	// containment allows recovery, and either body may still report the child's pre-transfer position.
	internal bool TryRecoverChild(CharacterDataMsg receiver, CharacterDataMsg giver, ulong id, out CharacterItemMsg item)
	{
		item = null!;
		var owner = new ActorId(_target.Owner);
		if (id != _current.Id || _epoch != _kernel.CurrentRunEpoch || _layer != _kernel.QueryRun()?.LayerIndex
			|| _kernel.FindItem(id) is not { } row || row.Identity.DefinitionId != _current.Definition
			|| row.Location != ItemLocation.Contained(owner, _target.Id)
			|| _kernel.FindItem(_target.Id) is not { } parent || parent.Identity.DefinitionId != _target.Definition
			|| parent.Location != ItemLocation.Carried(owner)
			|| !ClearReportedCopy(receiver, _target) || !ClearReportedCopy(giver, _source))
		{
			return false;
		}

		item = ItemKernelCodec.ToCharacterItem(row);
		return true;

		bool ClearReportedCopy(CharacterDataMsg snapshot, Bag bag)
		{
			if (ItemDestinationResolver.FindCarriedItem(snapshot.Items, id, out var parentId) is not { } copy)
			{
				return true;
			}
			return parentId == bag.Id && copy.ItemId == _current.Definition && copy.Contents.Count == 0
				&& PlayerInventoryTakeService.TryFindAndRemove(snapshot.Items, id, out _)
				&& ItemDestinationResolver.FindCarriedItem(snapshot.Items, id) is null;
		}
	}

	// Only the receiver knows the live capacity. Its answer cannot apply to a different load or child.
	private CharacterItemMsg? CheckChild(bool capture)
	{
		if (_epoch != _kernel.CurrentRunEpoch || _layer != _kernel.QueryRun()?.LayerIndex
			|| FindBag(_source) is not { } source || FindBag(_target) is not { } target
			|| source.Contents.Find(i => i.InstanceId == _current.Id) is not { } item
			|| Child.Of(item) != _current || item.Contents.Count != 0
			|| source.Contents.Count(i => i.InstanceId == _current.Id) != 1
			|| target.Contents.Exists(i => i.InstanceId == _current.Id))
		{
			return null;
		}

		if (_kernel.FindItem(_current.Id) is { } row && (row.Identity.DefinitionId != _current.Definition
			|| row.Location.Kind != ItemLocationKind.Contained || row.Location.ParentItemId != _source.Id))
		{
			return null;
		}

		var load = target.Contents.Select(Child.Of);
		if (capture)
		{
			_beforeLoad = [.. load];
		}

		return capture || load.SequenceEqual(_beforeLoad) ? item : null;
	}

	private CharacterItemMsg? FindBag(Bag bag)
	{
		if (!_characters.IsInWorld(bag.Owner) || _characters.GetCharacterData(bag.Owner)?.Items.Find(i => i.InstanceId == bag.Id) is not { } item
			|| item.ItemId != bag.Definition || item.SlotIndex != bag.Slot)
		{
			return null;
		}

		return _kernel.FindItem(bag.Id) is not { } row
			|| (row.Identity.DefinitionId == bag.Definition && row.Location == ItemLocation.Carried(new ActorId(bag.Owner))) ? item : null;
	}
}
