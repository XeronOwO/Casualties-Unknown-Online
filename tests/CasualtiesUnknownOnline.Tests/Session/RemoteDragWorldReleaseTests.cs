using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class RemoteDragWorldReleaseTests
{
	private const ulong Owner = 7001;
	private const ulong Local = 7002;
	private const ulong Item = 42;
	private const ulong OtherItem = 43;
	private const ulong Container = 77;

	private static RemoteDragIntentCapture Open(bool ownerRing = true, RemoteDragNoOp noOp = RemoteDragNoOp.None)
	{
		var window = new RemoteDragIntentCapture();
		window.Open(Item, Owner, Local, ownerRing, noOp);
		return window;
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void WorldRelease_FromAnOwnersSlot_DropsExactlyOnceEvenAfterSwitchingRings(bool nativeDrop)
	{
		var window = Open(ownerRing: nativeDrop);
		if (nativeDrop)
		{
			window.CaptureDropItem(Item);
		}

		window.CompleteWorldActions(Item, fromSlot: true, woundViewOpen: false, pointerDistance: 10.01f);
		var outcome = window.Close();
		Assert.Equal(RemoteInventoryIntentKind.DropItem, Assert.Single(outcome.Intents).Kind);
		Assert.Empty(outcome.Refusals);
	}

	[Theory]
	[InlineData(0f, false)]
	[InlineData(9.99f, false)]
	[InlineData(10f, false)]
	[InlineData(60f, true)]
	public void WorldRelease_ClickShortDragAndWoundView_AreNotDrops(float distance, bool woundViewOpen)
	{
		var window = Open();
		window.CompleteWorldActions(Item, true, woundViewOpen, distance);
		var outcome = window.Close();
		Assert.True(outcome.ProducedNothing);
		Assert.False(outcome.IsUnclassified);
	}

	[Fact]
	public void WorldRelease_OnlyTheCurrentSlottedProxyInAReleaseBracketCanSupplyAMissingDrop()
	{
		var window = Open();
		window.CompleteWorldActions(OtherItem, true, false, 60f);
		window.CompleteWorldActions(Item, false, false, 60f);
		Assert.True(window.Close().ProducedNothing);
		window.OpenWhileDragging(Item, Owner);
		window.CompleteWorldActions(Item, true, false, 60f);
		Assert.True(window.Close().ProducedNothing);
	}

	[Fact]
	public void TraderAndContainerBack_KeepTheirNativeIntentWithoutAWorldDrop()
	{
		var trade = Open();
		trade.CaptureGiveToTrader(Item, new NetVector2Msg(12f, -3f));
		Assert.Equal(RemoteInventoryIntentKind.GiveToTrader, Assert.Single(trade.Close().Intents).Kind);
		var bag = Open();
		bag.CaptureContainerUnload(Item, Container);
		bag.CaptureContainerLoad(Item, Container);
		Assert.Equal(RemoteInventoryIntentKind.MoveIntoContainer, Assert.Single(bag.Close().Intents).Kind);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void WorldContainer_IsTheDestinationEvenIfTheNativeBodyFirstDroppedTheItem(bool nativeDrop)
	{
		var window = Open();
		if (nativeDrop)
		{
			window.CaptureDropItem(Item);
		}

		window.CaptureContainerUnload(Item, Container);
		window.CaptureContainerLoad(Item, Container);
		window.CompleteWorldActions(Item, true, false, 60f);
		Assert.Equal(RemoteInventoryIntentKind.MoveIntoContainer, Assert.Single(window.Close().Intents).Kind);
	}

	[Fact]
	public void WorldRelease_NoOpOrRefusalCannotBecomeADrop()
	{
		var ui = Open(noOp: RemoteDragNoOp.LocalUiOnly);
		ui.CompleteWorldActions(Item, true, false, 60f);
		Assert.True(ui.Close().ProducedNothing);
		var refused = Open();
		refused.Refuse("the attempted mutation was refused");
		refused.CompleteWorldActions(Item, true, false, 60f);
		Assert.Empty(refused.Close().Intents);
	}
}
