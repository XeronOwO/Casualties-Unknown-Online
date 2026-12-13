using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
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
public class RemoteLiquidTransferTests
{
	[Fact]
	public void Release_QuickSendsOnce_ManualWaitsForTheOperatorsUnroundedSelection()
	{
		var window = new RemoteDragIntentCapture();
		window.Open(42, HostId, GuestId, true, RemoteDragNoOp.None);
		Assert.False(window.BeginLiquidTransfer(42, 43, HostId, quick: true));
		var quick = Assert.Single(window.Close().Intents);
		Assert.Equal(RemoteInventoryIntentKind.QuickTransferLiquid, quick.Kind);
		Assert.Equal(42UL, quick.ItemInstanceId);
		Assert.Equal(43UL, quick.TargetItemInstanceId);
		Assert.Equal(0f, quick.Amount);

		window.Open(42, HostId, GuestId, true, RemoteDragNoOp.None);
		Assert.True(window.BeginLiquidTransfer(42, 43, HostId, quick: false));
		var release = window.Close();
		Assert.True(release.ProducedNothing);
		Assert.Equal(RemoteDragNoOp.LocalUiOnly, release.NoOp);
		var confirm = RemoteDragIntentCapture.FinishLiquidTransfer(42, 43, HostId, 12.375f);
		Assert.NotNull(confirm);
		Assert.Equal(HostId, confirm.Value.OwnerSteamId);
		var manual = Assert.Single(confirm.Value.Intents);
		Assert.Equal(RemoteInventoryIntentKind.TransferLiquid, manual.Kind);
		Assert.Equal(12.375f, manual.Amount);
		Assert.Null(RemoteDragIntentCapture.FinishLiquidTransfer(42, 43, HostId, 0f));
		Assert.Null(RemoteDragIntentCapture.FinishLiquidTransfer(42, 43, HostId, float.NaN));
		Assert.Null(RemoteDragIntentCapture.FinishLiquidTransfer(42, 42, HostId, 1f));

		window.Open(42, HostId, GuestId, true, RemoteDragNoOp.None);
		Assert.False(window.BeginLiquidTransfer(42, 43, GuestId, quick: true));
		Assert.Single(window.Close().Refusals);
	}

	[Fact]
	public void Arbitration_ConflictOnReceiverReservesNeitherNewOperand()
	{
		var gate = new RemoteIntentArbitration();
		Assert.True(gate.TryAdmit(7, 43, 0, out _));
		Assert.False(gate.TryAdmit(9, 42, 1, out var holder, 43));
		Assert.Equal(7UL, holder);
		Assert.Equal(1, gate.Count);
		Assert.True(gate.TryAdmit(8, 42, 2, out _));
		Assert.True(gate.TryAdmit(9, 42, RemoteIntentArbitration.LeaseMs + 2, out _, 43));
		Assert.False(gate.TryAdmit(7, 43, RemoteIntentArbitration.LeaseMs + 3, out _));
	}

