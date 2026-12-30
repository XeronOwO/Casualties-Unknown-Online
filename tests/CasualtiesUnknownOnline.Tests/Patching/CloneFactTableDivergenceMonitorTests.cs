using System;
using System.Collections.Generic;
using System.Reflection;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

/// <summary>
/// The snapshot-divergence monitor's contract, exercised reflectively (the adapter is
/// compile-excluded from the test project) through the two states a remote-driven container
/// move can leave behind. Ticket <c>backlog/todo/container-move-snapshot-only-sync.md</c> read
/// the Warn on every remote container move of batch `20261005-c`: the move was real and the
/// event was missing, so the fix belongs on the carrier side and the monitor keeps its rule.
///
/// <para>
/// Both halves are pinned here. With the move announced by its carried-fact event the next
/// snapshot is quiet — that is the state the carriers must produce, and the monitor is what
/// proves it arrived. Without the event the snapshot still warns with the two exact wordings
/// the batch observed, so "quiet the monitor" can never be the answer to a missed event.
/// </para>
/// </summary>
[Trait("Category", "Integration")]
public class CloneFactTableDivergenceMonitorTests
{
	private static readonly Type CloneFactTable = GameAssemblyHost.Adapter.GetType(
		"CasualtiesUnknownOnline.GameAdapter.Character.CloneFactTable",
		throwOnError: true)!;

	private const ulong Owner = 4001;
	private const ulong TrashBagId = 1147077248963;
	private const ulong DogFoodId = 1155667183555;
	private const ulong MaterialId = 1147077248964;

	[Fact]
	public void ObserverSeesOneChildMoveBeforeEitherOwnersNextSnapshot()
	{
		var recorder = new RecordingLoggerFactory();
		var table = CreateTable(recorder);
		var target = TopLevel(TrashBagId + 2, "duffelbag");
		var child = Nested(MaterialId, "cloth");
		var retained = Nested(DogFoodId, "dogfood");
		Invoke(table, "ApplySnapshot", Owner, Snapshot(Bag([child, retained])));
		Invoke(table, "ApplySnapshot", Owner + 1, Snapshot(target));
		var move = new PlayerInventoryTransferEvent(Owner, Owner + 1, PlayerInteractionKernelCodec.FromCharacterItem(child),
			target.InstanceId, PlayerInventoryDestination.Container, ExactDestination: true);

		Invoke(table, "ApplyTransfer", move, Owner + 2);
		Invoke(table, "ApplyTransfer", move, Owner + 2);
		var clones = CloneData(table);
		Assert.Equal(DogFoodId, Assert.Single(Assert.Single(clones[Owner].Items).Contents).InstanceId);
		Assert.Equal(MaterialId, Assert.Single(Assert.Single(clones[Owner + 1].Items).Contents).InstanceId);
		var received = TopLevel(target.InstanceId, "duffelbag");
		received.Contents.Add(child);
		Invoke(table, "ApplySnapshot", Owner, Snapshot(Bag([retained])));
		Invoke(table, "ApplySnapshot", Owner + 1, Snapshot(received));
		Assert.Empty(recorder.Messages(LogLevel.Warning, string.Empty));
	}

