using CasualtiesUnknownOnline.GameAdapter;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

/// <summary>
/// Behaviour family: the give gesture's context (user ruling 2026-10-23). A drag inside the player's OWN UI means
/// the local body and nothing else; a player's detection range is read only in the world, and only a DISPLAYED
/// backpack offers the give (a slot) or the use/wear (its centre). The matrix is pure, so it is pinned here; the
/// live read from the game's own state is pinned by shape in <c>GiveGestureGateTests</c>.
/// </summary>
public class GiveGestureModeTests
{
	[Theory]
	[InlineData(true, false, "OwnUi")] // the player's own ring or panel is open
	[InlineData(true, true, "OwnUi")] // an own panel opening wins over a displayed backpack
	[InlineData(false, true, "DisplayedBackpack")] // the other player's backpack is displayed
	[InlineData(false, false, "World")] // nothing of the player's own is open
	public void TheContext_IsOwnUiThenTheDisplayedBackpackThenTheWorld(bool ownUiOpen, bool remoteViewOpen, string expected) =>
		Assert.Equal(expected, GiveGestureModePolicy.Decide(ownUiOpen, remoteViewOpen).ToString());

	[Fact]
	public void OnlyTheDisplayedBackpacksContainerIsARemotePanel()
	{
		Assert.Equal(GiveGestureMode.DisplayedBackpack, GiveGestureModePolicy.Decide(false, true, true, true));
		Assert.Equal(GiveGestureMode.OwnUi, GiveGestureModePolicy.Decide(false, true, true, false));
		Assert.Equal(GiveGestureMode.OwnUi, GiveGestureModePolicy.Decide(true, true, true, true));
		Assert.Equal(GiveGestureMode.OwnUi, GiveGestureModePolicy.Decide(false, false, true, true));
	}

	[Theory]
	[InlineData(false, false, true, false, true)] // local ring, including the native edge-of-map rule
	[InlineData(false, true, true, false, false)] // a remote ring follows its owner
	[InlineData(false, false, false, true, false)] // shrinking beside its owner
	[InlineData(false, false, true, true, true)] // reopened locally during shrink
	[InlineData(true, true, true, false, true)] // the trade owns both docked inventories
	[InlineData(true, false, false, true, true)]
	public void NativeDockingAndCenteringOwnOnlyTheAppropriateRing(bool trading, bool focused, bool open, bool closing, bool native) =>
		Assert.Equal(native, PlayerCameraHandleTradeMenuPatch.UseNativeAnchor(trading, focused, open, closing));

	[Theory]
	[InlineData(true, false, false, false, true)] // even an empty ring slot has the teammate's index
	[InlineData(false, true, false, false, true)] // a wearable
	[InlineData(false, false, true, true, true)] // bag background or a button awaiting rebind
	[InlineData(false, false, true, false, false)] // player's own bag
	[InlineData(false, false, false, true, false)] // trading with a remote bag visible
	[InlineData(false, false, false, false, false)]
	public void LocalReleaseDuringRemoteTrade_RefusesOnlyTheDisplayedProxySlot(bool bodySlot, bool proxyItem, bool panelHit, bool remotePanel, bool refused) =>
		Assert.Equal(refused, DragGiveTargetResolver.IsProxySlot(bodySlot, proxyItem, panelHit, remotePanel));
}
