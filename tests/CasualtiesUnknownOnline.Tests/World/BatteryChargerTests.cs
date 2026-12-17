using System;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Runtime.Time;
using CasualtiesUnknownOnline.Tests.Fakes;
using CasualtiesUnknownOnline.Tests.Session;
using Microsoft.Extensions.DependencyInjection;
using ProtoBuf;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

public class BatteryChargerTests
{
	private const ulong Host = 1001;
	private const ulong Guest = 2001;
	private static readonly BatterySocket Left = new(5.25f, 7.5f, 0);
	private static readonly BatterySocket Right = Left with { Slot = 1 };

	private static (BatteryChargerAuthority Charger, ItemKernelAuthority Kernel) Create(ulong firstId = 100)
	{
		var (_, host, _) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(9001);
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		var charger = new BatteryChargerAuthority(host.Session, kernel, host.Services.GetRequiredService<ITimeSource>(), () => firstId++);
		Assert.True(kernel.TrySpawnCarried(Guest, 11, "smallbattery", new() { Condition = 0.1f }, out _, out _));
		Assert.True(kernel.TrySpawnCarried(Host, 12, "smallbattery", new() { Condition = 0.2f }, out _, out _));
		Assert.True(kernel.TrySpawnCarried(Guest, 13, "smallbattery", new(), out _, out _));
		return (charger, kernel);
	}

	private static EntityEventMsg Request(ulong battery) => new()
	{
		Kind = EntityEventKind.BatteryInserted,
		Position = new NetVector2Msg(Left.X, Left.Y),
		ExactPlacement = true,
		Generation = new WorldGenerationMsg { RunEpoch = 1, LayerIndex = 2 },
		BatteryItemId = battery,
		BatteryRevision = 1,
	};

	private static bool Insert(BatteryChargerAuthority charger, ulong sender, EntityEventMsg request) =>
		charger.TryInsert(sender, request, new NetVector2(5f, 7f), new NetVector2(5.5f, 7f), id => id == "smallbattery");

	[Fact]
	public void GuestFirstRegistration_ReachesTheHostBeforeTheSameClickDeposit()
	{
		using var world = ItemSimWorld.Create();
		var kernel = world.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var host = new BatteryChargerAuthority(world.Host.Session, kernel, world.Host.Clock, () => 100);
		var guestKernel = world.G1.Services.GetRequiredService<ItemKernelAuthority>();
		var guest = new BatteryChargerAuthority(world.G1.Session, guestKernel, world.G1.Clock, () => 0);
		Assert.Equal(0ul, host.RegisteredRevision(11));
		Assert.False(Insert(host, Guest, Request(11)));
		world.Host.Services.GetRequiredService<IWorldControl>().EntityEventReceived += (sender, msg) => Insert(host, sender, msg);
		var carried = new CharacterItemMsg { InstanceId = 11, ItemId = "smallbattery", SlotIndex = 0 };
		var id = CarriedInventoryReporter.RegisterForUse(11, [carried], world.G1.Session, world.G1.Services.GetRequiredService<IItemControl>(), guestKernel);
		var request = Request(id);
		request.BatteryRevision = guest.RegisteredRevision(11);
		Assert.Equal(1ul, request.BatteryRevision);
		Assert.True(world.G1.Services.GetRequiredService<IWorldControl>().SendEntityEvent(request));
		world.Driver.TickUntil(() => kernel.FindItem(11)?.Location.Socket == Left, maxMs: 1000);
		Assert.Equal(0ul, host.RegisteredRevision(11));
		Assert.Equal("mp3player", kernel.FindItem(100)!.Value.Identity.DefinitionId);
	}