	[Fact]
	public void ARefusedPlacementReturnsOnlyTheMovedChildToItsOriginalBag()
	{
		var recorder = new RecordingLoggerFactory();
		var table = CreateTable(recorder);
		var child = Nested(MaterialId, "cloth");
		var sibling = Nested(DogFoodId, "dogfood");
		Invoke(table, "ApplySnapshot", Owner, Snapshot(Bag([child, sibling])));
		Invoke(table, "ApplySnapshot", Owner + 1, Snapshot());
		var offered = new PlayerInventoryTransferEvent(Owner, Owner + 1,
			PlayerInteractionKernelCodec.FromCharacterItem(TopLevel(MaterialId, "cloth")), ExactDestination: true);
		Invoke(table, "ApplyTransfer", offered, Owner + 2);
		Assert.Equal(MaterialId, Assert.Single(CloneData(table)[Owner + 1].Items).InstanceId);
		var returned = new PlayerInventoryTransferEvent(Owner + 1, Owner, PlayerInteractionKernelCodec.FromCharacterItem(child),
			TrashBagId, PlayerInventoryDestination.Container, Returned: true);
		Invoke(table, "ApplyTransfer", returned, Owner + 2);
		Assert.Empty(CloneData(table)[Owner + 1].Items);
		var restored = Assert.Single(CloneData(table)[Owner].Items);
		Assert.Equal(2, restored.Contents.Count);
		Assert.Contains(restored.Contents, item => item.InstanceId == MaterialId);
		Assert.Contains(restored.Contents, item => item.InstanceId == DogFoodId);
		Invoke(table, "ApplySnapshot", Owner + 1, Snapshot());
		Invoke(table, "ApplySnapshot", Owner, Snapshot(Bag([child, sibling])));
		Assert.Empty(recorder.Messages(LogLevel.Warning, string.Empty));
	}

	[Fact]
	public void ACommittedSlotReplacementCannotLeaveTwoItemsInTheSameDisplayedSlot()
	{
		var recorder = new RecordingLoggerFactory();
		var table = CreateTable(recorder);
		var received = TopLevel(MaterialId, "cloth");
		Invoke(table, "ApplySnapshot", Owner, Snapshot(TopLevel(DogFoodId, "dogfood")));
		var move = new PlayerInventoryTransferEvent(Owner + 1, Owner, PlayerInteractionKernelCodec.FromCharacterItem(received),
			ExactDestination: true, OccupantId: DogFoodId);
		Invoke(table, "ApplyTransfer", move, Owner + 1);
		Assert.Equal(MaterialId, Assert.Single(CloneData(table)[Owner].Items).InstanceId);
		Invoke(table, "ApplySnapshot", Owner, Snapshot(received));
		Assert.Empty(recorder.Messages(LogLevel.Warning, string.Empty));
	}

	[Fact]
	public void ATransferProjectsOnlyRemoteInventoriesAndAWorldDropAddsNothing()
	{
		var table = CreateTable(new RecordingLoggerFactory());
		var item = TopLevel(MaterialId, "cloth");
		Invoke(table, "ApplySnapshot", Owner, Snapshot(item));
		Invoke(table, "ApplySnapshot", Owner + 1, Snapshot());
		var move = new PlayerInventoryTransferEvent(Owner, Owner + 1, PlayerInteractionKernelCodec.FromCharacterItem(item));
		Invoke(table, "ApplyTransfer", move, Owner);
		Assert.Single(CloneData(table)[Owner].Items);
		Assert.Equal(MaterialId, Assert.Single(CloneData(table)[Owner + 1].Items).InstanceId);
		Invoke(table, "ApplyTransfer", move with { FromSteamId = Owner + 1, ToSteamId = Owner }, Owner);
		Assert.Empty(CloneData(table)[Owner + 1].Items);
		Invoke(table, "ApplyTransfer", move with { FromSteamId = 0, Destination = PlayerInventoryDestination.Drop }, Owner);
		Assert.Empty(CloneData(table)[Owner + 1].Items);
	}

	[Fact]
	public void ASecondRunInTheLobbyReplacesTheDisplayWithoutEditingTheArchive()
	{
		var recorder = new RecordingLoggerFactory();
		var table = CreateTable(recorder);
		var saved = Snapshot(TopLevel(DogFoodId, "dogfood"));
		Invoke(table, "ApplySnapshot", Owner, saved);
		Invoke(table, "ApplySnapshot", Owner + 1, Snapshot(TopLevel(MaterialId, "cloth")));
		Invoke(table, "Clear");
		var fresh = TopLevel(DogFoodId + 4, "dogfood");
		Invoke(table, "ApplyCarriedInventory", Owner, new List<CharacterItemMsg> { fresh });
		Assert.Equal(DogFoodId, Assert.Single(saved.Items).InstanceId);
		Assert.Equal(fresh.InstanceId, Assert.Single(Assert.Single(CloneData(table)).Value.Items).InstanceId);
		Invoke(table, "ApplySnapshot", Owner, Snapshot(fresh));
		Assert.Empty(recorder.Messages(LogLevel.Warning, string.Empty));
		Invoke(table, "ApplySnapshot", Owner, Snapshot());
		Assert.Contains("left the inventory", Assert.Single(recorder.Messages(LogLevel.Warning, string.Empty)), StringComparison.Ordinal);
	}

