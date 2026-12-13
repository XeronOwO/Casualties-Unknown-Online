using System.Collections.Generic;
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
public class CrossPlayerBatteryTests
{
	[Theory]
	[InlineData(true, true)]
	[InlineData(true, false)]
	[InlineData(false, true)]
	[InlineData(false, false)]
	public void LoadBattery_BothOwnersConfirmBeforeOneConsumptionAndOneLocalResultEach(bool hostHoldsCell, bool dragOwnCell)
	{
		var (host, guest, _) = CreateSession();
		var source = hostHoldsCell ? host : guest;
		var target = hostHoldsCell ? guest : host;
		var kernel = Kernel(host);
		var characters = Seed(host, source, "smallbattery", installed: false);
		var from = Listen(source);
		var to = Listen(target);
		var batches = new List<CommittedBatch>();
		kernel.BatchCommitted += batches.Add;

		Assert.True(Interaction(dragOwnCell ? source : target).SendRemoteInventoryIntent(Request(source, target)));
		var cell = Assert.Single(from);
		var device = Assert.Single(to);
		Assert.NotEqual(0UL, cell.PairQueryId);
		Assert.Equal(cell.PairQueryId, device.PairQueryId);
		Assert.Null(cell.PairResult);
		Assert.Null(device.PairResult);
		Assert.False(cell.PairReady);
		Assert.False(device.PairReady);
		// The owner has used and starred the cell since the last inventory report.
		cell.Condition = 0.375f;
		cell.SourceFavourited = true;
		cell.PairReady = true;
		device.PairReady = true;
		Assert.True(Interaction(host).SendRemoteInventoryIntent(hostHoldsCell ? cell : device));
		Assert.True(Interaction(host).IsInventoryItemReserved(hostHoldsCell ? 42UL : 43UL));
		Assert.False(Interaction(host).IsInventoryItemReserved(hostHoldsCell ? 43UL : 42UL));
		Assert.False(Interaction(host).IsInventoryItemReserved(44));
		Assert.Empty(batches);
		Assert.Single(from);
		Assert.Single(to);
		Assert.True(Interaction(guest).SendRemoteInventoryIntent(hostHoldsCell ? device : cell));
		Assert.False(Interaction(source).IsInventoryItemReserved(42));
		Assert.False(Interaction(target).IsInventoryItemReserved(43));
		Interaction(host).HandleRemoteInventoryIntentRequest(source.SteamId, cell);
		Interaction(host).HandleRemoteInventoryIntentRequest(target.SteamId, device);

		var batch = Assert.Single(batches);
		Assert.Equal(cell.PairQueryId, batch.OperationId.Value);
		Assert.Collection(batch.Events,
			e =>
			{
				var consumed = Assert.IsType<ItemDestroyedEvent>(e);
				Assert.Equal(42UL, consumed.Identity.InstanceId);
				Assert.Equal(TerminalKind.Consumed, consumed.Kind);
			},
			e => Assert.Equal(43UL, Assert.IsType<ItemDataUpdatedEvent>(e).Identity.InstanceId));
		Assert.Equal(2, from.Count);
		Assert.Equal(2, to.Count);
		Assert.Equal(cell.PairQueryId, from[1].PairQueryId);
		Assert.Equal(cell.PairQueryId, to[1].PairQueryId);
		Assert.Equal(42UL, Assert.IsType<CharacterItemMsg>(from[1].PairResult).InstanceId);
		AssertLoaded(Assert.IsType<CharacterItemMsg>(to[1].PairResult));
		foreach (var peer in new[] { host, guest })
		{
			Assert.Equal(ItemLocation.Terminal(), Kernel(peer).FindItem(42)!.Value.Location);
			var row = Kernel(peer).FindItem(43)!.Value;
			Assert.Equal(ItemLocation.Carried(new ActorId(target.SteamId)), row.Location);
			AssertLoaded(ItemKernelCodec.ToCharacterItem(row));
		}

		var savedHost = characters.GetHostCharacterData()!;
		var savedGuest = characters.GetSavedCharacter(GuestId)!;
		Assert.Empty((hostHoldsCell ? savedHost : savedGuest).Items);
		AssertLoaded(Assert.Single((hostHoldsCell ? savedGuest : savedHost).Items));
	}