	[Fact]
	public void SameFramePickupAndInsertionUseOnlyTheConfirmedPickupRevision()
	{
		using var world = ItemSimWorld.Create();
		var kernel = world.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var host = new BatteryChargerAuthority(world.Host.Session, kernel, world.Host.Clock, () => 100);
		var guestKernel = world.G1.Services.GetRequiredService<ItemKernelAuthority>();
		var guest = new BatteryChargerAuthority(world.G1.Session, guestKernel, world.G1.Clock, () => 0);
		var pending = world.G1.Services.GetRequiredService<GuestCommandReconciliation>();
		world.Driver.Network.SetFaults(Host, Guest, new LinkFaults { DelayMs = 100 });
		var battery = new CharacterItemMsg { InstanceId = 42, ItemId = "smallbattery", Condition = 0.1f };
		world.Spawn(world.G1, 42, battery);
		world.Pickup(world.G1, 42, battery);
		var operation = Assert.IsType<ulong>(pending.PendingPickupOperation(42));
		Assert.Null(guestKernel.FindItem(42));
		var request = Request(42);
		guest.WaitForPickup(operation, request);
		CommittedBatch? pickup = null;
		guestKernel.BatchApplied += batch =>
		{
			if (guest.Awaits(batch))
			{
				pickup = batch;
			}
		};
		world.Driver.TickUntil(() => pickup != null, maxMs: 2000);
		Assert.NotNull(pickup);
		Assert.Null(pending.PendingPickupOperation(42));
		Assert.False(Insert(host, Guest, request));
		var confirmed = guest.CompletePickup(pickup, 42, request.Generation);
		Assert.Same(request, confirmed);
		Assert.Equal(2ul, request.BatteryRevision);
		Assert.Null(guest.CompletePickup(pickup, 42, request.Generation));
		Assert.True(Insert(host, Guest, request));
		Assert.Equal(Left, kernel.FindItem(42)!.Value.Location.Socket);

		guest.WaitForPickup(operation, Request(42));
		Assert.Null(guest.CompletePickup(pickup, 43, request.Generation));
		Assert.False(guest.Awaits(pickup));
		guest.WaitForPickup(operation, Request(42));
		Assert.Null(guest.CompletePickup(pickup, 42, new WorldGenerationMsg { RunEpoch = 1, LayerIndex = 3 }));
		Assert.False(guest.Awaits(pickup));
	}

	[Fact]
	public void RepairCheckpointPreservesOnlyTheOutstandingPickupForThisLayer()
	{
		using var world = ItemSimWorld.Create();
		var node = world.G1;
		var kernel = node.Services.GetRequiredService<ItemKernelAuthority>();
		var pending = node.Services.GetRequiredService<GuestCommandReconciliation>();
		var charger = new BatteryChargerAuthority(node.Session, kernel, node.Clock, () => 0);
		var sync = new BatteryChargerSync(node.Services.GetRequiredService<IWorldControl>(), node.Session, kernel, charger, null!, null!, pending);
		var before = kernel.CreateCheckpoint();
		world.Driver.Network.SetFaults(Host, Guest, new LinkFaults { DelayMs = 100 });
		var battery = new CharacterItemMsg { InstanceId = 42, ItemId = "smallbattery" };
		world.Spawn(node, 42, battery);
		world.Pickup(node, 42, battery);
		var op = Assert.IsType<ulong>(pending.PendingPickupOperation(42));
		var pickup = new CommittedBatch(new OperationId(op), 2, new ActorId(Guest), AuthorityKind.HostOnly, before.RunEpoch, [], []);
		var request = Request(42);
		request.Generation = new WorldGenerationMsg { RunEpoch = before.RunEpoch.Value, LayerIndex = before.Run?.LayerIndex ?? 0 };
		sync.Bind();
		charger.WaitForPickup(op, request);
		Assert.True(kernel.Restore(before).Success);
		Assert.Equal(op, pending.PendingPickupOperation(42));
		Assert.True(charger.Awaits(pickup));

		request.Generation.LayerIndex++;
		Assert.True(kernel.Restore(before).Success);
		Assert.False(charger.Awaits(pickup));
		request.Generation.LayerIndex--;
		charger.WaitForPickup(op, request);
		pending.ResetSessionState();
		Assert.True(kernel.Restore(before).Success);
		Assert.False(charger.Awaits(pickup));
		sync.Unbind();
	}