	[Fact]
	public void ReconnectedOwner_DoesNotLeaveAnOldCloneForTheSameInventory()
	{
		var table = CreateTable(new RecordingLoggerFactory());
		var saved = Snapshot(TopLevel(MaterialId, "cloth"));
		Invoke(table, "ApplySnapshot", Owner, saved);
		Invoke(table, "ApplySnapshot", Owner + 1, Snapshot(TopLevel(DogFoodId, "dogfood")));
		Invoke(table, "ForgetOwner", Owner);
		Invoke(table, "ApplySnapshot", Owner + 2, Snapshot(TopLevel(MaterialId, "cloth")));
		Invoke(table, "RemoveCarriedItem", MaterialId);

		var clones = CloneData(table);
		Assert.DoesNotContain(Owner, clones.Keys);
		Assert.Single(saved.Items);
		Assert.Equal(DogFoodId, Assert.Single(clones[Owner + 1].Items).InstanceId);
		Assert.Empty(clones[Owner + 2].Items);
	}

	[Fact]
	public void ConfirmedTerminalState_ReplacesOldBleedingWithoutChangingTheEventOrTheBag()
	{
		var table = CreateTable(new RecordingLoggerFactory());
		var before = Snapshot(TopLevel(MaterialId, "cloth"));
		before.Health = new CharacterHealthMsg { BloodVolume = 80, TotalBleedSpeed = 1 };
		before.Limbs = [new CharacterLimbMsg { Index = 2, Broken = true, BleedAmount = 12 }];
		Invoke(table, "ApplySnapshot", Owner, before);
		var terminal = new LimbStateEventMsg
		{
			OwnerSteamId = Owner,
			Health = new CharacterHealthMsg { BloodVolume = 100 },
			Limbs = [new CharacterLimbMsg { Index = 2 }],
		};
		Invoke(table, "ApplyLimbStateEvent", Owner, terminal);
		var shown = CloneData(table)[Owner];
		Assert.Equal(100f, shown.Health!.BloodVolume);
		Assert.Equal(0f, shown.Health.TotalBleedSpeed);
		Assert.False(shown.Limbs[0].Broken);
		Assert.Equal(0f, shown.Limbs[0].BleedAmount);
		Assert.Equal(MaterialId, Assert.Single(shown.Items).InstanceId);
		shown.Limbs[0].BleedAmount = 5;
		shown.Health.BloodVolume = 70;
		Assert.Equal(0f, terminal.Limbs[0].BleedAmount);
		Assert.Equal(100f, terminal.Health.BloodVolume);
	}

	[Fact]
	public void ACarriedRowRetiredByItsReport_LeavesTheNextSnapshotUnwarned()
	{
		// The craft report's apply publishes CarriedItemRetired(owner, id), and the session binding routes
		// it into RetireCarriedItem — one owner's row, never anybody else's. The post-craft snapshot then
		// finds the row already gone instead of reporting "left the inventory without an event sync"
		// (ticket craft-carried-fact-retirement). This half is the fact table's own contract; the report →
		// event half is pinned by CraftSyncSimulationTests and the wiring by InventoryChangeReportOrderPinTests.
		var recorder = new RecordingLoggerFactory();
		var table = CreateTable(recorder);
		Invoke(table, "ApplySnapshot", Owner, Snapshot(TopLevel(MaterialId, "cloth"), TopLevel(DogFoodId, "dogfood")));

		Invoke(table, "RetireCarriedItem", Owner, MaterialId);

		Invoke(table, "ApplySnapshot", Owner, Snapshot(TopLevel(DogFoodId, "dogfood")));

		Assert.Empty(recorder.Messages(LogLevel.Warning, string.Empty));
	}

