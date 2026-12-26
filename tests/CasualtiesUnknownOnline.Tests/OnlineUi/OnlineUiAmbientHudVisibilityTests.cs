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
	public void SleepRosterCanReopenRepeatedlyUntilSleepEnds()
	{
		var disclosure = new OnlineUiSleepRosterDisclosure();
		const string sameRoster = "host:1,guest:0";
		disclosure.ObserveRoster(sameRoster);

		for (var pass = 0; pass < 2; pass++)
		{
			Assert.False(disclosure.IsExpanded);
			disclosure.Toggle();
			disclosure.ObserveRoster(sameRoster);
			Assert.True(disclosure.IsExpanded);
			disclosure.Toggle();
			disclosure.ObserveRoster(sameRoster);
			Assert.False(disclosure.IsExpanded);
		}

		disclosure.Toggle();
		disclosure.Collapse();
		disclosure.ObserveRoster(sameRoster);
		Assert.False(disclosure.IsExpanded);

		disclosure.Toggle();
		disclosure.ObserveRoster("host:1,guest:1");
		Assert.False(disclosure.IsExpanded);

		disclosure.Toggle();
		disclosure.Reset();
		disclosure.ObserveRoster(sameRoster);
		Assert.False(disclosure.IsExpanded);
	}
}