	[Fact]
	public void HostFirstRegistration_OnlyTheSelectedHandItemIsAdded()
	{
		using var world = ItemSimWorld.Create();
		var kernel = world.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var charger = new BatteryChargerAuthority(world.Host.Session, kernel, world.Host.Clock, () => 100);
		var battery = new CharacterItemMsg { InstanceId = 11, ItemId = "smallbattery", SlotIndex = 0, Condition = 0.3f };
		var other = new CharacterItemMsg { InstanceId = 12, ItemId = "bandage", SlotIndex = 1 };
		var id = CarriedInventoryReporter.RegisterForUse(11, [battery, other], world.Host.Session, world.Items, kernel);
		Assert.Equal(11ul, id);
		Assert.Equal(1ul, charger.RegisteredRevision(id));
		Assert.True(Insert(charger, Host, Request(id)));
		Assert.Equal(Left, kernel.FindItem(id)!.Value.Location.Socket);
		Assert.Equal(0.3f, kernel.FindItem(id)!.Value.Data.Condition);
		Assert.Null(kernel.FindItem(12));
	}

	[Fact]
	public void GuestThenHost_CommitOneGiftAndTwoDistinctSlots_ThirdKeepsItsBattery()
	{
		var (charger, kernel) = Create();
		CommittedBatch? committed = null;
		kernel.BatchCommitted += batch => committed = batch;
		var request = Serializer.DeepClone(Request(11));
		Assert.True(Insert(charger, Guest, request));
		var first = KernelWireMapper.FromWireBatch(Serializer.DeepClone(KernelWireMapper.ToWireBatch(committed!)), new RunEpoch(1));
		Assert.Equal(Guest, first.Actor.Value);
		Assert.Collection(first.Events,
			e => Assert.Equal(Left, Assert.IsType<ItemRelocatedEvent>(e).NewLocation.Socket),
			e => Assert.Equal(EntityPosition.FromPlacement(Left.X, Left.Y), Assert.IsType<TrapConsumedEvent>(e).Position),
			e => Assert.Equal(new ItemIdentity(100, "mp3player"), Assert.IsType<ItemSpawnedEvent>(e).Identity));
		Assert.False(Insert(charger, Guest, request));
		Assert.True(Insert(charger, Host, Request(12)));
		Assert.Equal(Right, Assert.IsType<ItemRelocatedEvent>(Assert.Single(committed!.Events)).NewLocation.Socket);
		var revision = kernel.CurrentGlobalRevision;
		Assert.False(Insert(charger, Guest, Request(13)));
		Assert.Equal(revision, kernel.CurrentGlobalRevision);
		Assert.Equal(ItemLocation.Carried(new ActorId(Guest)), kernel.FindItem(13)!.Value.Location);
		Assert.Single(kernel.QueryWorldEntities()!.Consumptions);
	}

	[Fact]
	public void GiftAllocationConflictDoesNotClaimTheSlotOrConsumeTheFirstGift()
	{
		var (charger, kernel) = Create(firstId: 13);
		var revision = kernel.CurrentGlobalRevision;
		Assert.False(Insert(charger, Guest, Request(11)));
		Assert.Equal(revision, kernel.CurrentGlobalRevision);
		Assert.Equal(ItemLocation.Carried(new ActorId(Guest)), kernel.FindItem(11)!.Value.Location);
		Assert.True(Insert(charger, Host, Request(12)));
		Assert.Equal(Left, kernel.FindItem(12)!.Value.Location.Socket);
		Assert.Equal("mp3player", kernel.FindItem(14)!.Value.Identity.DefinitionId);
	}

	[Fact]
	public void InvalidOrDuplicateSocketInCheckpointDoesNotReplaceTheLiveWorld()
	{
		var (charger, kernel) = Create();
		Assert.True(Insert(charger, Guest, Request(11)));
		var saved = kernel.CreateCheckpoint();
		var left = kernel.FindItem(11)!.Value;
		var duplicate = kernel.FindItem(12)!.Value with { Location = left.Location };
		Assert.False(kernel.Restore(saved with { Items = [left, duplicate] }).Success);
		Assert.False(kernel.Restore(saved with { Items = [left with { Location = left.Location with { Y = float.NaN } }] }).Success);
		Assert.Equal(Left, kernel.FindItem(11)!.Value.Location.Socket);
		Assert.Equal(ItemLocation.Carried(new ActorId(Host)), kernel.FindItem(12)!.Value.Location);
		Assert.Equal(0ul, kernel.RestoreSequence);
	}

