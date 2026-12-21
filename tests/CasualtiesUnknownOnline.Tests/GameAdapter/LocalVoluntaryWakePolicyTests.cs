using CasualtiesUnknownOnline.Runtime.GameAdapter;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.GameAdapter;

public sealed class LocalVoluntaryWakePolicyTests
{
	[Fact]
	public void AllowsOnlyAnEnabledVoluntaryNap()
	{
		Assert.Equal(LocalVoluntaryWakeResult.Available,
			LocalVoluntaryWakePolicy.Decide(true, true, true, false, true));
		Assert.Equal(LocalVoluntaryWakeResult.HostDisabled,
			LocalVoluntaryWakePolicy.Decide(true, true, true, false, false));
		Assert.Equal(LocalVoluntaryWakeResult.ForcedSleep,
			LocalVoluntaryWakePolicy.Decide(true, true, false, false, true));
		Assert.Equal(LocalVoluntaryWakeResult.ForcedSleep,
			LocalVoluntaryWakePolicy.Decide(true, true, true, true, true));
	}

	[Fact]
	public void RefusesMissingOrAlreadyAwakeBodies()
	{
		Assert.Equal(LocalVoluntaryWakeResult.NoBody,
			LocalVoluntaryWakePolicy.Decide(false, true, true, false, true));
		Assert.Equal(LocalVoluntaryWakeResult.NotSleeping,
			LocalVoluntaryWakePolicy.Decide(true, false, true, false, true));
	}
}
