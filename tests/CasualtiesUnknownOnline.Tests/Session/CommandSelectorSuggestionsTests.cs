using System.Linq;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class CommandSelectorSuggestionsTests
{
	private static readonly CommandSelectorSuggestions Selectors = new(() => []);

	[Fact]
	public void BaseSelectorSuggestions_IncludeAllSelectorsForAtPrefix()
	{
		var suggestions = Selectors.Suggest("@");

		Assert.Contains(suggestions, s => s.Text == "@a");
		Assert.Contains(suggestions, s => s.Text == "@p");
		Assert.Contains(suggestions, s => s.Text == "@s");
		Assert.Contains(suggestions, s => s.Text == "@e");
		Assert.Contains(suggestions, s => s.Text == "@r");
	}

	[Fact]
	public void FilterKeySuggestions_AreFullSelectorPrefixes()
	{
		var suggestions = Selectors.Suggest("@a[");

		Assert.Contains(suggestions, s => s.Text == "@a[type=");
		Assert.Contains(suggestions, s => s.Text == "@a[name=");
		Assert.Contains(suggestions, s => s.Text == "@a[distance=");
		Assert.Contains(suggestions, s => s.Text == "@a[limit=");
		Assert.Contains(suggestions, s => s.Text == "@a[sort=");
	}

	[Fact]
	public void TypeValueSuggestions_AreFullSelectorPrefixes()
	{
		var suggestions = Selectors.Suggest("@a[type=");

		Assert.Contains(suggestions, s => s.Text == "@a[type=player");
		var qualified = Assert.Single(Selectors.Suggest("@a[type=casualties_un"));
		Assert.Equal("@a[type=casualties_unknown:player", qualified.Text);
		Assert.Equal("casualties_unknown:player", qualified.DisplayText);
		Assert.Contains(suggestions, s => s.Text == qualified.Text);
		Assert.Empty(Selectors.Suggest("@a[type=cu:"));
	}

	[Fact]
	public void AdditionalFilters_PreserveEarlierValuesAndOfferOnlyUnusedKeys()
	{
		var suggestions = Selectors.Suggest("@a[type=player,limit=1, ");
		Assert.Equal(5, suggestions.Count);
		Assert.Contains(suggestions, s => s.Text == "@a[type=player,limit=1, sort=" && s.DisplayText == "sort=" && s.ResetCycle);
		Assert.DoesNotContain(suggestions, s => s.DisplayText is "type=" or "limit=");
	}

	[Fact]
	public void ValidSecondFilter_OffersCloseAndContinue()
	{
		var suggestions = Selectors.Suggest("@a[type=player,sort=nearest");
		Assert.Equal("@a[type=player,sort=nearest]", suggestions[0].Text);
		Assert.Contains(suggestions, s => s.DisplayText == ",");
		Assert.Empty(Selectors.Suggest("@a[type=player,limit=0"));
	}

	[Fact]
	public void SortValueSuggestions_AreFullSelectorPrefixes()
	{
		var suggestions = Selectors.Suggest("@a[sort=n");

		Assert.Contains(suggestions, s => s.Text == "@a[sort=nearest");
	}

	[Fact]
	public void CompletionPreservesQuotedDelimitersAndSpacing()
	{
		var suggestions = Selectors.Suggest("@a[name=\"A, ]\", SORT = n");
		Assert.Equal("@a[name=\"A, ]\", SORT = nearest", Assert.Single(suggestions).Text);
		Assert.Equal("]", Selectors.Suggest("@a[TYPE = \"PLAYER\"")[0].DisplayText);
		Assert.Empty(Selectors.Suggest("@a[name=\"A,"));
		Assert.Empty(Selectors.Suggest("@a[distance=NaN"));
		Assert.Empty(Selectors.Suggest("@a[sort=nearest,sort="));
	}

	[Fact]
	public void SameAndNumericNamesCompleteToDistinctResolvableTargets()
	{
		CommandSelectorResolver.Target[] targets = [new(1, true, default, "Kim"), new(2, false, default, " kim "), new(3, false, default, "1")];
		var selectors = new CommandSelectorSuggestions(() => targets);
		var suggestions = selectors.Suggest("@a[name=K");
		Assert.Equal(2, suggestions.Count);
		Assert.Equal(["1", "2"], selectors.Suggest("Ki").Select(s => s.Text));
		Assert.Equal([1UL, 2UL], selectors.Suggest("Ki").Select(s => s.PlayerId));
		Assert.Equal("2", Assert.Single(selectors.Suggest("2")).Text);
		Assert.Equal("0x2", Assert.Single(selectors.Suggest("0x2")).Text);
		Assert.Equal("Kim (1)", suggestions[0].DisplayText);
		Assert.Equal("kim (2)", suggestions[1].DisplayText);
		Assert.Equal([1UL], CommandSelectorResolver.Resolve(suggestions[0].Text + "]", targets));
		Assert.Equal([2UL], CommandSelectorResolver.Resolve(suggestions[1].Text + "]", targets));
		Assert.Contains(selectors.Suggest("@a[name="), s => s.Text == "@a[name=\"1\"" && s.DisplayText == "1 (3)");
	}

	[Fact]
	public void EveryDuplicateKeepsItsFullIdBeforeSelectionAndInsertsTheMatchingPeer()
	{
		const string name = "WWWWWWWWWWWWWWWWWWWWWWWWWWWW";
		CommandSelectorResolver.Target[] targets =
		[
			new(15525869024468738671UL, true, default, name),
			new(15525869024468738672UL, false, default, name),
		];
		var rows = new CommandSelectorSuggestions(() => targets).Suggest("WW");
		Assert.Equal(2, rows.Count);
		foreach (var row in rows)
		{
			var label = row.LabelWithin(30, text => text.Length);
			Assert.Equal($"WWWWWW… ({row.PlayerId})", label);
			Assert.Equal($"{name} ({row.PlayerId})", row.DisplayText);
			Assert.Equal([row.PlayerId], CommandSelectorResolver.Resolve(row.Text, targets));
			Assert.Equal(row.Text, row.LabelWithin(20, text => text.Length));
		}
	}

	[Fact]
	public void CandidateFitRespectsTextElementsAndLeavesOtherLabelsAlone()
	{
		CommandSelectorResolver.Target[] targets = [new(3, false, default, "李e\u0301一二三四五六七八")];
		var candidate = Assert.Single(new CommandSelectorSuggestions(() => targets).Suggest("李"));
		Assert.Equal("李… (3)", candidate.LabelWithin(7, text => text.Length));
		Assert.Equal("李e\u0301… (3)", candidate.LabelWithin(8, text => text.Length));
		Assert.Equal(candidate.DisplayText, candidate.LabelWithin(100, text => text.Length));
		var ordinary = new CommandSuggestion("casualties_unknown:bandage") { DisplayText = "Bandage" };
		Assert.Equal("Bandage", ordinary.LabelWithin(3, text => text.Length));
	}

	[Fact]
	public void CompletedSelectorOffersNoMoreFiltersWhenAllAreUsed()
	{
		var close = Assert.Single(Selectors.Suggest("@a[type=player,kind=milky,name=Lee,sort=random,limit=1,distance=1..10"));
		Assert.Equal(CommandSuggestionHint.SelectorClose, close.Hint);
	}
}
