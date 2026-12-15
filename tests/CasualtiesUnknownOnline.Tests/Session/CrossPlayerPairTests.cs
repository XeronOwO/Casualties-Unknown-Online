using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Configuration;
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
public class CrossPlayerPairTests
{
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void JustPickedUpBandage_OnlyReplacesAPreviousOccupantThatLeftTheInventory(bool dropped)
	{
		var (host, guest, _) = CreateSession();
		var store = host.Services.GetRequiredService<ICharacterDataControl>();
		var from = SeedBag(host, host, Item(42, "bandage"));
		var to = new List<RemoteInventoryIntentMsg>();
		Interaction(guest).RemoteInventoryIntentReceived += to.Add;
		store.SaveCharacterData(GuestId, Snapshot(GuestId, true, Item(52, "wrench")));
		Assert.True(Kernel(host).TrySpawnCarried(GuestId, 52, "wrench", Item(52, "wrench"), out _, out _));
		if (dropped)
		{
			Assert.True(Kernel(host).TryDrop(GuestId, 52, ItemLocation.World(1, 1), null, out _, out _));
		}
		Assert.True(Kernel(host).TrySpawnCarried(GuestId, 43, "bandage", Item(43, "bandage"), out _, out _));
		Assert.True(Interaction(host).SendRemoteInventoryIntent(Request(host, guest, RemoteInventoryIntentKind.CombineItems)));
		var a = Assert.Single(from);
		var b = Assert.Single(to);
		a.PairReady = b.PairReady = true;
		a.Condition = 0.75f;
		b.Condition = 0.5f;
		Interaction(host).SendRemoteInventoryIntent(a);
		Interaction(guest).SendRemoteInventoryIntent(b);
		Assert.Equal(dropped ? 0.25f : 0.75f, SavedChild(host, host).Condition);
		Assert.Equal(dropped ? 43UL : 52UL, Assert.Single(store.GetSavedCharacter(GuestId)!.Items).InstanceId);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void MergeBeforeTheNextCharacterReport_UsesTheCommittedBagsAndPreservesUnrelatedSlots(bool hostDrags)
	{
		var (host, guest, _) = CreateSession();
		var store = host.Services.GetRequiredService<ICharacterDataControl>();
		var from = SeedBag(host, host, Item(42, "bandage"));
		var to = SeedBag(host, guest, Item(43, "bandage"));
		store.SaveHostCharacterData(Snapshot(HostId, true, Item(81, "wrench", 1)));
		store.SaveCharacterData(GuestId, Snapshot(GuestId, true, Item(82, "wrench", 1)));
		Assert.True(Interaction(hostDrags ? host : guest).SendRemoteInventoryIntent(Request(host, guest, RemoteInventoryIntentKind.CombineItems)));
		var a = Assert.Single(from);
		var b = Assert.Single(to);
		a.PairReady = b.PairReady = true;
		a.Condition = 0.75f;
		b.Condition = 0.5f;
		Interaction(host).SendRemoteInventoryIntent(a);
		Assert.Single(store.GetHostCharacterData()!.Items);
		Interaction(guest).SendRemoteInventoryIntent(b);
		foreach (var (data, tool, bag, amount) in new[]
		{
			(store.GetHostCharacterData()!, 81UL, 142UL, 0.25f),
			(store.GetSavedCharacter(GuestId)!, 82UL, 143UL, 1f),
		})
		{
			Assert.Equal(2, data.Items.Count);
			Assert.Contains(data.Items, i => i.InstanceId == tool && i.SlotIndex == 1);
			var child = Assert.Single(data.Items.Single(i => i.InstanceId == bag).Contents);
			Assert.Equal(amount, child.Condition);
			Assert.Equal("marked", child.Label);
		}
	}

	[Theory]
	[InlineData(true, true)]
	[InlineData(true, false)]
	[InlineData(false, true)]
	[InlineData(false, false)]
	public void PourEachWay_HoldersConfirmOnlyTheirOwnBottle_OneBatchPreservesBothBags(bool hostPours, bool quick)
	{
		var (host, guest, _) = CreateSession();
		var source = hostPours ? host : guest;
		var receiver = hostPours ? guest : host;
		var from = SeedBag(host, source, WaterBottle(42, 475, 0.95f));
		var to = SeedBag(host, receiver, WaterBottle(43, 50, 0.1f));
		var batches = new List<CommittedBatch>();
		Kernel(host).BatchCommitted += batches.Add;
		var gesture = Request(source, receiver, quick ? RemoteInventoryIntentKind.QuickTransferLiquid : RemoteInventoryIntentKind.TransferLiquid);
		Assert.True(Interaction(quick ? source : receiver).SendRemoteInventoryIntent(gesture));
		var a = Assert.Single(from);
		var b = Assert.Single(to);
		Assert.Equal(a.PairQueryId, b.PairQueryId);
		Assert.Empty(b.SourceLiquids);
		b.PairReady = true;
		b.TargetLiquids = [Stack("water", 400)];
		Assert.True(Interaction(receiver).SendRemoteInventoryIntent(b));
		Assert.Empty(batches);
		Assert.False(Interaction(receiver).SendRemoteInventoryIntent(b));
		a.PairReady = true;
		a.SourceLiquids = [Stack("juice", 50), Stack("water", 150)];
		Assert.True(Interaction(source).SendRemoteInventoryIntent(a));
		Assert.Equal(a.PairQueryId, Assert.Single(batches).OperationId.Value);
		Assert.Equal(2, from.Count);
		Assert.Equal(2, to.Count);
		var amount = quick ? 100f : 12.375f;
		Assert.Equal(200 - amount, from[1].PairResult!.Liquids.Sum(s => s.Amount));
		Assert.Equal(400 + amount, to[1].PairResult!.Liquids.Sum(s => s.Amount));
		foreach (var peer in new[] { host, guest })
		{
			var left = Kernel(peer).FindItem(42)!.Value;
			var right = Kernel(peer).FindItem(43)!.Value;
			Assert.Equal(ItemLocation.Contained(new ActorId(source.SteamId), 142), left.Location);
			Assert.Equal(ItemLocation.Contained(new ActorId(receiver.SteamId), 143), right.Location);
			Assert.Equal(50 - amount / 4, left.Data.Liquids[0].Amount);
			Assert.Equal(new ItemLiquidStack("juice", amount / 4), right.Data.Liquids[1]);
		}
		Assert.Equal(200 - amount, SavedChild(host, source).Liquids.Sum(s => s.Amount));
		Assert.Equal(400 + amount, SavedChild(host, receiver).Liquids.Sum(s => s.Amount));
		var ledger = Assert.Single(host.Services.GetRequiredService<IItemControl>().GetTransferredItems(GuestId));
		Assert.Equal(hostPours ? 400 + amount : 200 - amount, Assert.Single(ledger.Item.Contents).Liquids.Sum(s => s.Amount));
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void OrdinaryMerge_UsesLiveConditionsAndLeavesTheRemainderOnTheOriginalBody(bool give)
	{
		var (host, guest, _) = CreateSession();
		var from = SeedBag(host, guest, Item(42, "bandage"));
		var to = SeedBag(host, host, Item(43, "bandage"));
		Assert.True(Interaction(give ? guest : host).SendRemoteInventoryIntent(Request(guest, host, RemoteInventoryIntentKind.CombineItems)));
		var a = Assert.Single(from);
		var b = Assert.Single(to);
		a.PairReady = b.PairReady = true;
		a.Condition = 0.5f;
		b.Condition = 0.875f;
		Interaction(guest).SendRemoteInventoryIntent(a);
		Assert.Equal(0.75f, SavedChild(host, guest).Condition);
		Interaction(host).SendRemoteInventoryIntent(b);
		Assert.Equal(0.375f, SavedChild(host, guest).Condition);
		Assert.Equal(1f, SavedChild(host, host).Condition);
		Assert.Equal(0.375f, from[1].PairResult!.Condition);
		Assert.Equal(1f, to[1].PairResult!.Condition);
	}

	[Theory]
	[InlineData("swapped")]
	[InlineData("receiver-states-source")]
	[InlineData("source-states-receiver")]
	[InlineData("expired")]
	[InlineData("access-changed")]
	[InlineData("answer-changed")]
	[InlineData("declined")]
	public void ChangedOrInvalidConfirmation_NeverDrainsEitherBag(string refusal)
	{
		var (host, guest, _) = CreateSession(services => services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<HostRulesOptions>>(
			new MutableOptionsMonitor<HostRulesOptions>(new HostRulesOptions { RemoteBackpackAccess = RemoteBackpackAccess.UnconsciousOrDeadOnly }))));
		var from = SeedBag(host, host, WaterBottle(42));
		var to = SeedBag(host, guest, WaterBottle(43, 50, 0.1f), conscious: false);
		Assert.True(Interaction(host).SendRemoteInventoryIntent(Request(host, guest, RemoteInventoryIntentKind.TransferLiquid)));
		var a = Assert.Single(from);
		var b = Assert.Single(to);
		a.PairReady = true;
		b.PairReady = refusal != "declined";
		a.SourceLiquids = [Stack("water", 100)];
		b.TargetLiquids = [Stack("water", 50)];
		if (refusal == "source-states-receiver")
		{
			a.TargetLiquids = b.TargetLiquids;
		}
		Interaction(host).HandleRemoteInventoryIntentRequest(HostId, a);
		switch (refusal)
		{
			case "swapped":
				Assert.True(Kernel(host).TryTransfer(GuestId, 143, new ActorId(HostId), Item(143, "backpack"), out _, out _));
				break;
			case "receiver-states-source":
				b.SourceLiquids = a.SourceLiquids;
				break;
			case "expired":
				host.Clock.Advance(RemoteIntentArbitration.LeaseMs);
				break;
			case "access-changed":
				var store = host.Services.GetRequiredService<ICharacterDataControl>();
				var guestData = PlayerCharacterAccess.CloneCharacter(store.GetSavedCharacter(GuestId)!);
				guestData.Health!.Conscious = true;
				store.SaveCharacterData(GuestId, guestData);
				break;
			case "answer-changed":
				b.Amount = 200;
				break;
		}
		var revision = Kernel(host).CurrentGlobalRevision;
		Interaction(host).HandleRemoteInventoryIntentRequest(GuestId, b);
		Assert.Equal(revision, Kernel(host).CurrentGlobalRevision);
		Assert.Equal(500, Assert.Single(SavedChild(host, host).Liquids).Amount);
		Assert.Equal(50, Assert.Single(SavedChild(host, guest).Liquids).Amount);
	}

	[Fact]
	public void DelayedSnapshot_CannotPutAnInstalledCellBackInTheSourceBag()
	{
		var (host, guest, _) = CreateSession();
		var from = SeedBag(host, guest, Item(42, "smallbattery"));
		var to = SeedBag(host, host, Item(43, "flashlight"));
		var store = host.Services.GetRequiredService<CharacterDataStore>();
		var stale = PlayerCharacterAccess.CloneCharacter(store.GetSavedCharacter(GuestId)!);
		Assert.True(Interaction(host).SendRemoteInventoryIntent(Request(guest, host, RemoteInventoryIntentKind.LoadBattery)));
		from[0].PairReady = to[0].PairReady = true;
		Interaction(host).SendRemoteInventoryIntent(to[0]);
		Interaction(guest).SendRemoteInventoryIntent(from[0]);
		Assert.Equal(ItemLocation.Terminal(), Kernel(host).FindItem(42)!.Value.Location);
		Assert.True(store.SaveReportedCharacterData(GuestId, stale));
		Assert.Empty(Assert.Single(store.GetSavedCharacter(GuestId)!.Items).Contents);
	}

	private static List<RemoteInventoryIntentMsg> SeedBag(TestNode host, TestNode holder, CharacterItemMsg child, bool conscious = true)
	{
		var bag = Item(child.InstanceId + 100, "backpack", -4);
		child.Label = "marked";
		child.SlotIndex = bag.SlotIndex;
		bag.Contents = [child];
		var store = host.Services.GetRequiredService<ICharacterDataControl>();
		var snapshot = Snapshot(holder.SteamId, conscious, bag);
		if (host == holder)
		{
			store.SaveHostCharacterData(snapshot);
		}
		else
		{
			store.SaveCharacterData(holder.SteamId, snapshot);
		}
		Assert.True(Kernel(host).TrySpawnCarried(holder.SteamId, bag.InstanceId, bag.ItemId, bag, out _, out _));
		Assert.True(Kernel(host).TrySpawn(holder.SteamId, new ItemIdentity(child.InstanceId, child.ItemId),
			ItemLocation.Contained(new ActorId(holder.SteamId), bag.InstanceId), child, out _, out _));
		var deliveries = new List<RemoteInventoryIntentMsg>();
		Interaction(holder).RemoteInventoryIntentReceived += deliveries.Add;
		return deliveries;
	}

	private static CharacterItemMsg SavedChild(TestNode host, TestNode holder)
	{
		var store = host.Services.GetRequiredService<ICharacterDataControl>();
		var snapshot = host == holder ? store.GetHostCharacterData() : store.GetSavedCharacter(holder.SteamId);
		var child = Assert.Single(Assert.Single(snapshot!.Items).Contents);
		Assert.Equal("marked", child.Label);
		Assert.Equal(-4, child.SlotIndex);
		return child;
	}

	private static IPlayerInteractionControl Interaction(TestNode node) => node.Services.GetRequiredService<IPlayerInteractionControl>();
	private static ItemKernelAuthority Kernel(TestNode node) => node.Services.GetRequiredService<ItemKernelAuthority>();
	private static LiquidStackMsg Stack(string id, float amount) => new() { LiquidId = id, Amount = amount };
	private static RemoteInventoryIntentMsg Request(TestNode source, TestNode target, RemoteInventoryIntentKind kind) => new()
	{
		Kind = kind,
		OwnerSteamId = source.SteamId,
		TargetBodySteamId = target.SteamId,
		ItemInstanceId = 42,
		TargetItemInstanceId = 43,
		Amount = kind == RemoteInventoryIntentKind.TransferLiquid ? 12.375f : 0f,
	};
}
