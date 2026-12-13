using System.Linq;
using System.Text.Json;
using CasualtiesUnknownOnline.AcceptanceSuite;
using CasualtiesUnknownOnline.AcceptanceSuite.Cases;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

public sealed class AcceptanceSelectionTests
{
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
}
