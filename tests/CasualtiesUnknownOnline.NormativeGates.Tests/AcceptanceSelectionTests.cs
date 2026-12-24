using System.Linq;
using System.Text.Json;
using CasualtiesUnknownOnline.AcceptanceSuite;
using CasualtiesUnknownOnline.AcceptanceSuite.Cases;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

public sealed class AcceptanceSelectionTests
{
	[Theory]
	[InlineData(1, 4, 476, 473.0005, 479, true)]
	[InlineData(0, null, null, null, 479, false)]
	[InlineData(1, null, null, null, 479, false)]
	[InlineData(1, -4, 476, 473.0005, 479, false)]
	[InlineData(1, 4, 476, 474.0, 479, false)]
	[InlineData(1, 4, 476, 473.0005, 504, false)]
	public void LandingReplayRequiresTheRealSearchAndTheSettledEntrance(int searches, int? x, int? row, double? feet, int boundaryY, bool expected)
	{
		var search = JsonSerializer.SerializeToElement(new { searches, x, row, feet });
		var census = JsonSerializer.SerializeToElement(new { depth = 9, boundaryY, candidate = new { x = 4, row = 476, feet = 473.000519 } });
		Assert.Equal(expected, LandingReplayProbe.MatchesEntrance(search, census));
	}

	[Theory]
	[InlineData(12.088, 484.615, 12.088, true)]
	[InlineData(12.088, 484.615, 13.58585, false)]
	[InlineData(10.591, 484.615, 12.088, false)]
	[InlineData(10.49, 484.615, 11.6, false)]
	[InlineData(12.088, 482.615, 12.088, false)]
	[InlineData(11.111, 484.615, 11.111, false)]
	[InlineData(9.091, 484.615, 8.091, true)]
	public void CloneFollowsCurrentMemberDisplacement(double x, double y, double posX, bool expected)
	{
		var clone = JsonSerializer.SerializeToElement(new { x, y });
		var member = JsonSerializer.SerializeToElement(new { posX, posY = 484.615 });
		Assert.Equal(expected, CloneProbeCase.Followed(10.591, 10.59113, clone, member));
	}

	[Theory]
	[InlineData("console.answer.deaths.other", "Guest 1 在本局中已经死亡 0 次。", "0", 0)]
	[InlineData("console.answer.deaths.other", "Guest 1 has died 2 time(s) in this run.", "2", 2)]
	[InlineData("console.answer.deaths.other", "Guest 1 has died 20 time(s) in this run.", "2", -1)]
	[InlineData("console.answer.deaths.no_report", "Guest 1 has not reported a character yet.", "1", -1)]
	public void DeathReportsReadTheLocalizedCountArgumentAndCheckItsDisplay(string lastKey, string lastLine, string count, int expected)
	{
		var line = JsonSerializer.SerializeToElement(new { lastKey, lastLine, lastArgs = new[] { "Guest 1", count } });
		Assert.Equal(expected, PlayerDeathsCase.DeathCount(line, own: false));
		Assert.Equal(-1, PlayerDeathsCase.DeathCount(line, own: true));
	}

	[Theory]
	[InlineData("inner", "0", 5.9, true)]
	[InlineData("inner", "0", 20.5, false)]
	[InlineData("sibling", "0", 0, false)]
	[InlineData("inner", "sibling", 0, false)]
	public void RemotePackWaitsForTheMovingSlotToReachThePointer(string hit, string drag, double offset, bool expected)
	{
		var frame = JsonSerializer.SerializeToElement(new { ok = true, hit, drag, offset });
		Assert.Equal(expected, RemoteBackpackNestedCase.CenteredHit(frame, "inner"));
	}

	[Theory]
	[InlineData(527.33, true, true)]
	[InlineData(605.85, true, false)]
	[InlineData(360, true, false)]
	[InlineData(527.33, false, false)]
	public void RemotePackKeepsTheRingAndContainerReachable(double anchorY, bool contained, bool expected)
	{
		var frame = JsonSerializer.SerializeToElement(new { edge = 0.84145, height = 720, uiScale = 2d / 3, targetY = 605.85, anchorY, contained });
		Assert.Equal(expected, RemoteBackpackNestedCase.TopEdgeReachable(frame));
	}

	[Theory]
	[InlineData(1, 1, 1, 1, 0, "console.chat.incoming", true)]
	[InlineData(0, 0, 0, 0, 0, "", true)]
	[InlineData(0, 0, 0, 0, 0, "console.chat.incoming", false)]
	[InlineData(1, 0, 1, 1, 0, "console.chat.incoming", false)]
	[InlineData(2, 2, 2, 2, 0, "console.chat.incoming", false)]
	[InlineData(1, 1, 1, 0, 0, "console.chat.incoming", false)]
	[InlineData(0, 0, 1, 0, 0, "", false)]
	[InlineData(0, 0, 0, 0, 1, "", false)]
	[InlineData(1, 1, 1, 1, 1, "console.chat.outgoing", false)]
	[InlineData(1, 1, 1, 1, 1, "console.chat.self", true)]
	[InlineData(1, 1, 1, 1, 0, "console.chat.self", false)]
	public void ChatRequiresExactRoutingDirectionAndOnlyPublicAuthorRecall(int matches, int routed, int visible, int labelled, int recalled, string key, bool valid)
	{
		var result = JsonSerializer.SerializeToElement(new { ok = true, matches, routed, visible, labelled, recalled });
		Assert.Equal(valid, TwoMemberPrivateChatCase.Matches(result, key));
	}

	[Fact]
	public void CoreRunsTheReleaseCasesInRegistryOrder()
	{
		string[] expected =
		[
			"starting-supplies", "crafting", "medical-bandage", "give-item", "save-continue",
			"block-sync", "block-reconcile", "player-deaths", "late-join",
		];
		Assert.Equal(expected, CaseRegistry.Select("core").Select(acceptanceCase => acceptanceCase.Name));
		Assert.Equal(CaseRegistry.All, CaseRegistry.Select("all"));
	}

	[Fact]
	public void DirectBodyLiquidCaseCanBeSelectedByItsFocusedSuiteName()
	{
		var selected = CaseRegistry.Select("direct-body-liquid");
		Assert.Collection(selected, acceptanceCase => Assert.Equal("direct-body-liquid", acceptanceCase.Name));
	}

	[Fact]
	public void DirectBodyCarryCaseCanBeSelectedByItsFocusedSuiteName()
	{
		var selected = CaseRegistry.Select("direct-body-carry");
		Assert.Collection(selected, acceptanceCase => Assert.Equal("direct-body-carry", acceptanceCase.Name));
	}
}