	[Theory]
	[InlineData(true, true)]
	[InlineData(false, true)]
	[InlineData(true, false)]
	[InlineData(false, false)]
	public void SameBag_OwnerRegistersBeforeFirstUse_OneBatchUpdatesBothRowsAndTheSavedBag(bool hostOwns, bool quick)
	{
		var (host, guest, _) = CreateSession();
		var owner = hostOwns ? host : guest;
		var viewer = hostOwns ? guest : host;
		var characters = host.Services.GetRequiredService<ICharacterDataControl>();
		var bag = Item(41, "backpack", -4);
		var from = WaterBottle(42, 400f, 0.8f);
		from.Label = "source";
		from.ColorSwatch = 4;
		var to = WaterBottle(43, 200f, 0.4f);
		to.Favourited = true;
		bag.Contents = [from, to];
		characters.SaveHostCharacterData(hostOwns ? Snapshot(HostId, true, bag) : Snapshot(HostId, true));
		characters.SaveCharacterData(GuestId, hostOwns ? Snapshot(GuestId, true) : Snapshot(GuestId, true, bag));
		var kernel = Kernel(host);
		var deliveries = new List<RemoteInventoryIntentMsg>();
		Interaction(owner).RemoteInventoryIntentReceived += deliveries.Add;
		var request = Request(owner.SteamId, quick);
		Interaction(viewer).SendRemoteInventoryIntent(request);
		var query = Assert.Single(deliveries);
		Assert.NotEqual(0UL, query.LiquidQueryId);
		Assert.Null(query.BeforePour);
		Assert.Empty(query.SourceLiquids);
		Assert.Empty(query.TargetLiquids);
		Assert.Null(kernel.FindItem(42));
		Assert.Null(kernel.FindItem(43));
		foreach (var id in new[] { 42UL, 43UL })
		{
			Assert.Equal(id, CarriedInventoryReporter.RegisterForUse(id, [bag], owner.Session, owner.Services.GetRequiredService<IItemControl>(), Kernel(owner)));
		}

		var commits = new List<CommittedBatch>();
		kernel.BatchCommitted += commits.Add;
		// Auto-fill and continuous drain may have changed the real bottles since the last snapshot.
		query.SourceLiquids = [Stack("water", 150f), Stack("juice", 50f)];
		query.TargetLiquids = [Stack("water", 400f)];
		Interaction(owner).SendRemoteInventoryIntent(query);
		Interaction(host).HandleRemoteInventoryIntentRequest(owner.SteamId, query);
		var batch = Assert.Single(commits);
		Assert.Equal(query.LiquidQueryId, batch.OperationId.Value);
		Assert.Collection(batch.Events,
			e => Assert.Equal(42UL, Assert.IsType<ItemDataUpdatedEvent>(e).Identity.InstanceId),
			e => Assert.Equal(43UL, Assert.IsType<ItemDataUpdatedEvent>(e).Identity.InstanceId));
		Assert.Equal(2, deliveries.Count);
		var result = deliveries[1];
		Assert.NotNull(result.BeforePour);
		Assert.Equal(150f, result.BeforePour.Value.Source[0].Amount);
		var moved = quick ? 100f : 25.5f;
		Assert.Equal(200f - moved, result.SourceLiquids.Sum(s => s.Amount));
		Assert.Equal(400f + moved, result.TargetLiquids.Sum(s => s.Amount));
		foreach (var peer in new[] { host, guest })
		{
			var source = Kernel(peer).FindItem(42)!.Value;
			var target = Kernel(peer).FindItem(43)!.Value;
			Assert.Equal(ItemLocation.Contained(new ActorId(owner.SteamId), 41), source.Location);
			Assert.Equal(source.Location, target.Location);
			Assert.Equal("source", source.Data.Label);
			Assert.Equal(4, source.Data.ColorSwatch);
			Assert.True(target.Data.Favourited);
			Assert.Equal((200f - moved) / 500f, source.Data.Condition);
			Assert.Equal((400f + moved) / 500f, target.Data.Condition);
			Assert.Equal(new ItemLiquidStack("water", 400f + moved * 0.75f), target.Data.Liquids[0]);
			Assert.Equal(new ItemLiquidStack("juice", moved * 0.25f), target.Data.Liquids[1]);
		}

		var saved = hostOwns ? characters.GetHostCharacterData() : characters.GetSavedCharacter(GuestId);
		var updated = Assert.Single(saved!.Items);
		Assert.Equal(-4, updated.SlotIndex);
		Assert.Equal(200f - moved, updated.Contents[0].Liquids.Sum(s => s.Amount));
		Assert.Equal(400f + moved, updated.Contents[1].Liquids.Sum(s => s.Amount));
		if (!hostOwns)
		{
			var ledger = Assert.Single(host.Services.GetRequiredService<IItemControl>().GetTransferredItems(GuestId));
			Assert.Equal(41UL, ledger.Item.InstanceId);
			Assert.Equal(200f - moved, ledger.Item.Contents[0].Liquids.Sum(s => s.Amount));
			Assert.Equal(400f + moved, ledger.Item.Contents[1].Liquids.Sum(s => s.Amount));
		}
	}

