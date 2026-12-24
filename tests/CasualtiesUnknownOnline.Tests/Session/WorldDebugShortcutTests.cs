using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class WorldDebugShortcutTests
{
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void CopyDoesNotMoveTheReadoutOrToggleOnRelease(bool visible)
	{
		var keys = new WorldDebugShortcut();
		if (visible)
		{
			Tap(keys);
		}

		Assert.False(keys.Step(true, true, true, true, false, false));
		Assert.True(keys.Step(true, true, false, true, false, true));
		Assert.False(keys.Step(true, true, false, false, true, false));
		Assert.Equal(visible, keys.Visible);
		Tap(keys);
		Assert.NotEqual(visible, keys.Visible);
	}

	[Fact]
	public void LosingTextOwnershipOrFocusCancelsTheGestureAndDisconnectResetsVisibility()
	{
		var keys = new WorldDebugShortcut();
		Tap(keys);
		Assert.True(keys.Visible);
		keys.Step(true, true, true, true, false, false);
		Assert.False(keys.Step(true, false, false, true, false, true));
		keys.Step(true, true, false, false, true, false);
		Assert.True(keys.Visible);
		keys.Step(false, false, false, false, false, false);
		Assert.False(keys.Visible);
		Assert.False(keys.Step(true, true, false, false, false, true));
	}

	[Fact]
	public void LateKeyUpIsObservedOnceEvenWhenHeldClearsFirst()
	{
		var keys = new WorldDebugShortcut();
		keys.Step(true, true, true, true, false, false);
		keys.Step(true, true, false, false, false, false);
		Assert.False(keys.Visible);
		keys.Step(true, true, false, false, true, false);
		Assert.True(keys.Visible);
		keys.Step(true, true, false, false, true, false);
		Assert.True(keys.Visible);
	}

	private static void Tap(WorldDebugShortcut keys)
	{
		keys.Step(true, true, true, true, false, false);
		keys.Step(true, true, false, false, true, false);
	}
}
