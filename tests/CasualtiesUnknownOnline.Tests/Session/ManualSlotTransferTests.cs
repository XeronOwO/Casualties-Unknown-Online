using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.PlayerInteractionTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

[Trait("Category", "Integration")]
public class ManualSlotTransferTests
{
	private const ulong Incoming = 42;
	private const ulong Occupant = 77;
	private const int Slot = 2;

	private sealed class OccupiedSlotResolver : IRemotePlacementResolver
	{
		internal int Calls { get; private set; }

		public RemotePlacementResolution Resolve(CharacterItemMsg item, int requestedSlot, ulong requestedContainerInstanceId, ulong occupantId, bool returning = false)
		{
			Calls++;
			return item.InstanceId == Incoming && requestedSlot == Slot && requestedContainerInstanceId == 0 && occupantId == Occupant && !returning
				? RemotePlacementResolution.ToSlot(Slot)
				: RemotePlacementResolution.Refused("the release does not match the receiver's slot");
		}
	}

	[Theory]
	[InlineData(RemoteInventoryIntentKind.GiveToBody, GuestId, false)]
	[InlineData(RemoteInventoryIntentKind.GiveToBody, HostId, true)]
	[InlineData(RemoteInventoryIntentKind.TransferToBody, HostId, false)]
	[InlineData(RemoteInventoryIntentKind.TransferToBody, GuestId, true)]
	public void OccupiedSlot_OnlyTheReceiverDropsTheOldItem(RemoteInventoryIntentKind kind, ulong receiverId, bool full)
	{
		var resolver = new OccupiedSlotResolver();
		var (host, guest, received) = CreateSession(s => s.AddSingleton<IRemotePlacementResolver>(resolver));
		var source = receiverId == GuestId ? host : guest;
		var receiver = receiverId == GuestId ? guest : host;
		var actor = kind == RemoteInventoryIntentKind.GiveToBody ? source : receiver;
		var characters = new PlayerCharacterAccess(host.Session, host.Services.GetRequiredService<ICharacterDataControl>());
		var items = host.Services.GetRequiredService<IItemControl>();
		var incoming = WaterBottle(Incoming);
		var occupant = Item(Occupant, "bandage", Slot);
		var target = Snapshot(receiverId, true, occupant, Item(81, slot: 1));
		target.SlotCount = 3;
		if (full)
		{
			target.Items.Add(Item(80, slot: 0));
			// Also exercise starting gear known only from the snapshot in the non-full cases.
			RegisterCarried(host, receiverId, occupant);
		}

		characters.SaveCharacterData(source.SteamId, Snapshot(source.SteamId, true, incoming));
		characters.SaveCharacterData(receiverId, target);
		RegisterCarried(host, source.SteamId, incoming);

		Assert.True(actor.Services.GetRequiredService<IPlayerInteractionControl>()
			.SendRemoteInventoryIntent(Release(kind, source.SteamId, receiverId)));

		Assert.Equal(1, resolver.Calls);
		var transfer = TransferResult(received);
		Assert.Equal(source.SteamId, transfer.FromSteamId);
		Assert.Equal(receiverId, transfer.ToSteamId);
		Assert.Equal(PlayerInventoryDestination.BodySlot, transfer.Destination);
		Assert.True(transfer.ExactDestination);
		Assert.False(transfer.Returned);
		Assert.Equal(Occupant, transfer.OccupantId);
		Assert.Equal(Incoming, transfer.Item!.InstanceId);
		Assert.Equal(Slot, transfer.Item.SlotIndex);
		Assert.Empty(characters.GetCharacterData(source.SteamId)!.Items);
		var slots = characters.GetCharacterData(receiverId)!.Items.OrderBy(i => i.SlotIndex).Select(i => (i.SlotIndex, i.InstanceId));
		(int, ulong)[] expected = full ? [(0, 80UL), (1, 81UL), (Slot, Incoming)] : [(1, 81UL), (Slot, Incoming)];
		Assert.Equal(expected, slots);
		Assert.True(items.OwnsCarriedItem(receiverId, Incoming));
		Assert.True(items.OwnsCarriedItem(receiverId, Occupant));
		Assert.False(items.IsWorldItemRegistered(Occupant));

		// The receiving adapter reports the native drop at the body's actual position.
		receiver.Services.GetRequiredService<IItemControl>().SendItemDropped(Occupant, Item(Occupant, "bandage", slot: -1),
			new NetVector2(3, 4), NetVector2.Zero, parentItemId: 0, rotation: 0f);
		receiver.Services.GetRequiredService<IPlayerInteractionControl>()
			.SendPlacementOutcome(Incoming, applied: true, slot: Slot, containerInstanceId: 0, reason: "");

		Assert.Equal(ItemLocation.World(3, 4), items.FindJudgedItem(Occupant)!.Value.Location);
		Assert.True(items.IsWorldItemRegistered(Occupant));
		Assert.DoesNotContain(items.GetTransferredItems(GuestId), i => i.ItemId == Occupant);
		Assert.True(items.OwnsCarriedItem(receiverId, Incoming));
		Assert.Single(TransferResults(received));
		var drop = Assert.Single(KernelEvents(received), e => e.Kind == WireEventKind.ItemRelocated
			&& e.Identity.InstanceId == Occupant && e.NewLocation?.Kind == WireItemLocationKind.World);
		Assert.Equal(receiverId, drop.OldLocation!.Owner);
	}

