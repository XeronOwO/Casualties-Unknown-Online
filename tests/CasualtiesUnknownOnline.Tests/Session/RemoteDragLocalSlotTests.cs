using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class RemoteDragLocalSlotTests
{
	private const ulong Owner = 7001;
	private const ulong Local = 7002;
	private const ulong Proxy = 42;
	private const ulong Occupant = 0xA000000000000001UL;

	private static RemoteDragIntentCapture Open()
	{
		var window = new RemoteDragIntentCapture();
		window.Open(Proxy, Owner, Local, destinationIsOwnerBody: false, RemoteDragNoOp.None);
		return window;
	}

	[Theory]
	[InlineData(0)]
	[InlineData(3)]
	public void OccupiedSlot_InterceptsTheDropAndSendsOneTransferWithBothIdentities(int slot)
	{
		var window = Open();
		Assert.True(window.TryCaptureLocalSlotDrop(Proxy, slot, Occupant));
		window.CapturePickUp(Proxy, slot, Occupant);

		var outcome = window.Close();
		var intent = Assert.Single(outcome.Intents);
		Assert.Equal(RemoteInventoryIntentKind.TransferToBody, intent.Kind);
		Assert.Equal(Proxy, intent.ItemInstanceId);
		Assert.Equal(Local, intent.TargetBodySteamId);
		Assert.Equal(slot, intent.TargetSlotIndex);
		Assert.Equal(Occupant, intent.TargetItemInstanceId);
		Assert.Empty(outcome.Refusals);
	}

	[Theory]
	[InlineData(null)]
	[InlineData(0UL)]
	[InlineData(Proxy)]
	public void UnresolvedOrAliasedOccupant_CannotBeDroppedOrReportedAsEmpty(ulong? occupant)
	{
		var window = Open();
		Assert.True(window.TryCaptureLocalSlotDrop(Proxy, 1, occupant));
		window.CapturePickUp(Proxy, 1, 0);

		var outcome = window.Close();
		Assert.Empty(outcome.Intents);
		Assert.Single(outcome.Refusals);
	}

	[Theory]
	[InlineData(2, Occupant)]
	[InlineData(1, 99UL)]
	[InlineData(1, 0UL)]
	[InlineData(1, null)]
	public void ChangedSlotOrOccupant_RefusesTheTransfer(int slot, ulong? occupant)
	{
		var window = Open();
		Assert.True(window.TryCaptureLocalSlotDrop(Proxy, 1, Occupant));
		window.CapturePickUp(Proxy, slot, occupant);

		var outcome = window.Close();
		Assert.Empty(outcome.Intents);
		Assert.Single(outcome.Refusals);
	}

	[Fact]
	public void MissingPickUp_DoesNotBecomeAWorldDropOrLeakIntoTheNextRelease()
	{
		var window = Open();
		Assert.True(window.TryCaptureLocalSlotDrop(Proxy, 1, Occupant));
		window.CompleteWorldActions(Proxy, true, false, 60f);
		var outcome = window.Close();
		Assert.Empty(outcome.Intents);
		Assert.Single(outcome.Refusals);

		window.Open(Proxy, Owner, Local, destinationIsOwnerBody: false, RemoteDragNoOp.None);
		window.CapturePickUp(Proxy, 0, 0);
		Assert.Equal(0UL, Assert.Single(window.Close().Intents).TargetItemInstanceId);
	}

	[Fact]
	public void PickUpBeforeDrop_RefusesTheOccupiedSlotAndLeavesLaterDropsAlone()
	{
		var window = Open();
		window.CapturePickUp(Proxy, 1, Occupant);
		Assert.False(window.TryCaptureLocalSlotDrop(Proxy, 1, Occupant));
		var outcome = window.Close();
		Assert.Empty(outcome.Intents);
		Assert.Single(outcome.Refusals);
	}

	[Fact]
	public void OnlyTheCurrentProxyOnTheLocalRingCanInterceptASlotDrop()
	{
		var window = Open();
		Assert.False(window.TryCaptureLocalSlotDrop(0, 1, Occupant));
		Assert.False(window.TryCaptureLocalSlotDrop(99, 1, Occupant));
		window.CaptureContainerUnload(Proxy, 77);
		Assert.False(window.TryCaptureLocalSlotDrop(Proxy, 1, Occupant));
		Assert.Equal(RemoteInventoryIntentKind.TakeOutOfContainer, Assert.Single(window.Close().Intents).Kind);
		Assert.False(window.TryCaptureLocalSlotDrop(Proxy, 1, Occupant));

		window.OpenWhileDragging(Proxy, Owner);
		Assert.False(window.TryCaptureLocalSlotDrop(Proxy, 1, Occupant));
		Assert.True(window.Close().ProducedNothing);

		window.Open(Proxy, Owner, Local, destinationIsOwnerBody: true, RemoteDragNoOp.None);
		Assert.False(window.TryCaptureLocalSlotDrop(Proxy, 1, Occupant));
		window.CaptureSwapSlots(Proxy, 1);
		var swap = Assert.Single(window.Close().Intents);
		Assert.Equal(RemoteInventoryIntentKind.SwapSlots, swap.Kind);
		Assert.Equal(0UL, swap.TargetItemInstanceId);
	}
}
