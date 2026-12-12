using CasualtiesUnknownOnline.Acceptance;
using CasualtiesUnknownOnline.Runtime.Networking;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Networking;

public sealed class NetConditionsPolicyTests
{
	[Fact]
	public void Clamp_CapsLatencyJitterAndLoss()
	{
		var clamped = new NetConditionsProfile(true, 99_999, 99_999, 250).Clamp();

		Assert.Equal(NetConditionsProfile.MaxLatencyMs, clamped.LatencyMs);
		Assert.Equal(NetConditionsProfile.MaxJitterMs, clamped.JitterMs);
		Assert.Equal(100, clamped.LossPercent);
		Assert.True(clamped.Enabled);
	}

	[Fact]
	public void Clamp_FloorsNegativeValues()
	{
		var clamped = new NetConditionsProfile(true, -10, -10, -5).Clamp();

		Assert.Equal(0, clamped.LatencyMs);
		Assert.Equal(0, clamped.JitterMs);
		Assert.Equal(0, clamped.LossPercent);
	}

	[Fact]
	public void Drops_NeverDropsAReliablePayload()
	{
		var profile = new NetConditionsProfile(true, 0, 0, 100);

		Assert.False(profile.Drops(reliable: true, roll: 0.0));
		Assert.False(profile.Drops(reliable: true, roll: 0.99));
	}

	[Fact]
	public void Drops_DropsBelowThePercentageAndKeepsAtOrAbove()
	{
		var profile = new NetConditionsProfile(true, 0, 0, 20);

		Assert.True(profile.Drops(reliable: false, roll: 0.19));
		Assert.False(profile.Drops(reliable: false, roll: 0.20));
		Assert.False(new NetConditionsProfile(false, 0, 0, 20).Drops(reliable: false, roll: 0.0));
	}

	[Fact]
	public void DelayMs_AddsLatencyAndSpreadsJitterWithinItsBounds()
	{
		var profile = new NetConditionsProfile(true, 150, 50, 0);

		Assert.Equal(100, profile.DelayMs(0.0));
		Assert.Equal(150, profile.DelayMs(0.5));
		Assert.Equal(200, profile.DelayMs(0.999));
		Assert.Equal(150, new NetConditionsProfile(true, 150, 0, 0).DelayMs(0.25));
	}

	[Fact]
	public void DelayMs_IsZeroForAnInactiveOrNonPositiveDelay()
	{
		Assert.Equal(0, NetConditionsProfile.Off.DelayMs(0.5));
		Assert.Equal(0, new NetConditionsProfile(true, 0, 0, 40).DelayMs(0.5));
		Assert.Equal(0, new NetConditionsProfile(true, 10, 20, 0).DelayMs(0.0));
	}

	[Fact]
	public void PlayerTransportAssemblyDoesNotCarryNetworkShaping()
	{
		var runtime = typeof(IpDirectTransport).Assembly;

		Assert.DoesNotContain(runtime.GetTypes(), type => type.Name.Contains("NetConditions"));
		Assert.DoesNotContain(runtime.GetReferencedAssemblies(), assembly => assembly.Name == "CasualtiesUnknownOnline.Acceptance");
		Assert.NotSame(runtime, typeof(NetConditionsFixture).Assembly);
	}
}
