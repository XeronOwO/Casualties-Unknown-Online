using System.Text.Json;
using CasualtiesUnknownOnline.AcceptanceSuite.Cases;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

public sealed class CarryRelationTests
{
	[Theory]
	[InlineData("2", "0", "0", "1", true, true)]
	[InlineData("0", "2", "1", "0", true, true)]
	[InlineData("2", "0", "0", "0", false, false)]
	[InlineData("0", "2", "0", "0", false, false)]
	[InlineData("0", "0", "1", "0", false, false)]
	[InlineData("0", "0", "0", "1", false, false)]
	[InlineData("2", "0", "0", "3", true, false)]
	[InlineData("2", "2", "1", "1", true, false)]
	[InlineData("0", "0", "0", "0", false, true)]
	public void BothPlayersMustAgree(string hostCarries, string hostRides, string guestCarries, string guestRides,
		bool active, bool matches)
	{
		Assert.Equal(matches, DirectBodyCarryCase.MatchesRelation(
			State("1", hostCarries, hostRides), State("2", guestCarries, guestRides), active));
	}

	[Fact]
	public void ReleasingRequiresTheLocalMountToDetach()
	{
		var host = State("1", "0", "0");
		Assert.False(DirectBodyCarryCase.MatchesRelation(host, State("2", "0", "0", "1"), false));
		Assert.False(DirectBodyCarryCase.MatchesRelation(State("1", "0", "0", "2"), State("2", "0", "0"), false));
	}

	private static JsonElement State(string local, string localCarries, string localCarriedBy, string localDriverCarrier = "0") =>
		JsonSerializer.SerializeToElement(new { local, localCarries, localCarriedBy, localDriverCarrier });
}
