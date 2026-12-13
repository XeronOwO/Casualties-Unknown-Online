using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.PlayerInteractionTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

[Trait("Category", "Integration")]
public class ContainerChildTransferTests
{
	private const ulong Source = 90;
	private const ulong Target = 91;

	private sealed class BagResolver : IRemotePlacementResolver
	{
		internal List<ulong> Questions { get; } = [];
		internal int Available { get; set; } = 2;
		internal ulong Destination { get; init; } = Target;

		public RemotePlacementResolution Resolve(CharacterItemMsg item, int requestedSlot, ulong requestedContainerInstanceId,
			ulong occupantId, bool returning = false)
		{
			Questions.Add(item.InstanceId);
			return requestedSlot == -1 && requestedContainerInstanceId == Target && occupantId == 0 && !returning
				&& Available > 0 && item.ItemId != "rock"
				? RemotePlacementResolution.IntoContainer(Destination)
				: RemotePlacementResolution.Refused("no room");
		}
	}

	[Theory]
	[InlineData(HostId, HostId)]
	[InlineData(GuestId, HostId)]
	[InlineData(HostId, GuestId)]
	[InlineData(GuestId, GuestId)]
	public void GiveAndTake_MoveDirectChildrenInOrder_OneOutcomeAtATime(ulong sourceId, ulong requester)
	{
		var resolver = new BagResolver();
		var (host, guest, received) = CreateSession(services =>
		{
			services.AddSingleton<IRemotePlacementResolver>(resolver);
			services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<HostRulesOptions>>(
				new MutableOptionsMonitor<HostRulesOptions>(new HostRulesOptions { RemoteBackpackAccess = RemoteBackpackAccess.UnconsciousOrDeadOnly })));
		});
		var receiver = sourceId == HostId ? guest : host;
		var nested = Item(63, "trashbag");
		nested.Contents = [Item(64, "bandage")];
		Seed(host, sourceId, Source, sourceId == requester, Item(43, "bandage"), Item(44, "rock"), nested, WaterBottle(41), Item(42));
		Seed(host, receiver.SteamId, Target, receiver.SteamId == requester, Item(45));
		var interaction = Control(receiver);
		interaction.TransferReceived += transfer =>
		{
			if (transfer.ExactDestination && transfer.ToSteamId == receiver.SteamId)
			{
				resolver.Available--;
				interaction.SendPlacementOutcome(transfer.Item!.InstanceId, true, -1, Target, "");
			}
		};

		Assert.True(Control(requester == HostId ? host : guest).SendRemoteInventoryIntent(Release(sourceId)));

		Assert.Equal([43UL, 44UL, 41UL, 42UL], resolver.Questions);
		var transfers = TransferResults(received);
		Assert.Equal([43UL, 41UL], transfers.Select(t => t.Item!.InstanceId));
		Assert.Equal([false, true], transfers.Select(t => t.SuppressContainerSound));
		Assert.All(transfers, transfer =>
		{
			Assert.True(transfer.ExactDestination);
			Assert.False(transfer.Returned);
			Assert.Equal(PlayerInventoryDestination.Container, transfer.Destination);
			Assert.Equal(Target, transfer.TargetParentItemId);
			Assert.Equal(sourceId, transfer.FromSteamId);
			Assert.Equal(receiver.SteamId, transfer.ToSteamId);
			foreach (var node in new[] { host, guest })
			{
				var child = Kernel(node).FindItem(transfer.Item!.InstanceId)!.Value;
				Assert.Equal(ItemLocation.Contained(new ActorId(receiver.SteamId), Target), child.Location);
				Assert.Equal(-1, child.Data.SlotIndex);
			}
		});
		Assert.DoesNotContain(received, r => r.Msg == NetMsg.InventoryIntentRefused);
		var source = SavedBag(host, sourceId);
		var target = SavedBag(host, receiver.SteamId);
		Assert.Equal((Source, -4), (source.InstanceId, source.SlotIndex));
		Assert.Equal((Target, 2), (target.InstanceId, target.SlotIndex));
		Assert.Equal([44UL, 63UL, 42UL], ChildIds(source));
		Assert.Equal(64UL, Assert.Single(source.Contents[1].Contents).InstanceId);
		Assert.Equal([45UL, 43UL, 41UL], ChildIds(target));
		Assert.Equal(500f, Assert.Single(target.Contents[2].Liquids).Amount);
		Assert.All(target.Contents, item => Assert.Equal(target.SlotIndex, item.SlotIndex));

