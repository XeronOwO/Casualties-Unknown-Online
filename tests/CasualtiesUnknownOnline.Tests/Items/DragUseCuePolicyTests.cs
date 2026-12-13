using CasualtiesUnknownOnline.GameAdapter;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameAdapter.OnlineUi;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Gate;

public class DragUseCuePolicyTests
{
	private const ulong Target = 2002;
	private const ulong Source = 48;

	[Theory]
	[InlineData(0, 0, true, DragCueAction.Give, true)]
	[InlineData(0, 2, false, DragCueAction.HandOnly, false)]
	[InlineData(27, -1, true, DragCueAction.Store, true)]
	[InlineData(27, -1, false, DragCueAction.CannotStore, false)]
	[InlineData(27, 0, true, DragCueAction.Unbound, false)]
	[InlineData(0, -1, true, DragCueAction.Unbound, false)]
	[InlineData(27, -2, true, DragCueAction.Unbound, false)]
	[InlineData(48, -1, true, DragCueAction.Unbound, false)]
	public void GiveRequiresOneFittingDestination(int container, int slot, bool fits, DragCueAction expected, bool canSend)
	{
		var hit = new DragGiveTarget(Target, (ulong)container, slot, fits);
		var cue = DragUseCuePolicy.Give(Target, false, Source, hit, world: true);
		Assert.Equal(expected, cue.Action);
		Assert.Equal(canSend, cue.CanGive);
		Assert.False(cue.CanUse);
	}

	[Fact]
	public void StaleProxyCannotGiveToThePreviousOwnerOrFallThroughToUse()
	{
		var hit = new DragGiveTarget(Target, ContainerId: 27);
		var stale = DragUseCuePolicy.Give(Target + 1, false, Source, hit, false);
		Assert.Equal(Target + 1, stale.TargetSteamId);
		Assert.Equal(DragCueAction.Unbound, stale.Action);
		Assert.False(stale.CanGive);
		Assert.False(stale.CanUse);
		Assert.Equal(DragCueAction.Unbound, DragUseCuePolicy.Give(Target, false, 0, hit, false).Action);
		Assert.Equal(DragCueAction.ReadOnly, DragUseCuePolicy.Give(Target, true, 0, hit, false).Action);
	}

	[Theory]
	[InlineData(true, true, DragCueAction.Occupied)]
	[InlineData(false, false, DragCueAction.HandOnly)]
	public void OnlyACarriedItemMaySeekAnotherSlot(bool occupied, bool fits, DragCueAction groundRefusal)
	{
		var hit = new DragGiveTarget(Target, TargetSlotIndex: 0, Fits: fits, Occupied: occupied);
		var carried = DragUseCuePolicy.Give(Target, false, Source, hit, world: false);
		Assert.Equal(DragCueAction.FindFreeSlot, carried.Action);
		Assert.True(carried.CanGive);
		var ground = DragUseCuePolicy.Give(Target, false, Source, hit, world: true);
		Assert.Equal(groundRefusal, ground.Action);
		Assert.False(ground.CanGive);
		var container = new DragGiveTarget(Target, ContainerId: 27, Fits: false);
		Assert.False(DragUseCuePolicy.Give(Target, false, Source, container, false).CanGive);
	}

	[Theory]
	[InlineData(ItemUseFamily.Injection, false)]
	[InlineData(ItemUseFamily.LimbTool, false)]
	[InlineData(ItemUseFamily.Topical, false)]
	[InlineData(ItemUseFamily.Wear, true)]
	[InlineData(ItemUseFamily.Drink, true)]
	[InlineData(ItemUseFamily.SolidFood, true)]
	[InlineData(ItemUseFamily.BloodDraw, true)]
	public void OnlyAnEnabledInventoryActionCanSendFromTheCenter(ItemUseFamily family, bool enabled)
	{
		var action = DragUseCuePolicy.Center(family, 1f, false);
		Assert.Equal(enabled, DragUseCuePolicy.Decide(Target, false, true, action).CanUse);
		Assert.False(DragUseCuePolicy.Decide(Target, true, true, action).CanUse);
		Assert.False(DragUseCuePolicy.Decide(Target, false, false, action).CanUse);
		var blocked = DragUseCuePolicy.Center(family, 1f, false, blocked: true);
		Assert.Equal(DragCueAction.Unavailable, blocked);
		Assert.False(DragUseCuePolicy.Decide(Target, false, true, blocked).CanUse);
	}