	[Fact]
	public void AContainerMoveAnnouncedByItsEvent_LeavesTheNextSnapshotUnwarned()
	{
		var recorder = new RecordingLoggerFactory();
		var table = CreateTable(recorder);
		Invoke(table, "ApplySnapshot", Owner, Snapshot(Bag([]), TopLevel(DogFoodId, "dogfood")));

		// The carrier the fix restores: the owner's own container-content event, the same one a
		// local drag emits, applied before the periodic snapshot arrives.
		Invoke(table, "ApplyCarriedSync", Owner, Bag([Nested(DogFoodId, "dogfood")]), true);

		var carried = CloneData(table)[Owner];
		Assert.Equal(DogFoodId, Assert.Single(Assert.Single(carried.Items).Contents).InstanceId);

		Invoke(table, "ApplySnapshot", Owner, Snapshot(Bag([Nested(DogFoodId, "dogfood")])));

		Assert.Empty(recorder.Messages(LogLevel.Warning, string.Empty));
	}

	[Fact]
	public void AContainerMoveTheEventChainMissed_WarnsOnTheSnapshot()
	{
		var recorder = new RecordingLoggerFactory();
		var table = CreateTable(recorder);
		Invoke(table, "ApplySnapshot", Owner, Snapshot(Bag([]), TopLevel(DogFoodId, "dogfood")));

		// No event: the snapshot is the only carrier, which is the logic gap the monitor exists for.
		Invoke(table, "ApplySnapshot", Owner, Snapshot(Bag([Nested(DogFoodId, "dogfood")])));

		var warnings = recorder.Messages(LogLevel.Warning, string.Empty);
		Assert.Contains(warnings, warning => warning.Contains("nested container contents changed without an event sync", StringComparison.Ordinal));
		Assert.Contains(warnings, warning => warning.Contains("left the inventory without an event sync", StringComparison.Ordinal));
	}

	private static CharacterDataMsg Snapshot(params CharacterItemMsg[] items) =>
		new() { OwnerSteamId = Owner, Items = [.. items] };

	/// <summary>The trash bag as the carried root, whose Contents are the whole point of the comparison.</summary>
	private static CharacterItemMsg Bag(IReadOnlyList<CharacterItemMsg> contents) =>
		new() { InstanceId = TrashBagId, ItemId = "trashbag", SlotIndex = -1, Contents = [.. contents] };

	/// <summary>A top-level carried entry (in a body slot) rather than a nested one.</summary>
	private static CharacterItemMsg TopLevel(ulong id, string itemId) =>
		new() { InstanceId = id, ItemId = itemId, SlotIndex = 3 };

	private static CharacterItemMsg Nested(ulong id, string itemId) =>
		new() { InstanceId = id, ItemId = itemId };

	private static object CreateTable(RecordingLoggerFactory recorder) => Activator.CreateInstance(
		CloneFactTable,
		BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
		null,
		[recorder.CreateLogger("CloneFactTable")],
		null)!;

	private static void Invoke(object table, string name, params object[] args)
	{
		var method = CloneFactTable.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
			?? throw new InvalidOperationException($"method {name} not found on CloneFactTable");
		method.Invoke(table, args);
	}

	private static IReadOnlyDictionary<ulong, CharacterDataMsg> CloneData(object table)
	{
		var property = CloneFactTable.GetProperty("CloneData", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("CloneData property not found on CloneFactTable");
		return (IReadOnlyDictionary<ulong, CharacterDataMsg>)property.GetValue(table)!;
	}
}