	[Theory]
	[InlineData("stale-source")]
	[InlineData("stale-device")]
	[InlineData("installed")]
	[InlineData("declined")]
	public void LoadBattery_AConflictOrRefusalLeavesBothOwnersUntouched(string conflict)
	{
		var (host, guest, _) = CreateSession();
		var kernel = Kernel(host);
		var characters = Seed(host, guest, "smallbattery", installed: conflict == "installed");
		var from = Listen(guest);
		var to = Listen(host);
		Assert.True(Interaction(guest).SendRemoteInventoryIntent(Request(guest, host)));
		var cell = Assert.Single(from);
		var device = Assert.Single(to);
		cell.PairReady = true;
		cell.Condition = 0.5f;
		Assert.True(Interaction(guest).SendRemoteInventoryIntent(cell));
		Assert.True(Interaction(guest).IsInventoryItemReserved(42));
		// A competing gesture cannot replace the outstanding confirmation.
		Assert.False(Interaction(host).SendRemoteInventoryIntent(Request(guest, host)));
		if (conflict == "stale-source")
		{
			Assert.True(kernel.TryUpdateState(GuestId, 42, Item(42, "smallbattery"), out _, out _));
		}
		else if (conflict == "stale-device")
		{
			Assert.True(kernel.TryUpdateState(HostId, 43, Item(43, "flashlight"), out _, out _));
		}

		var before = kernel.CurrentGlobalRevision;
		device.PairReady = conflict != "declined";
		Assert.True(Interaction(host).SendRemoteInventoryIntent(device));
		Assert.False(Interaction(guest).IsInventoryItemReserved(42));
		Assert.False(Interaction(host).IsInventoryItemReserved(43));
		Assert.Equal(before, kernel.CurrentGlobalRevision);
		Assert.Single(from);
		Assert.Single(to);
		Assert.Equal(ItemLocation.Carried(new ActorId(GuestId)), kernel.FindItem(42)!.Value.Location);
		Assert.Equal(42UL, Assert.Single(characters.GetSavedCharacter(GuestId)!.Items).InstanceId);
		Assert.Equal(43UL, Assert.Single(characters.GetHostCharacterData()!.Items).InstanceId);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void ConfirmedCell_WaitsForTheHostVerdictEvenWhenTheLocalTimerElapses(bool commit)
	{
		var (host, guest, network) = TestNode.CreatePairWithNetwork(HostId, GuestId, LobbyId);
		MarkInWorld(host);
		MarkInWorld(guest);
		Seed(host, guest, "smallbattery", installed: false);
		var from = Listen(guest);
		var to = Listen(host);
		Assert.True(Interaction(guest).SendRemoteInventoryIntent(Request(guest, host)));
		var cell = Assert.Single(from);
		cell.PairReady = true;
		cell.Condition = 0.25f;
		Assert.True(Interaction(guest).SendRemoteInventoryIntent(cell));
		const long delay = RemotePlacementService.AnswerTimeoutMs + 2;
		network.SetFaults(HostId, GuestId, new LinkFaults { DelayMs = delay });
		if (commit)
		{
			var device = Assert.Single(to);
			device.PairReady = true;
			Assert.True(Interaction(host).SendRemoteInventoryIntent(device));
			Assert.Equal(ItemLocationKind.Terminal, Kernel(host).FindItem(42)!.Value.Location.Kind);
		}
		else
		{
			network.Advance(RemoteIntentArbitration.LeaseMs);
			Interaction(host).Update();
			Assert.Equal(ItemLocationKind.Carried, Kernel(host).FindItem(42)!.Value.Location.Kind);
		}
		network.Advance(delay - 1);
		Interaction(guest).Update();
		Assert.True(Interaction(guest).IsInventoryItemReserved(42));
		Assert.Single(from);
		network.Advance(1);
		Assert.False(Interaction(guest).IsInventoryItemReserved(42));
		Assert.Equal(commit ? 2 : 1, from.Count);
		if (commit)
		{
			Assert.Equal(42UL, from[1].PairResult!.InstanceId);
		}
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void UnloadBattery_OnlyTheDeviceOwnerReceivesTheNativeOperation(bool hostHoldsTool)
	{
		var (host, guest, _) = CreateSession();
		var source = hostHoldsTool ? host : guest;
		var target = hostHoldsTool ? guest : host;
		Seed(host, source, "wrench", installed: true);
		var from = Listen(source);
		var to = Listen(target);
		var before = Kernel(host).CurrentGlobalRevision;
		Assert.True(Interaction(guest).SendRemoteInventoryIntent(Request(source, target, RemoteInventoryIntentKind.UnloadBattery)));
		Assert.Empty(from);
		var action = Assert.Single(to);
		Assert.Equal(RemoteInventoryIntentKind.UnloadBattery, action.Kind);
		Assert.Equal(target.SteamId, action.OwnerSteamId);
		Assert.Equal(43UL, action.ItemInstanceId);
		Assert.Equal(0UL, action.TargetItemInstanceId);
		Assert.Equal(0UL, action.TargetBodySteamId);
		Assert.Equal(0UL, action.PairQueryId);
		Assert.Null(action.PairResult);
		Assert.Equal(before, Kernel(host).CurrentGlobalRevision);
	}

	[Theory]
	[InlineData(RemoteInventoryIntentKind.UnloadBattery, "bandage")]
	[InlineData(RemoteInventoryIntentKind.UnloadBattery, "mediumbattery")]
	[InlineData(RemoteInventoryIntentKind.LoadBattery, "wrench")]
	[InlineData(RemoteInventoryIntentKind.LoadBattery, "largebattery")]
	public void InvalidToolOrCell_StopsBeforeEitherOwnerIsAsked(RemoteInventoryIntentKind kind, string id)
	{
		var (host, guest, _) = CreateSession();
		Seed(host, host, id, installed: kind == RemoteInventoryIntentKind.UnloadBattery);
		var from = Listen(host);
		var to = Listen(guest);
		var before = Kernel(host).CurrentGlobalRevision;
		Assert.False(Interaction(host).SendRemoteInventoryIntent(Request(host, guest, kind)));
		Assert.Empty(from);
		Assert.Empty(to);
		Assert.Equal(before, Kernel(host).CurrentGlobalRevision);
	}

	private static ICharacterDataControl Seed(TestNode host, TestNode source, string sourceId, bool installed)
	{
		var characters = host.Services.GetRequiredService<ICharacterDataControl>();
		var toolOrCell = Item(42, sourceId);
		toolOrCell.Favourited = false;
		var device = Item(43, "flashlight", 2);
		device.Label = "lamp";
		device.ColorSwatch = 4;
		device.Condition = 0f;
		device.Favourited = false;
		device.Components = [new ComponentStateMsg
		{
			TypeName = "BatteryItem",
			Fields = [new ComponentFieldMsg { Name = "batteryType", Kind = SaveableFieldKind.String, StringValue = installed ? "mediumbattery" : "" }],
		}];
		characters.SaveHostCharacterData(Snapshot(HostId, true, source == host ? toolOrCell : device));
		characters.SaveCharacterData(GuestId, Snapshot(GuestId, true, source == host ? device : toolOrCell));
		Assert.True(Kernel(host).TrySpawnCarried(source.SteamId, 42, sourceId, toolOrCell, out _, out _));
		Assert.True(Kernel(host).TrySpawnCarried(source == host ? GuestId : HostId, 43, device.ItemId, device, out _, out _));
		return characters;
	}

	private static void AssertLoaded(CharacterItemMsg device)
	{
		Assert.Equal(43UL, device.InstanceId);
		Assert.Equal(0.375f, device.Condition);
		Assert.Equal("lamp", device.Label);
		Assert.Equal(4, device.ColorSwatch);
		Assert.Equal(2, device.SlotIndex);
		Assert.False(device.Favourited);
		var battery = Assert.Single(device.Components, c => c.TypeName == "BatteryItem");
		Assert.Equal("smallbattery", Assert.Single(battery.Fields, f => f.Name == "batteryType").StringValue);
		Assert.Equal(50f, Assert.Single(battery.Fields, f => f.Name == "maxCharge").FloatValue);
		Assert.True(Assert.Single(battery.Fields, f => f.Name == "batteryWasFavourited").BoolValue);
	}

	private static List<RemoteInventoryIntentMsg> Listen(TestNode node)
	{
		var deliveries = new List<RemoteInventoryIntentMsg>();
		Interaction(node).RemoteInventoryIntentReceived += deliveries.Add;
		return deliveries;
	}

	private static IPlayerInteractionControl Interaction(TestNode node) => node.Services.GetRequiredService<IPlayerInteractionControl>();
	private static ItemKernelAuthority Kernel(TestNode node) => node.Services.GetRequiredService<ItemKernelAuthority>();

	private static RemoteInventoryIntentMsg Request(TestNode source, TestNode target,
		RemoteInventoryIntentKind kind = RemoteInventoryIntentKind.LoadBattery) => new()
		{
			Kind = kind,
			OwnerSteamId = source.SteamId,
			TargetBodySteamId = target.SteamId,
			ItemInstanceId = 42,
			TargetItemInstanceId = 43,
		};
}