	[Fact]
	public void LateStationReadsTheExactGiftClaimEvenWithEmptySockets()
	{
		var (charger, kernel) = Create();
		Assert.False(charger.GiftClaimed(Left.X, Left.Y));
		Assert.True(Insert(charger, Guest, Request(11)));
		Assert.True(kernel.TryPickup(Guest, 11, new ActorId(Guest), out _, out _));
		var (restored, other) = Create();
		Assert.True(other.Restore(kernel.CreateCheckpoint()).Success);
		Assert.True(restored.GiftClaimed(Left.X, Left.Y));
		Assert.False(restored.GiftClaimed(Left.X + 0.25f, Left.Y));
		Assert.True(Insert(restored, Guest, Request(13)));
		Assert.Single(other.QueryItems().Values, row => row.Identity.DefinitionId == "mp3player");
		Assert.True(other.TryResetWorldEntities(Host, out _, out _));
		Assert.False(restored.GiftClaimed(Left.X, Left.Y));
	}

	[Fact]
	public void DelayedBagAndDropReportsCannotDetachTheBatteryBeforePickup()
	{
		var (charger, kernel) = Create();
		Assert.True(Insert(charger, Guest, Request(11)));
		var charged = kernel.FindItem(11);
		var bag = new CharacterItemMsg
		{
			InstanceId = 14,
			ItemId = "trashbag",
			Contents = [new CharacterItemMsg { InstanceId = 11, ItemId = "smallbattery" }],
		};
		Assert.False(kernel.TrySyncContainerFacts(Guest, bag, out _, out var refused));
		Assert.Equal(RejectionReason.Conflict, refused!.Reason);
		Assert.Null(kernel.FindItem(14));
		Assert.False(kernel.TryDrop(Guest, 11, ItemLocation.World(6, 7), null, out _, out var drop));
		Assert.Equal(RejectionReason.Conflict, drop!.Reason);
		Assert.Equal(charged, kernel.FindItem(11));

		Assert.True(kernel.TryPickup(Guest, 11, new ActorId(Guest), out _, out _));
		Assert.True(kernel.TrySyncContainerFacts(Guest, bag, out _, out _));
		Assert.Equal(ItemLocation.Contained(new ActorId(Guest), 14), kernel.FindItem(11)!.Value.Location);
	}

	[Fact]
	public void LateInventoryAndReconnectCannotReclaimAChargingBatteryEvenInsideABag()
	{
		var (charger, kernel) = Create();
		Assert.True(Insert(charger, Guest, Request(11)));
		var cell = new CharacterItemMsg { InstanceId = 11, ItemId = "smallbattery", SlotIndex = 0 };
		var bag = new CharacterItemMsg { ItemId = "trashbag", Contents = [cell] };
		var inventory = new CharacterDataMsg { Items = [bag] };
		CharacterInventoryFilter.RemoveRetired(inventory.Items, kernel.FindItem);
		Assert.Empty(Assert.Single(inventory.Items).Contents);

		inventory.Items.Add(cell);
		CharacterInventoryFilter.RemoveRetired(inventory.Items, kernel.FindItem, Guest);
		Assert.Same(bag, Assert.Single(inventory.Items));
		Assert.True(kernel.TryPickup(Guest, 11, new ActorId(Guest), out _, out _));
		inventory.Items.Add(cell);
		CharacterInventoryFilter.RemoveRetired(inventory.Items, kernel.FindItem, Guest);
		Assert.Contains(cell, inventory.Items);
	}

