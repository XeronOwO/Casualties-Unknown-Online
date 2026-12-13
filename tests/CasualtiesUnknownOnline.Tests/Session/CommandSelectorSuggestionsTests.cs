using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class CommandSelectorSuggestionsTests
{
	[Fact]
	public void BaseSelectorSuggestions_IncludeAllSelectorsForAtPrefix()
	{
		var suggestions = CommandSelectorSuggestions.Suggest("@");

		Assert.Contains(suggestions, s => s.Text == "@a");
		Assert.Contains(suggestions, s => s.Text == "@p");
		Assert.Contains(suggestions, s => s.Text == "@s");
		Assert.Contains(suggestions, s => s.Text == "@e");
		Assert.Contains(suggestions, s => s.Text == "@r");
	}

	[Fact]
	public void FilterKeySuggestions_AreFullSelectorPrefixes()
	{
		var suggestions = CommandSelectorSuggestions.Suggest("@a[");

		Assert.Contains(suggestions, s => s.Text == "@a[type=");
		Assert.Contains(suggestions, s => s.Text == "@a[name=");
		Assert.Contains(suggestions, s => s.Text == "@a[distance=");
		Assert.Contains(suggestions, s => s.Text == "@a[limit=");
		Assert.Contains(suggestions, s => s.Text == "@a[sort=");
	}

	[Fact]
	public void TypeValueSuggestions_AreFullSelectorPrefixes()
	{
		var suggestions = CommandSelectorSuggestions.Suggest("@a[type=");

		Assert.Contains(suggestions, s => s.Text == "@a[type=player");
		Assert.Contains(suggestions, s => s.Text == "@a[type=cu:player");
	}

	[Fact]
	public void AdditionalFilters_PreserveEarlierValuesAndOfferOnlyUnusedKeys()
	{
		var suggestions = CommandSelectorSuggestions.Suggest("@a[type=player,limit=1, ");
		Assert.Equal(3, suggestions.Count);
		Assert.Contains(suggestions, s => s.Text == "@a[type=player,limit=1, sort=" && s.DisplayText == "sort=" && s.ResetCycle);
		Assert.DoesNotContain(suggestions, s => s.DisplayText is "type=" or "limit=");
	}

	[Fact]
	public void ValidSecondFilter_OffersCloseAndContinue()
	{
		var suggestions = CommandSelectorSuggestions.Suggest("@a[type=player,sort=nearest");
		Assert.Equal("@a[type=player,sort=nearest]", suggestions[0].Text);
		Assert.Contains(suggestions, s => s.DisplayText == ",");
		Assert.Empty(CommandSelectorSuggestions.Suggest("@a[type=player,limit=0"));
	}

	[Fact]
	public void SortValueSuggestions_AreFullSelectorPrefixes()
	{
		var suggestions = CommandSelectorSuggestions.Suggest("@a[sort=n");

		Assert.Contains(suggestions, s => s.Text == "@a[sort=nearest");
	}
}