	[Fact]
	public void TakingARegisteredChild_LeavesItsBagWithTheOwnerAndDetachesOnlyTheChild()
	{
		var (host, guest, received) = CreateSession();
		var characters = host.Services.GetRequiredService<ICharacterDataControl>();
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		var bag = Item(90, "backpack", slot: -1);
		var child = Item(Incoming, "bandage", slot: -1);
		bag.Contents.Add(child);
		characters.SaveHostCharacterData(Snapshot(HostId, true, bag));
		characters.SaveCharacterData(GuestId, Snapshot(GuestId, true, Item(Occupant, slot: Slot)));
		RegisterCarried(host, HostId, bag);
		Assert.True(kernel.TrySpawn(HostId, new ItemIdentity(Incoming, child.ItemId),
			ItemLocation.Contained(new ActorId(HostId), bag.InstanceId), child, out _, out _));

		Assert.True(guest.Services.GetRequiredService<IPlayerInteractionControl>()
			.SendRemoteInventoryIntent(Release(RemoteInventoryIntentKind.TransferToBody, HostId, GuestId)));

		Assert.Equal(Occupant, TransferResult(received).OccupantId);
		var remaining = Assert.Single(characters.GetHostCharacterData()!.Items);
		Assert.Equal(bag.InstanceId, remaining.InstanceId);
		Assert.Empty(remaining.Contents);
		Assert.True(kernel.OwnsCarriedItem(HostId, bag.InstanceId));
		Assert.Equal(Incoming, Assert.Single(characters.GetSavedCharacter(GuestId)!.Items).InstanceId);
		var row = kernel.FindItem(Incoming)!.Value;
		Assert.Equal(ItemLocation.Carried(new ActorId(GuestId)), row.Location);
		Assert.Equal(Slot, row.Data.SlotIndex);
	}

