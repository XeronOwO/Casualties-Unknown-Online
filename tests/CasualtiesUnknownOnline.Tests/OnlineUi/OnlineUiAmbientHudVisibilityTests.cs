using Xunit;
using CasualtiesUnknownOnline.Runtime.OnlineUi;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

public sealed class OnlineUiAmbientHudVisibilityTests
{
	[Theory]
	[InlineData(true, true, false, false, true)]
	[InlineData(false, true, false, false, false)]
	[InlineData(true, false, false, false, false)]
	[InlineData(true, true, true, false, false)]
	[InlineData(true, true, false, true, false)]
	public void AmbientGameplayHudRequiresAnUninterruptedGameplayContext(
		bool sessionActive,
		bool localInWorld,
		bool cuoModalSurfaceOpen,
		bool nativeKeyboardOwned,
		bool expected
		)
	{
		Assert.Equal(
			expected,
			OnlineUiAmbientHudVisibility.CanShow(sessionActive, localInWorld, cuoModalSurfaceOpen, nativeKeyboardOwned));
	}

	[Fact]
	public void SleepRosterCanBeExpandedCollapsedAndDismissedByTheLocalPlayer()
	{
		var disclosure = new OnlineUiSleepRosterDisclosure();
		disclosure.ObserveRoster("host:1,guest:0");

		Assert.False(disclosure.IsExpanded);
		Assert.False(disclosure.IsDismissed);

		disclosure.Toggle();
		Assert.True(disclosure.IsExpanded);

		disclosure.Collapse();
		Assert.False(disclosure.IsExpanded);

		disclosure.Dismiss();
		Assert.True(disclosure.IsDismissed);

		disclosure.ObserveRoster("host:1,guest:0");
		Assert.True(disclosure.IsDismissed);

		disclosure.ObserveRoster("host:1,guest:1");
		Assert.False(disclosure.IsDismissed);
		Assert.False(disclosure.IsExpanded);

		disclosure.Reset();
		Assert.False(disclosure.IsDismissed);
		Assert.False(disclosure.IsExpanded);
	}
}
