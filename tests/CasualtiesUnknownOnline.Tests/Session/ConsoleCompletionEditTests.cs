using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class ConsoleCompletionEditTests
{
	[Theory]
	[InlineData("Liquids|[0].Amount", "Liquids[1]", ".Amount")]
	[InlineData("Liquids[|0].Amount", "Liquids[1]", ".Amount")]
	[InlineData("Liquids[0]|.Amount", "Liquids[0].LiquidId", "")]
	[InlineData("Liq|uids[0].Amount", "Liquids", "[0].Amount")]
	[InlineData("Components.'Br|ace{2}'.enabled", "Components.'Brace{1}'", ".enabled")]
	public void PathsKeepTheirDescendants(string marked, string candidate, string tail) =>
		Check(marked, new CommandSuggestion(candidate, Verbatim: true) { IsDataPath = true }, tail);

	[Theory]
	[InlineData("""{Name:"Mi|lk, Tea",Other:1}""", "{Name:'Milk'", ",Other:1}")]
	[InlineData("{Name:'Mi|lk: Tea',Other:1}", "{Name:'Milk'", ",Other:1}")]
	[InlineData("@a[type=casualties_unknown:pl|ayer,limit=1]", "@a[type=player", ",limit=1]")]
	[InlineData("@a[so|rt=nearest]", "@a[sort=", "nearest]")]
	[InlineData("casualties_unknown:wa|ter{Condition:1f}", "casualties_unknown:waterbottle", "{Condition:1f}")]
	public void NestedEditsRespectQuotesSeparatorsAndNamespacedIds(string marked, string candidate, string tail) =>
		Check(marked, new CommandSuggestion(candidate, Verbatim: true), tail);

	private static void Check(string marked, CommandSuggestion suggestion, string tail)
	{
		const string prefix = "/data get @s ";
		var text = prefix + marked.Replace("|", "") + " rest";
		var edit = ConsoleCompletionEdit.For(text, prefix.Length + marked.IndexOf('|'), suggestion);
		Assert.Equal(prefix + suggestion.Text + tail + " rest", edit.Text);
		Assert.Equal(prefix.Length + suggestion.Text.Length, edit.Cursor);
	}
}