	[Fact]
	public void OnlyAHeldLocalItemOnTheDisplayedBackpackCanPreview()
	{
		const GiveGestureMode pack = GiveGestureMode.DisplayedBackpack;
		Assert.True(DragUseCuePolicy.CanPreview(true, true, true, pack));
		Assert.False(DragUseCuePolicy.CanPreview(false, true, true, pack));
		Assert.False(DragUseCuePolicy.CanPreview(true, false, true, pack));
		Assert.False(DragUseCuePolicy.CanPreview(true, true, false, pack));
		Assert.False(DragUseCuePolicy.CanPreview(true, true, true, GiveGestureMode.OwnUi));
		Assert.False(DragUseCuePolicy.CanPreview(true, true, true, GiveGestureMode.World));
	}

	[Theory]
	[InlineData(DragCueAction.Give)]
	[InlineData(DragCueAction.Store)]
	[InlineData(DragCueAction.Feed)]
	[InlineData(DragCueAction.Medical)]
	public void RefusalsOverrideTheGestureButNeverInventATarget(DragCueAction action)
	{
		var allowed = DragUseCuePolicy.Decide(Target, false, true, action);
		Assert.True(allowed.Showing);
		Assert.Equal(Target, allowed.TargetSteamId);
		Assert.Equal(action, allowed.Action);
		Assert.Equal(DragCueAction.ReadOnly, DragUseCuePolicy.Decide(Target, true, true, action).Action);
		Assert.Equal(DragCueAction.ReadOnly, DragUseCuePolicy.Decide(Target, true, false, action).Action);
		Assert.Equal(DragCueAction.Unbound, DragUseCuePolicy.Decide(Target, false, false, action).Action);
		Assert.False(DragUseCuePolicy.Decide(0, false, true, action).Showing);
		Assert.False(DragUseCuePolicy.Decide(Target, true, false, DragCueAction.Hidden).Showing);
	}

	[Theory]
	[InlineData(ItemUseFamily.SolidFood, 1f, false, DragCueAction.Feed)]
	[InlineData(ItemUseFamily.Drink, 1f, true, DragCueAction.Drink)]
	[InlineData(ItemUseFamily.Wear, 1f, false, DragCueAction.Wear)]
	[InlineData(ItemUseFamily.BloodDraw, 0f, false, DragCueAction.DrawBlood)]
	[InlineData(ItemUseFamily.Injection, 1f, true, DragCueAction.Medical)]
	[InlineData(ItemUseFamily.None, 1f, true, DragCueAction.Medical)]
	[InlineData(ItemUseFamily.None, 1f, false, DragCueAction.Unavailable)]
	[InlineData(ItemUseFamily.SolidFood, 0f, false, DragCueAction.Unavailable)]
	public void CenterNamesOnlyTheInventoryAction(ItemUseFamily family, float condition, bool medical, DragCueAction action) =>
		Assert.Equal(action, DragUseCuePolicy.Center(family, condition, medical));

	[Theory]
	[InlineData(0, 1280, 164, 22, 164)]
	[InlineData(1279, 1280, 164, 1093, 164)]
	[InlineData(720, 720, 48, 650, 48)]
	[InlineData(130, 260, 380, 8, 244)]
	public void CursorLabelFlipsBeforeClamping(float cursor, float extent, float desired, float start, float size) =>
		Assert.Equal((start, size), DragUseCuePresenter.Place(cursor, extent, desired));

	[Theory]
	[InlineData(498, 1280, 1, 498)]
	[InlineData(-80, 1280, 1, 289)]
	[InlineData(720, 720, 1, 431)]
	[InlineData(0, 1440, 2, 578)]
	[InlineData(0, 540, 1, 270)]
	public void RemoteRingKeepsItsSlotRadiusOnScreen(float target, float extent, float scale, float expected) =>
		Assert.Equal(expected, RemoteBackpackView.VisibleAxis(target, extent, scale));
}