	[Theory]
	[InlineData(RemoteInventoryIntentKind.CombineItems, 0f)]
	[InlineData(RemoteInventoryIntentKind.QuickTransferLiquid, 1f)]
	[InlineData(RemoteInventoryIntentKind.TransferLiquid, 0f)]
	[InlineData(RemoteInventoryIntentKind.TransferLiquid, float.NaN)]
	[InlineData(RemoteInventoryIntentKind.TransferLiquid, float.PositiveInfinity)]
	[InlineData(RemoteInventoryIntentKind.TransferLiquid, -1f)]
	public void InvalidGesture_StopsBeforeOwnerQuery(RemoteInventoryIntentKind kind, float amount)
	{
		var (host, guest, _) = CreateSession();
		Seed(host);
		var deliveries = new List<RemoteInventoryIntentMsg>();
		Interaction(host).RemoteInventoryIntentReceived += deliveries.Add;
		var request = Request(HostId);
		request.Kind = kind;
		request.Amount = amount;
		Interaction(guest).SendRemoteInventoryIntent(request);
		Assert.Empty(deliveries);
	}

	[Theory]
	[InlineData("unregistered")]
	[InlineData("stale-source")]
	[InlineData("stale-target")]
	[InlineData("expired")]
	[InlineData("wrong-owner")]
	[InlineData("wrong-quantity")]
	[InlineData("full")]
	[InlineData("empty")]
	[InlineData("invalid")]
	[InlineData("unknown-liquid")]
	public void RefusedAnswer_NeitherItemChanges_TheOwnerNeverGetsAPour(string refusal)
	{
		var (host, guest, _) = CreateSession();
		Seed(host, refusal != "unregistered");
		var kernel = Kernel(host);
		var deliveries = new List<RemoteInventoryIntentMsg>();
		Interaction(host).RemoteInventoryIntentReceived += deliveries.Add;
		Interaction(guest).SendRemoteInventoryIntent(Request(HostId));
		var query = Assert.Single(deliveries);
		query.SourceLiquids = [Stack("water", 300f)];
		query.TargetLiquids = [Stack("water", 100f)];
		var sender = HostId;
		switch (refusal)
		{
			case "stale-source":
				Assert.True(kernel.TryUpdateState(HostId, 42, WaterBottle(42, 50f, 0.1f), out _, out _));
				break;
			case "stale-target":
				Assert.True(kernel.TryUpdateState(HostId, 43, WaterBottle(43, 50f, 0.1f), out _, out _));
				break;
			case "expired":
				host.Clock.Advance(RemoteIntentArbitration.LeaseMs);
				break;
			case "wrong-owner":
				sender = GuestId;
				break;
			case "wrong-quantity":
				query.Amount += 1f;
				break;
			case "full":
				query.TargetLiquids[0].Amount = 500f;
				break;
			case "empty":
				query.SourceLiquids.Clear();
				break;
			case "invalid":
				query.SourceLiquids[0].Amount = float.NaN;
				break;
			case "unknown-liquid":
				query.SourceLiquids[0].LiquidId = "unregistered";
				break;
		}

		var revision = kernel.CurrentGlobalRevision;
		Interaction(host).HandleRemoteInventoryIntentRequest(sender, query);
		Assert.Equal(revision, kernel.CurrentGlobalRevision);
		Assert.Single(deliveries);
		var snapshot = host.Services.GetRequiredService<ICharacterDataControl>().GetHostCharacterData()!;
		Assert.Equal(300f, Assert.Single(snapshot.Items[0].Liquids).Amount);
		Assert.Equal(100f, Assert.Single(snapshot.Items[1].Liquids).Amount);
	}

	[Fact]
	public void ForeignReceiverOrViewerSuppliedContents_NeverReachOwner()
	{
		var (host, guest, _) = CreateSession();
		Seed(host, registerReceiver: false);
		var deliveries = new List<RemoteInventoryIntentMsg>();
		Interaction(host).RemoteInventoryIntentReceived += deliveries.Add;
		var request = Request(HostId);
		request.SourceLiquids = [Stack("water", 200f)];
		Interaction(guest).SendRemoteInventoryIntent(request);
		Assert.True(Kernel(host).TrySpawnCarried(GuestId, 43, "waterbottle", WaterBottle(43), out _, out _));
		Interaction(guest).SendRemoteInventoryIntent(Request(HostId));
		Assert.Empty(deliveries);
	}