		// A reconnect whose snapshot lacks the bag must receive the up-to-date guest root alone.
		var restored = Snapshot(GuestId, true);
		var entries = host.Services.GetRequiredService<IItemControl>().GetTransferredItems(GuestId);
		Assert.Equal(1, TransferTableRestoreMerge.Apply(restored, entries).Appended);
		var bag = Assert.Single(restored.Items);
		Assert.Equal(ChildIds(SavedBag(host, GuestId)), ChildIds(bag));
		Assert.Equal(SavedBag(host, GuestId).InstanceId, Assert.Single(entries).ItemId);
	}

	[Theory]
	[InlineData("missing")]
	[InlineData("elsewhere")]
	[InlineData("parent-changed")]
	[InlineData("owner-changed")]
	public void Reconnect_WithAnOlderBagReport_RecoversOnlyMissingConfirmedChildren(string scenario)
	{
		var (host, guest, _) = CreateSession();
		Seed(host, HostId, Source, true, WaterBottle(43));
		Seed(host, GuestId, Target, true, Item(45));
		var stale = PlayerCharacterAccess.CloneCharacter(Characters(host).GetCharacterData(GuestId)!);
		var bag = Assert.Single(stale.Items);
		bag.SlotIndex = 1;
		bag.Label = "my bag";
		Assert.True(Control(host).SendRemoteInventoryIntent(Release(HostId)));
		Control(guest).SendPlacementOutcome(43, true, -1, Target, "");
		var other = Item(92, "trashbag", 0);
		stale.Items.Add(other);
		if (scenario == "elsewhere")
		{
			other.Contents.Add(WaterBottle(43));
		}
		else if (scenario == "parent-changed")
		{
			Assert.True(Kernel(host).TrySpawnCarried(GuestId, other.InstanceId, other.ItemId, other, out _, out _));
			Assert.True(Kernel(host).TryPickup(GuestId, 43, new ActorId(GuestId), out _, out _));
			Assert.True(Kernel(host).TryDrop(GuestId, 43, ItemLocation.Contained(new ActorId(GuestId), other.InstanceId), null, out _, out _));
		}
		else if (scenario == "owner-changed")
		{
			Assert.True(Kernel(host).TryTransfer(GuestId, Target, new ActorId(HostId), bag, out _, out _));
		}

		host.Services.GetRequiredService<CharacterReconnectRestore>().Prepare(GuestId, stale, null);
		if (scenario == "owner-changed")
		{
			Assert.Equal(other.InstanceId, Assert.Single(stale.Items).InstanceId);
			return;
		}
		Assert.Equal("my bag", bag.Label);
		if (scenario == "missing")
		{
			var child = Assert.Single(bag.Contents, c => c.InstanceId == 43);
			Assert.Equal(1, child.SlotIndex);
			Assert.Equal(500f, Assert.Single(child.Liquids).Amount);
		}
		else
		{
			Assert.Equal(45UL, Assert.Single(bag.Contents).InstanceId);
			Assert.Equal(scenario == "elsewhere" ? 1 : 0, other.Contents.Count);
		}
	}

	[Theory]
	[InlineData("empty")]
	[InlineData("full")]
	[InlineData("wrong-container")]
	public void NothingFits_RefusesTheOriginalGestureOnce_AndKeepsBothBags(string reason)
	{
		var resolver = new BagResolver { Available = reason == "full" ? 0 : 2, Destination = reason == "wrong-container" ? 99UL : Target };
		var (host, guest, received) = CreateSession(s => s.AddSingleton<IRemotePlacementResolver>(resolver));
		Seed(host, GuestId, Source, true, reason == "empty" ? [] : [Item(43), Item(41)]);
		Seed(host, HostId, Target, true, Item(45));
		var revision = Kernel(host).CurrentGlobalRevision;
		Assert.True(Control(guest).SendRemoteInventoryIntent(Release(GuestId)));
		Assert.Equal(revision, Kernel(host).CurrentGlobalRevision);
		Assert.Empty(TransferResults(received));
		Assert.Equal(reason == "empty" ? 0 : 2, SavedBag(host, GuestId).Contents.Count);
		Assert.Equal(45UL, Assert.Single(SavedBag(host, HostId).Contents).InstanceId);
		var frame = Assert.Single(received, r => r.Msg == NetMsg.InventoryIntentRefused);
		var refusal = NetPacket.DecodePayload<PlayerInventoryIntentRefusedMsg>(frame.Frame);
		Assert.Equal((int)RemoteInventoryIntentKind.MoveContainerChildren, refusal.Kind);
		Assert.Equal(Source, refusal.ItemInstanceId);
	}

	[Theory]
	[InlineData("source-moved")]
	[InlineData("child-removed")]
	[InlineData("child-changed")]
	[InlineData("target-filled")]
	[InlineData("target-replaced")]
	[InlineData("target-transferred")]
	public void StaleAnswer_CannotApplyToADifferentChildOrLoad(string change)
	{
		var (host, guest, network) = TestNode.CreatePairWithNetwork(HostId, GuestId, LobbyId);
		MarkInWorld(host);
		MarkInWorld(guest);
		Seed(host, HostId, Source, true, Item(43), Item(41));
		Seed(host, GuestId, Target, true);
		network.SetFaults(GuestId, HostId, new LinkFaults { DelayMs = 50 });
		var messages = CaptureHostMessages(host);
		Assert.True(Control(host).SendRemoteInventoryIntent(Release(HostId)));
		var source = SavedBag(host, HostId);
		var target = SavedBag(host, GuestId);
		switch (change)
		{
			case "source-moved": source.SlotIndex = 1; break;
			case "child-removed": source.Contents.RemoveAt(0); break;
			case "child-changed": source.Contents[0].Condition = 0.25f; break;
			case "target-filled": target.Contents.Add(Item(85)); break;
			case "target-replaced": target.InstanceId = 99; break;
			case "target-transferred":
				Assert.True(Kernel(host).TryTransfer(GuestId, Target, new ActorId(HostId), target, out _, out _));
				break;
		}
		var revision = Kernel(host).CurrentGlobalRevision;
		network.Advance(50);
		Assert.Contains(NetMsg.PlayerPlacementAnswer, messages);
		Assert.Equal(revision, Kernel(host).CurrentGlobalRevision);
		Assert.Equal(ItemLocation.Contained(new ActorId(HostId), Source), Kernel(host).FindItem(43)!.Value.Location);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void LivePlacementFails_ReturnsToSourceBeforeTryingTheNextChild(bool freshReport)
	{
		var (host, guest, received) = CreateSession();
		Seed(host, HostId, Source, true, WaterBottle(43), Item(41));
		Seed(host, GuestId, Target, true);
		Assert.True(Control(host).SendRemoteInventoryIntent(Release(HostId)));
		Assert.Single(TransferResults(received));
		if (freshReport)
		{
			SavedBag(host, GuestId).Contents.Clear();
		}
		Control(guest).SendPlacementOutcome(43, false, -1, 0, "the live bag refused this item");
		Control(guest).SendPlacementOutcome(41, true, -1, Target, "");
		var results = TransferResults(received);
		Assert.Equal([43UL, 43UL, 41UL], results.Select(t => t.Item!.InstanceId));
		Assert.Equal([false, true, false], results.Select(t => t.SuppressContainerSound));
		Assert.True(results[1].Returned);
		Assert.Equal(Source, results[1].TargetParentItemId);
		Assert.Equal(ItemLocation.Contained(new ActorId(HostId), Source), Kernel(host).FindItem(43)!.Value.Location);
		Assert.Equal(500f, Assert.Single(Assert.Single(SavedBag(host, HostId).Contents).Liquids).Amount);
		Assert.Equal(41UL, Assert.Single(SavedBag(host, GuestId).Contents).InstanceId);
		Assert.Equal(41UL, Assert.Single(Assert.Single(host.Services.GetRequiredService<IItemControl>()
			.GetTransferredItems(GuestId)).Item.Contents).InstanceId);
	}

	[Fact]
	public void FailedOutcome_CannotRecoverAnItemAlreadyTakenOutOfTheTarget()
	{
		var (host, guest, received) = CreateSession();
		Seed(host, HostId, Source, true, Item(43), Item(41));
		Seed(host, GuestId, Target, true);
		Assert.True(Control(host).SendRemoteInventoryIntent(Release(HostId)));
		Assert.True(Kernel(host).TryPickup(GuestId, 43, new ActorId(GuestId), out _, out _));
		Control(guest).SendPlacementOutcome(43, false, -1, 0, "stale refusal");
		Assert.Single(TransferResults(received));
		Assert.Equal(ItemLocation.Carried(new ActorId(GuestId)), Kernel(host).FindItem(43)!.Value.Location);
		Assert.Equal(41UL, Assert.Single(SavedBag(host, HostId).Contents).InstanceId);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void MissingReply_BlocksOverlappingMovesUntilTimeout_AndLateReportsDoNotResume(bool missingAnswer)
	{
		var resolver = new BagResolver();
		var (host, guest, network) = TestNode.CreatePairWithNetwork(HostId, GuestId, LobbyId, s => s.AddSingleton<IRemotePlacementResolver>(resolver));
		MarkInWorld(host);
		MarkInWorld(guest);
		Seed(host, HostId, Source, true, Item(43), Item(41));
		Seed(host, GuestId, Target, true);
		if (missingAnswer)
		{
			network.SetFaults(GuestId, HostId, new LinkFaults { DropMessageId = NetMsg.PlayerPlacementAnswer });
		}
		var control = Control(host);
		Assert.True(control.SendRemoteInventoryIntent(Release(HostId)));
		control.HandlePlacementOutcome(HostId, new PlayerPlacementOutcomeMsg { ItemInstanceId = 43, Applied = true, ContainerInstanceId = Target });
		Assert.False(control.SendRemoteInventoryIntent(Release(HostId)));
		Assert.Single(resolver.Questions);
		network.ClearFaults(GuestId, HostId);
		host.Clock.Advance((missingAnswer ? RemotePlacementService.AnswerTimeoutMs : RemotePlacementService.CommittedPlacementTtlMs) + 1);
		Control(guest).SendPlacementOutcome(43, true, -1, Target, "");
		control.Update();
		Assert.Single(resolver.Questions);
		Assert.True(control.SendRemoteInventoryIntent(Release(HostId)));
		Assert.Equal([43UL, missingAnswer ? 43UL : 41UL], resolver.Questions);
	}

	private static void Seed(TestNode host, ulong owner, ulong bagId, bool conscious, params CharacterItemMsg[] children)
	{
		var bag = Item(bagId, "backpack", bagId == Source ? -4 : 2);
		bag.Contents = [.. children];
		foreach (var child in children)
		{
			child.SlotIndex = bag.SlotIndex;
		}
		Characters(host).SaveCharacterData(owner, Snapshot(owner, conscious, bag));
		Assert.True(Kernel(host).TrySpawnCarried(owner, bagId, bag.ItemId, bag, out _, out _));
		foreach (var child in children)
		{
			Assert.True(Kernel(host).TrySpawn(owner, new ItemIdentity(child.InstanceId, child.ItemId),
				ItemLocation.Contained(new ActorId(owner), bagId), child, out _, out _));
		}
		if (owner == GuestId)
		{
			host.Services.GetRequiredService<IItemControl>().RegisterTransferredItem(owner, bagId, PlayerCharacterAccess.CloneItem(bag));
		}
	}

	private static IPlayerInteractionControl Control(TestNode node) => node.Services.GetRequiredService<IPlayerInteractionControl>();
	private static ItemKernelAuthority Kernel(TestNode node) => node.Services.GetRequiredService<ItemKernelAuthority>();
	private static PlayerCharacterAccess Characters(TestNode host) => new(host.Session, host.Services.GetRequiredService<ICharacterDataControl>());
	private static CharacterItemMsg SavedBag(TestNode host, ulong owner) => Assert.Single(Characters(host).GetCharacterData(owner)!.Items);
	private static IEnumerable<ulong> ChildIds(CharacterItemMsg bag) => bag.Contents.Select(i => i.InstanceId);
	private static RemoteInventoryIntentMsg Release(ulong owner) => new()
	{
		Kind = RemoteInventoryIntentKind.MoveContainerChildren,
		OwnerSteamId = owner,
		TargetBodySteamId = owner == HostId ? GuestId : HostId,
		ItemInstanceId = Source,
		TargetContainerInstanceId = Target,
	};
}
