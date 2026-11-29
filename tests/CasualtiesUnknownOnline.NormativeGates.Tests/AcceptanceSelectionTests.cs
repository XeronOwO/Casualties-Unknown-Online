using System.Linq;
using CasualtiesUnknownOnline.AcceptanceSuite;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

public sealed class AcceptanceSelectionTests
{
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