	[Theory]
	[InlineData(RemoteInventoryIntentKind.GiveToBody, Slot, 0UL, 0UL)]
	[InlineData(RemoteInventoryIntentKind.TransferToBody, Slot, 99UL, 0UL)]
	[InlineData(RemoteInventoryIntentKind.GiveToBody, 0, Occupant, 0UL)]
	[InlineData(RemoteInventoryIntentKind.TransferToBody, 0, Occupant, 0UL)]
	[InlineData(RemoteInventoryIntentKind.GiveToBody, -1, Occupant, 90UL)]
	[InlineData(RemoteInventoryIntentKind.GiveToBody, Slot, Occupant, 90UL)]
	[InlineData(RemoteInventoryIntentKind.TransferToBody, Slot, Occupant, 90UL)]
	public void StaleOccupantOrConflictingContainer_RefusesTheGestureBeforePlacement(
		RemoteInventoryIntentKind kind, int slot, ulong observed, ulong container)
	{
		var (host, guest, received) = CreateSession();
		var source = kind == RemoteInventoryIntentKind.GiveToBody ? GuestId : HostId;
		var receiver = source == GuestId ? HostId : GuestId;
		var characters = new PlayerCharacterAccess(host.Session, host.Services.GetRequiredService<ICharacterDataControl>());
		characters.SaveCharacterData(source, Snapshot(source, true, Item(Incoming)));
		characters.SaveCharacterData(receiver, Snapshot(receiver, true, Item(Occupant, "bandage", Slot), Item(90, "backpack", 1)));
		var release = Release(kind, source, receiver);
		release.TargetSlotIndex = slot;
		release.TargetItemInstanceId = observed;
		release.TargetContainerInstanceId = container;

		Assert.True(guest.Services.GetRequiredService<IPlayerInteractionControl>().SendRemoteInventoryIntent(release));

		var answer = Assert.Single(received, r => r.Msg == NetMsg.InventoryIntentRefused);
		Assert.Equal(Incoming, NetPacket.DecodePayload<PlayerInventoryIntentRefusedMsg>(answer.Frame).ItemInstanceId);
		Assert.DoesNotContain(received, r => r.Msg == NetMsg.PlayerPlacementQuery);
		Assert.Empty(TransferResults(received));
		Assert.Equal(Incoming, Assert.Single(characters.GetCharacterData(source)!.Items).InstanceId);
		var target = characters.GetCharacterData(receiver)!.Items;
		Assert.Equal(Occupant, Assert.Single(target, i => i.SlotIndex == Slot).InstanceId);
		Assert.Empty(Assert.Single(target, i => i.InstanceId == 90).Contents);
	}

	[Theory]
	[InlineData(true, false)]
	[InlineData(false, false)]
	[InlineData(false, true)]
	public void FailedLivePlacement_RestoresTheOriginalSourceAndOnlyAnUndroppedOccupant(bool child, bool dropped)
	{
		var (host, guest, received) = CreateSession();
		var characters = host.Services.GetRequiredService<ICharacterDataControl>();
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		var source = Item(Incoming, "bandage", 1);
		var original = Snapshot(HostId, true, source);
		if (child)
		{
			var bag = Item(90, "backpack", 1);
			bag.Contents.Add(source);
			original = Snapshot(HostId, true, Item(80, slot: 0), bag, Item(81, slot: 2));
			RegisterCarried(host, HostId, bag);
		}

		characters.SaveHostCharacterData(original);
		characters.SaveCharacterData(GuestId, Snapshot(GuestId, true, Item(Occupant, "rock", Slot)));
		var receiver = guest.Services.GetRequiredService<IPlayerInteractionControl>();
		Assert.True(receiver.SendRemoteInventoryIntent(Release(RemoteInventoryIntentKind.TransferToBody, HostId, GuestId)));
		if (dropped)
		{
			guest.Services.GetRequiredService<IItemControl>().SendItemDropped(Occupant, Item(Occupant, "rock", -1),
				new NetVector2(3, 4), NetVector2.Zero, parentItemId: 0, rotation: 0f);
		}

		receiver.SendPlacementOutcome(Incoming, false, -1, 0, "the destination changed");
		var returned = Assert.Single(TransferResults(received), t => t.Returned);
		Assert.Equal(HostId, returned.ToSteamId);
		Assert.Equal(1, returned.Item!.SlotIndex);
		Assert.Equal(child ? 90UL : 0UL, returned.TargetParentItemId);
		var home = Assert.Single(characters.GetHostCharacterData()!.Items, i => i.SlotIndex == 1);
		Assert.Equal(Incoming, child ? Assert.Single(home.Contents).InstanceId : home.InstanceId);
		Assert.Equal(child ? ItemLocation.Contained(new ActorId(HostId), 90) : ItemLocation.Carried(new ActorId(HostId)),
			kernel.FindItem(Incoming)!.Value.Location);
		var target = characters.GetSavedCharacter(GuestId)!.Items;
		if (dropped)
		{
			Assert.Empty(target);
			Assert.True(kernel.IsWorldItem(Occupant));
		}
		else
		{
			Assert.Equal(Occupant, Assert.Single(target).InstanceId);
			Assert.True(kernel.OwnsCarriedItem(GuestId, Occupant));
		}
	}

