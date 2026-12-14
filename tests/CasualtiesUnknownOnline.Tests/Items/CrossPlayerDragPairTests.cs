using CasualtiesUnknownOnline.GameAdapter;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

public class CrossPlayerDragPairTests
{
	private const ulong Local = 1;
	private const ulong Remote = 2;
	private const ulong LocalItem = 48;
	private const ulong RemoteItem = 49;

	[Theory]
	[InlineData(DragCueAction.LoadBattery, RemoteInventoryIntentKind.LoadBattery)]
	[InlineData(DragCueAction.UnloadBattery, RemoteInventoryIntentKind.UnloadBattery)]
	[InlineData(DragCueAction.CombineItems, RemoteInventoryIntentKind.CombineItems)]
	[InlineData(DragCueAction.QuickTransferLiquid, RemoteInventoryIntentKind.QuickTransferLiquid)]
	[InlineData(DragCueAction.TransferLiquid, RemoteInventoryIntentKind.TransferLiquid)]
	[InlineData(DragCueAction.MoveContainerChildren, RemoteInventoryIntentKind.MoveContainerChildren)]
	public void CueAndReleaseNameTheSamePairInEitherDirection(DragCueAction action, RemoteInventoryIntentKind kind)
	{
		foreach (var reverse in new[] { false, true })
		{
			var source = reverse ? RemoteItem : LocalItem;
			var receiver = reverse ? LocalItem : RemoteItem;
			var hit = new DragGiveTarget(Remote, OccupantId: receiver) { Interaction = action, Reverse = reverse };
			var cue = DragUseCuePolicy.Give(Remote, false, source, hit);
			Assert.True(cue.CanGive);
			Assert.False(cue.CanUse);
			Assert.Equal(action, cue.Action);
			var pair = RemoteDragIntentDispatcher.PairIntent(cue, Local, LocalItem, RemoteItem, reverse);
			Assert.NotNull(pair);
			var (owner, intent) = pair.Value;
			Assert.Equal(reverse ? Remote : Local, owner);
			Assert.Equal(reverse ? Local : Remote, intent.TargetBodySteamId);
			Assert.Equal(kind, intent.Kind);
			Assert.True(RemoteDragIntentDispatcher.NeedsInventoryReport(intent, owner, Local, dropPending: false));
			Assert.False(RemoteDragIntentDispatcher.NeedsInventoryReport(intent, owner, Local, dropPending: true));
			Assert.Equal(source, intent.ItemInstanceId);
			Assert.Equal(-1, intent.TargetSlotIndex);
			Assert.Equal(-1, intent.TargetLimbIndex);
			Assert.Equal(0f, intent.Amount);
			Assert.Equal(kind == RemoteInventoryIntentKind.MoveContainerChildren ? 0UL : receiver, intent.TargetItemInstanceId);
			Assert.Equal(kind == RemoteInventoryIntentKind.MoveContainerChildren ? receiver : 0UL, intent.TargetContainerInstanceId);
			if (kind == RemoteInventoryIntentKind.TransferLiquid)
			{
				var confirmed = RemoteDragIntentCapture.FinishLiquidTransfer(source, receiver, owner, 12.5f, intent.TargetBodySteamId);
				Assert.NotNull(confirmed);
				Assert.Equal(owner, confirmed.Value.OwnerSteamId);
				Assert.Equal(intent with { Amount = 12.5f }, Assert.Single(confirmed.Value.Intents));
			}
		}
	}