	[Fact]
	public void PickupFreesOnlyItsOwnSocket_ChargeAndLoneSecondBatterySurviveRestore()
	{
		var (charger, kernel) = Create();
		Assert.True(Insert(charger, Guest, Request(11)));
		Assert.True(Insert(charger, Host, Request(12)));
		Assert.False(charger.RecordCharge(12, Left, 0.5f));
		Assert.False(charger.RecordCharge(12, Right, float.NaN));
		Assert.False(charger.RecordCharge(12, Right, 0.201f));
		Assert.True(charger.RecordCharge(12, Right, 0.51234f));
		Assert.True(kernel.TryPickup(Guest, 11, new ActorId(Guest), out _, out _));
		Assert.False(charger.RecordCharge(11, Left, 0.9f));
		Assert.False(Insert(charger, Guest, Request(11)));

		var checkpoint = kernel.CreateCheckpoint();
		var bytes = SaveArchiveJson.Serialize(KernelWireMapper.ToWireItem(kernel.FindItem(12)!.Value));
		var row = KernelWireMapper.FromWireItem(SaveArchiveJson.Deserialize<WireItem>(bytes)!);
		Assert.Equal(Right, row.Location.Socket);
		Assert.Equal(0.51234f, row.Data.Condition);
		var (restored, other) = Create();
		Assert.True(other.Restore(checkpoint).Success);
		var gift = other.FindItem(100)!.Value;
		Assert.Equal(ItemLocation.World(Left.X, Left.Y), gift.Location);
		var battery = Assert.Single(gift.Data.Components);
		Assert.Equal("BatteryItem", battery.TypeName);
		Assert.Contains(battery.Fields, f => f.Name == "batteryType" && f.StringValue == "");
		Assert.Null(other.FindItem(11)!.Value.Location.Socket);
		Assert.Equal(Right, other.FindItem(12)!.Value.Location.Socket);
		Assert.True(Insert(restored, Guest, Request(13)));
		Assert.Single(other.QueryItems().Values, row => row.Identity.DefinitionId == "mp3player");
		Assert.Equal(Left, other.FindItem(13)!.Value.Location.Socket);
		Assert.Single(other.QueryWorldEntities()!.Consumptions);
		Assert.True(other.TryResetWorldItems(Host, out _, out _));
		Assert.Null(other.FindItem(13));
		Assert.Null(other.FindItem(12));
	}

	[Fact]
	public void ForgedRequestsCannotSpendAnotherPlayersItemOrSelectASlot()
	{
		var (charger, kernel) = Create();
		Assert.True(kernel.TrySpawnCarried(Guest, 21, "scrapmetal", new(), out _, out _));
		var revision = kernel.CurrentGlobalRevision;
		Assert.False(Insert(charger, Host, Request(11)));
		Assert.False(Insert(charger, Guest, Request(21)));
		var request = Request(11);
		request.ExactPlacement = false;
		Assert.False(Insert(charger, Guest, request));
		request.ExactPlacement = true;
		request.Extra = 1;
		Assert.False(Insert(charger, Guest, request));
		request.Extra = 0;
		request.ScrapAmount = 1;
		Assert.False(Insert(charger, Guest, request));
		request.ScrapAmount = 0;
		request.Position.X = float.NaN;
		Assert.False(Insert(charger, Guest, request));
		var forged = ItemLocation.World(5f, 7f) with { Socket = Left };
		Assert.False(kernel.TryDrop(Guest, 11, forged, null, out _, out _));
		var wire = new WireCommand { Kind = WireCommandKind.ItemDrop, Location = KernelWireMapper.ToWireLocation(forged) };
		Assert.Throws<InvalidOperationException>(() => KernelWireMapper.FromWireCommand(wire, new EnvelopeHeader { SenderId = Guest }));
		Assert.Equal(revision, kernel.CurrentGlobalRevision);
	}

	[Fact]
	public void GenericTrapReportsCannotClaimAGiftOrCreateAChargerState()
	{
		var (_, host, _) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(9001);
		var world = host.Services.GetRequiredService<IWorldControl>();
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		var revision = kernel.CurrentGlobalRevision;
		world.ReportTrapConsumed(EntityEventKind.BatteryInserted, Left.X, Left.Y, 0);
		world.ReportTrapState(EntityEventKind.BatteryInserted, Left.X, Left.Y, 0);
		Assert.False(world.ReportTrapEvent(EntityEventKind.BatteryInserted, Left.X, Left.Y, 0));
		Assert.Equal(revision, kernel.CurrentGlobalRevision);
	}