	[Fact]
	public void OccupantChangesWhileAnswerIsInFlight_HostRechecksBeforeCommitting()
	{
		var (host, guest, network) = TestNode.CreatePairWithNetwork(HostId, GuestId, LobbyId);
		MarkInWorld(host);
		MarkInWorld(guest);
		var characters = host.Services.GetRequiredService<ICharacterDataControl>();
		characters.SaveHostCharacterData(Snapshot(HostId, true, Item(Incoming)));
		characters.SaveCharacterData(GuestId, Snapshot(GuestId, true, Item(Occupant, slot: Slot)));
		var messages = CaptureHostMessages(host);
		network.SetFaults(GuestId, HostId, new LinkFaults { DelayMs = 50 });

		Assert.True(host.Services.GetRequiredService<IPlayerInteractionControl>()
			.SendRemoteInventoryIntent(Release(RemoteInventoryIntentKind.GiveToBody, HostId, GuestId)));
		characters.SaveCharacterData(GuestId, Snapshot(GuestId, true, Item(88, slot: Slot)));
		network.Advance(50);

		Assert.Contains(NetMsg.PlayerPlacementAnswer, messages);
		Assert.Equal(Incoming, Assert.Single(characters.GetHostCharacterData()!.Items).InstanceId);
		Assert.Equal(88UL, Assert.Single(characters.GetSavedCharacter(GuestId)!.Items).InstanceId);
	}

	[Fact]
	public void GroundGive_ForwardsTheExpectedOccupantAndWaitsForTheReceiversPickup()
	{
		var (host, guest, received) = CreateSession();
		var characters = host.Services.GetRequiredService<ICharacterDataControl>();
		characters.SaveHostCharacterData(Snapshot(HostId, true));
		characters.SaveCharacterData(GuestId, Snapshot(GuestId, true, Item(Occupant, "bandage", Slot)));
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(kernel.TrySpawn(HostId, new ItemIdentity(Incoming, "rock"), ItemLocation.World(1, 1), Item(Incoming, "rock"), out _, out _));
		var giver = host.Services.GetRequiredService<IPlayerInteractionControl>();
		var release = Release(RemoteInventoryIntentKind.GiveToBody, HostId, GuestId);
		release.TargetItemInstanceId = 0;
		Assert.False(giver.SendRemoteInventoryIntent(release));
		Assert.DoesNotContain(received, r => r.Msg == NetMsg.RemoteInventoryIntent);
		release.TargetItemInstanceId = Occupant;
		Assert.True(giver.SendRemoteInventoryIntent(release));

		var frame = Assert.Single(received, r => r.Msg == NetMsg.RemoteInventoryIntent);
		var pickup = NetPacket.DecodePayload<RemoteInventoryIntentMsg>(frame.Frame);
		Assert.Equal(RemoteInventoryIntentKind.PickUpToSlot, pickup.Kind);
		Assert.Equal(guest.SteamId, pickup.OwnerSteamId);
		Assert.Equal(guest.SteamId, pickup.TargetBodySteamId);
		Assert.Equal(Incoming, pickup.ItemInstanceId);
		Assert.Equal(Slot, pickup.TargetSlotIndex);
		Assert.Equal(Occupant, pickup.TargetItemInstanceId);
		Assert.True(kernel.IsWorldItem(Incoming));
		Assert.Empty(TransferResults(received));
		Assert.Empty(characters.GetHostCharacterData()!.Items);
		Assert.Equal(Occupant, Assert.Single(characters.GetSavedCharacter(GuestId)!.Items).InstanceId);
	}

	private static RemoteInventoryIntentMsg Release(RemoteInventoryIntentKind kind, ulong owner, ulong receiver) => new()
	{
		Kind = kind,
		OwnerSteamId = owner,
		ItemInstanceId = Incoming,
		TargetBodySteamId = receiver,
		TargetSlotIndex = Slot,
		TargetItemInstanceId = Occupant,
	};

	private static void RegisterCarried(TestNode host, ulong owner, CharacterItemMsg item)
	{
		if (owner == GuestId)
		{
			host.Services.GetRequiredService<IItemControl>().AdoptTransferredItem(owner, item.InstanceId, item);
			return;
		}

		Assert.True(host.Services.GetRequiredService<ItemKernelAuthority>()
			.TrySpawnCarried(owner, item.InstanceId, item.ItemId, item, out _, out _));
	}
}
