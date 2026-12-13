using CasualtiesUnknownOnline.GameAdapter;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Tests.Fakes;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

public class RemoteSlotPickupTests
{
	private const ulong Receiver = 2002;
	private const ulong Source = 48;
	private const ulong Occupant = 49;

	[Theory]
	[InlineData(true, false, false, true, DragCueAction.CannotHold)]
	[InlineData(true, true, true, false, DragCueAction.HandOnly)]
	[InlineData(false, false, true, false, DragCueAction.HandOnly)]
	[InlineData(false, false, true, true, DragCueAction.Replace)]
	[InlineData(true, true, false, false, DragCueAction.Replace)]
	public void OccupiedSlotRespectsNativeItemRestrictions(bool wearable, bool canHold, bool handOnly, bool handSlot, DragCueAction expected)
	{
		var refusal = DragGiveTargetResolver.SlotRefusal(wearable, canHold, handOnly, handSlot);
		var hit = new DragGiveTarget(Receiver, TargetSlotIndex: 1, OccupantId: Occupant, Refusal: refusal);
		var cue = DragUseCuePolicy.Give(Receiver, false, Source, hit);
		Assert.Equal(expected, cue.Action);
		Assert.Equal(expected == DragCueAction.Replace, cue.CanGive);
		Assert.False(cue.CanUse);
	}

	[Fact]
	public void AChoiceOfItemInteractionNeverReplacesTheTarget()
	{
		var hit = new DragGiveTarget(Receiver, TargetSlotIndex: 0, OccupantId: Occupant, Refusal: DragCueAction.Unavailable);
		var cue = DragUseCuePolicy.Give(Receiver, false, Source, hit);
		Assert.Equal(DragCueAction.Unavailable, cue.Action);
		Assert.False(cue.CanGive);
		Assert.False(cue.CanUse);
		Assert.Equal(DragCueAction.ReadOnly, DragUseCuePolicy.Give(Receiver, true, Source, hit).Action);
	}

	[Fact]
	public void WorldPickupDropsExactlyTheObservedOccupantBeforePickup()
	{
		var steps = RemoteIntentApplier.PlanPickup(Pickup(Occupant), 3, false, true, Occupant, true);
		Assert.Equal([RemoteIntentStep.DropSlotItem, RemoteIntentStep.PickUp], steps);
		Assert.Equal([RemoteIntentStep.PickUp], RemoteIntentApplier.PlanPickup(Pickup(0), 3, false, false, 0, true));
	}

	[Theory]
	[InlineData(0, true, 49)]
	[InlineData(0, true, 0)]
	[InlineData(49, true, 50)]
	[InlineData(49, true, 0)]
	[InlineData(49, false, 0)]
	[InlineData(49, false, 49)]
	[InlineData(48, true, 48)]
	public void ChangedOrUnboundGroundDestinationDoesNotDropAnything(int expected, bool occupied, int actual)
	{
		var msg = Pickup((ulong)expected);
		Assert.Empty(RemoteIntentApplier.PlanPickup(msg, 3, false, occupied, (ulong)actual, true));
	}

	[Fact]
	[Trait("Category", "Integration")]
	public void PickupReportLeavesThePreviousOccupantsDropDueForTheNextFrame()
	{
		using var world = ItemSimWorld.Create(guest1SteamId: Receiver);
		var oldItem = new CharacterItemMsg { InstanceId = Occupant, ItemId = "bandage", Condition = 1f, SlotIndex = 0 };
		var replacement = new CharacterItemMsg { InstanceId = Source, ItemId = "rock", Condition = 1f, SlotIndex = 0 };
		world.CarriedSet(world.G1, oldItem);
		world.Spawn(world.G2, Source, replacement);
		world.Driver.TickUntil(() => world.TransferredOf(world.G1, Occupant) && world.HostTable(Source), maxMs: 500);

		var pending = new DropPendingState();
		pending.EnterDrop(Occupant, 10, 1, DropPendingState.Source.CarriedInventory);
		Assert.False(pending.TryTake(Source, out _));
		world.Pickup(world.G1, Source, replacement);
		Assert.False(pending.TrySettle(Occupant, 10, true, true, out _));
		world.Driver.TickUntil(() => world.TransferredOf(world.G1, Source), maxMs: 500);
		Assert.True(pending.TrySettle(Occupant, 11, true, true, out var drop));
		world.Drop(world.G1, drop.ItemId, oldItem);
		world.Driver.TickUntil(() => world.HostTable(Occupant) && world.DroppedEvents(world.G2) > 0, maxMs: 500);

		Assert.True(world.TransferredOf(world.G1, Source));
		Assert.False(world.TransferredOf(world.G1, Occupant));
		Assert.False(world.HostTable(Source));
		Assert.True(world.HostTable(Occupant));
		Assert.Equal(1, world.DroppedEvents(world.G2));
		Assert.Empty(world.Rejects(world.G1));
	}

	[Fact]
	public void StaleSourceInvalidSlotWrongReceiverAndDisabledPickupCannotEjectTheOccupant()
	{
		var msg = Pickup(Occupant);
		Assert.Empty(RemoteIntentApplier.PlanPickup(msg, 3, true, true, Occupant, true));
		Assert.Empty(RemoteIntentApplier.PlanPickup(msg, 3, false, true, Occupant, false));
		msg.TargetSlotIndex = 3;
		Assert.Empty(RemoteIntentApplier.PlanPickup(msg, 3, false, true, Occupant, true));
		msg.TargetSlotIndex = 0;
		msg.TargetBodySteamId = Receiver + 1;
		Assert.Empty(RemoteIntentApplier.PlanPickup(msg, 3, false, true, Occupant, true));
		msg.TargetBodySteamId = 0;
		Assert.Empty(RemoteIntentApplier.PlanPickup(msg, 3, false, true, Occupant, true));
	}

	[Fact]
	public void AmbiguousOrUnboundRequestDoesNotPlanASlotDrop()
	{
		var msg = Pickup(Occupant);
		msg.TargetContainerInstanceId = 41;
		Assert.Empty(RemoteIntentApplier.PlanPickup(msg, 3, false, true, Occupant, true));
		msg.TargetContainerInstanceId = 0;
		msg.ItemInstanceId = 0;
		Assert.Empty(RemoteIntentApplier.PlanPickup(msg, 3, false, true, Occupant, true));
	}

	[Fact]
	public void SameBodySlotReleaseSwapsOnlyDirectSlotsAndKeepsTheChildInItsBagOnRefusal()
	{
		var msg = Pickup(0);
		msg.TargetBodySteamId = 0;
		Assert.Equal([RemoteIntentStep.MoveBySwap], RemoteIntentApplier.PlanPickup(msg, 3, true, true, Occupant, false));
		Assert.Equal([RemoteIntentStep.DropHeldItem, RemoteIntentStep.PickUp], RemoteIntentApplier.PlanPickup(msg, 3, true, false, 0, true));
		Assert.Equal([RemoteIntentStep.DropSlotItem, RemoteIntentStep.PickUp], RemoteIntentApplier.PlanPickup(msg, 3, false, true, Occupant, true));
		Assert.Empty(RemoteIntentApplier.PlanPickup(msg, 3, false, true, Occupant, false));
	}

	private static RemoteInventoryIntentMsg Pickup(ulong expected) => new()
	{
		Kind = RemoteInventoryIntentKind.PickUpToSlot,
		OwnerSteamId = Receiver,
		TargetBodySteamId = Receiver,
		TargetSlotIndex = 0,
		ItemInstanceId = Source,
		TargetItemInstanceId = expected,
	};
}