	[Fact]
	public void GiftRestoreRejectsCellOnlyAndMalformedRowsWithoutMergingNearbyStations()
	{
		var (_, host, _) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(9001);
		var projection = host.Services.GetRequiredService<WorldEntityKernelProjection>();
		var checkpoint = host.Services.GetRequiredService<ItemKernelAuthority>().CreateCheckpoint();
		var station = EntityPosition.FromPlacement(Left.X, Left.Y);
		var cell = EntityPosition.FromWorld(Left.X, Left.Y);
		var first = new TrapConsumptionFact(station, (int)EntityEventKind.BatteryInserted, 0, 0);
		var second = first with { Position = EntityPosition.FromPlacement(Left.X + 0.25f, Left.Y), Extra = 1 };
		TrapConsumptionFact[] rejected =
		[
			first with { Position = cell },
			first with { Position = station with { X = station.X + 1 } },
			first with { Position = cell with { CreatorId = Guest, CreationSequence = 1, PrefabId = "charger" } },
			first with { Extra = 2 },
		];
		Assert.All(rejected, fact => Assert.Throws<InvalidOperationException>(() => SaveWorldEntityRow.OfConsumption(fact).ReadConsumption()));
		var state = new TrapStateFact(cell, first.Kind, TrapPhase.Triggered, 0, 0);
		Assert.Throws<InvalidOperationException>(() => SaveWorldEntityRow.OfTrapState(state).ReadTrapState());

		var valid = SaveWorldEntityRow.OfConsumption(first).ReadConsumption();
		projection.Project(checkpoint with { WorldEntities = WorldEntityState.Empty with { Consumptions = [valid, .. rejected, second] } });
		var traps = projection.ReadPendingFacts().Traps;
		Assert.Collection(traps, row => Assert.Equal(Left.X, row.Position.X), row => Assert.Equal(Left.X + 0.25f, row.Position.X));
		Assert.All(traps, row =>
		{
			Assert.True(row.ExactPlacement);
			Assert.Equal(Left.Y, row.Position.Y);
		});
	}

	[Fact]
	public void TwoChargersInOneCellHaveIndependentSlotsAndGifts()
	{
		var (charger, kernel) = Create();
		Assert.True(Insert(charger, Guest, Request(11)));
		var request = Request(12);
		request.Position.X += 0.25f;
		Assert.True(Insert(charger, Host, request));
		Assert.Equal(Left with { X = request.Position.X }, kernel.FindItem(12)!.Value.Location.Socket);
		Assert.Equal(2, kernel.QueryWorldEntities()!.Consumptions.Count);
	}

	[Fact]
	public void NearbyStationCannotStandInForTheChargersExactPlacement()
	{
		var host = new TrapLayoutEntryMsg { Kind = EntityEventKind.BatteryInserted, X = Left.X, Y = Left.Y };
		var nearby = new TrapLayoutEntryMsg { Kind = EntityEventKind.BatteryInserted, X = Left.X + 0.25f, Y = Left.Y };
		var plan = TrapLayoutAlign.Align([host], [nearby]);
		Assert.Same(host, Assert.Single(plan.ToSpawn));
		Assert.Equal(0, Assert.Single(plan.ToDestroy));
	}

	[Fact]
	public void SnapshotRejectsIncompleteOrMisplacedBindings()
	{
		var wire = KernelWireMapper.ToWireLocation(ItemLocation.World(5f, 7f) with { Socket = Left });
		wire.ChargerSlot = null;
		Assert.Throws<InvalidOperationException>(() => KernelWireMapper.FromWireLocation(wire));
		wire.ChargerSlot = 2;
		Assert.Throws<InvalidOperationException>(() => KernelWireMapper.FromWireLocation(wire));
		wire.ChargerSlot = 0;
		wire.ParentItemId = 23;
		Assert.Throws<InvalidOperationException>(() => KernelWireMapper.FromWireLocation(wire));
		wire.ParentItemId = 0;
		wire.Kind = WireItemLocationKind.Carried;
		Assert.Throws<InvalidOperationException>(() => KernelWireMapper.FromWireLocation(wire));
	}
}