	[Fact]
	public void TransferredBag_UsesCurrentHolderAndRefusesWhenTheBagLeavesBeforeTheAnswer()
	{
		var (host, guest, _) = CreateSession();
		var bag = Item(41, "backpack", -4);
		bag.Contents = [WaterBottle(42, 300f, 0.6f), WaterBottle(43, 100f, 0.2f)];
		var kernel = Kernel(host);
		Assert.True(kernel.TrySpawnCarried(GuestId, 41, bag.ItemId, bag, out _, out _));
		foreach (var bottle in bag.Contents)
		{
			Assert.True(kernel.TrySpawn(GuestId, new ItemIdentity(bottle.InstanceId, bottle.ItemId),
				ItemLocation.Contained(new ActorId(GuestId), 41), bottle, out _, out _));
		}

		Assert.True(kernel.TryTransfer(GuestId, 41, new ActorId(HostId), bag, out _, out _));
		host.Services.GetRequiredService<ICharacterDataControl>().SaveHostCharacterData(Snapshot(HostId, true, bag));
		var deliveries = new List<RemoteInventoryIntentMsg>();
		Interaction(host).RemoteInventoryIntentReceived += deliveries.Add;
		Interaction(guest).SendRemoteInventoryIntent(Request(HostId));
		var query = Assert.Single(deliveries);
		Assert.True(kernel.TryTransfer(HostId, 41, new ActorId(GuestId), bag, out _, out _));
		var revision = kernel.CurrentGlobalRevision;
		query.SourceLiquids = bag.Contents[0].Liquids;
		query.TargetLiquids = bag.Contents[1].Liquids;
		Interaction(host).SendRemoteInventoryIntent(query);
		Assert.Single(deliveries);
		Assert.Equal(revision, kernel.CurrentGlobalRevision);
	}

	[Fact]
	public void ManualSelection_ClampsToLiveSpace_RemovesOnlyNativeSubHalfMlRemnants()
	{
		var answer = Request(HostId);
		answer.SourceLiquids = [Stack("water", 10.25f)];
		answer.TargetLiquids = [Stack("water", 490f)];
		Assert.True(RemoteLiquidTransferPlan.TryBuild(answer, 500f, 500f, ItemData.Empty, ItemData.Empty, out var from, out var to));
		Assert.Empty(from.Liquids);
		Assert.Equal(500f, Assert.Single(to.Liquids).Amount);
		Assert.Equal(10.25f, answer.SourceLiquids[0].Amount);
		Assert.Equal(490f, answer.TargetLiquids[0].Amount);
	}

	private static void Seed(TestNode host, bool registerReceiver = true)
	{
		var from = WaterBottle(42, 300f, 0.6f);
		var to = WaterBottle(43, 100f, 0.2f);
		to.SlotIndex = 1;
		host.Services.GetRequiredService<ICharacterDataControl>().SaveHostCharacterData(Snapshot(HostId, true, from, to));
		Assert.True(Kernel(host).TrySpawnCarried(HostId, 42, from.ItemId, from, out _, out _));
		if (registerReceiver)
		{
			Assert.True(Kernel(host).TrySpawnCarried(HostId, 43, to.ItemId, to, out _, out _));
		}
	}

	private static IPlayerInteractionControl Interaction(TestNode node) => node.Services.GetRequiredService<IPlayerInteractionControl>();
	private static ItemKernelAuthority Kernel(TestNode node) => node.Services.GetRequiredService<ItemKernelAuthority>();
	private static LiquidStackMsg Stack(string id, float amount) => new() { LiquidId = id, Amount = amount };

	private static RemoteInventoryIntentMsg Request(ulong owner, bool quick = false) => new()
	{
		OwnerSteamId = owner,
		Kind = quick ? RemoteInventoryIntentKind.QuickTransferLiquid : RemoteInventoryIntentKind.TransferLiquid,
		ItemInstanceId = 42,
		TargetItemInstanceId = 43,
		Amount = quick ? 0f : 25.5f,
	};
}