	[Theory]
	[InlineData(RemoteInventoryIntentKind.GiveToBody, Local, Remote, true)]
	[InlineData(RemoteInventoryIntentKind.TransferToBody, Remote, Local, true)]
	[InlineData(RemoteInventoryIntentKind.LoadBattery, Remote, 0UL, false)]
	[InlineData(RemoteInventoryIntentKind.UnloadBattery, Remote, Remote, false)]
	[InlineData(RemoteInventoryIntentKind.CombineItems, Remote, 3UL, false)]
	public void OnlyAReleaseInvolvingBothBodiesPublishesTheOperatorsInventory(RemoteInventoryIntentKind kind, ulong owner, ulong target, bool expected)
	{
		var intent = new RemoteDragIntent(kind, RemoteItem, 0, -1, target, -1);
		Assert.Equal(expected, RemoteDragIntentDispatcher.NeedsInventoryReport(intent, owner, Local, dropPending: false));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void OnlyLocalIdentityCanBeDeferredUntilRelease(bool reverse)
	{
		var hit = new DragGiveTarget(Remote, OccupantId: reverse ? 0UL : RemoteItem) { Interaction = DragCueAction.CombineItems, Reverse = reverse };
		var source = reverse ? RemoteItem : 0UL;
		var cue = DragUseCuePolicy.Give(Remote, false, source, hit, preview: true);
		Assert.Equal(DragCueAction.CombineItems, cue.Action);
		Assert.Equal(DragCueAction.Unbound, DragUseCuePolicy.Give(Remote, false, source, hit).Action);
		Assert.Null(RemoteDragIntentDispatcher.PairIntent(cue, Local, 0, RemoteItem, reverse));
		Assert.Null(RemoteDragIntentDispatcher.PairIntent(cue, Local, LocalItem, 0, reverse));
		Assert.Null(RemoteDragIntentDispatcher.PairIntent(cue, Local, LocalItem, LocalItem, reverse));
		Assert.Null(RemoteDragIntentDispatcher.PairIntent(cue, Remote, LocalItem, RemoteItem, reverse));
		var missingProxy = hit with { OccupantId = reverse ? LocalItem : 0UL };
		Assert.False(DragUseCuePolicy.Give(Remote, false, reverse ? 0UL : LocalItem, missingProxy, preview: true).CanGive);
		Assert.False(DragUseCuePolicy.Give(Remote, true, source, hit, preview: true).CanGive);
		Assert.False(DragUseCuePolicy.Give(Remote + 1, false, source, hit, preview: true).CanGive);
	}

	[Theory]
	[InlineData(true, true, true, DragCueAction.UnloadBattery)]
	[InlineData(true, false, true, DragCueAction.Unavailable)]
	[InlineData(false, true, true, DragCueAction.Unavailable)]
	[InlineData(false, false, true, DragCueAction.LoadBattery)]
	[InlineData(false, false, false, DragCueAction.Unavailable)]
	public void BatteryGuardsConsumeTheHitBeforeReplacement(bool tool, bool installed, bool fits, DragCueAction expected) =>
		Assert.Equal(expected, DragGiveTargetResolver.BatteryAction(tool, installed, fits));

	[Theory]
	[InlineData(true, 12f, false, DragCueAction.TransferLiquid)]
	[InlineData(true, 12f, true, DragCueAction.QuickTransferLiquid)]
	[InlineData(true, 0f, true, DragCueAction.Unavailable)]
	[InlineData(false, 12f, false, DragCueAction.Unavailable)]
	[InlineData(true, float.NaN, false, DragCueAction.Unavailable)]
	public void ABlockedPourNeverBecomesPlacement(bool canPour, float available, bool expanded, DragCueAction expected)
	{
		var hit = new DragGiveTarget(Remote, OccupantId: RemoteItem)
		{
			Interaction = DragGiveTargetResolver.PourAction(canPour, available, expanded),
		};
		var cue = DragUseCuePolicy.Give(Remote, false, LocalItem, hit);
		Assert.Equal(expected, cue.Action);
		Assert.Equal(expected != DragCueAction.Unavailable, cue.CanGive);
		Assert.False(DragUseCuePolicy.Give(Remote, false, LocalItem, hit with { TargetSlotIndex = 1 }).CanGive);
		Assert.False(DragUseCuePolicy.Give(Remote, false, LocalItem, hit with { ContainerId = 61 }).CanGive);
	}

	[Theory]
	[InlineData(2, 0, 2, true)]
	[InlineData(1, 2, 2, true)]
	[InlineData(2, 1, 0, true)]
	[InlineData(2, 1, 2, false)]
	[InlineData(1, 2, 0, false)]
	[InlineData(1, 2, 3, false)]
	[InlineData(2, 3, 3, false)]
	[InlineData(1, 1, 0, false)]
	[InlineData(0, 1, 0, false)]
	public void PickerIsPinnedToTheOriginalRingAndPlayers(int owner, int destination, int focus, bool expected)
	{
		bool Matches(bool open, bool readOnly) => RemoteLiquidTransferPanel.IsCurrentView(Local,
			(ulong)owner, (ulong)destination, (ulong)focus, open, readOnly);
		Assert.Equal(expected, Matches(true, false));
		Assert.False(Matches(false, false));
		Assert.False(Matches(true, true));
	}
}
