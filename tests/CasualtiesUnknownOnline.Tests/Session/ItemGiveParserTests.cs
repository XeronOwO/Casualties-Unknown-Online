using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

/// <summary>
/// The <c>/give</c> grammar: the one body, the definition with its attached SNBT state, and
/// the destination slot. Pure on purpose — whether the build knows the definition and whether
/// the state binds are answered where the item is created, so what this class pins is only
/// what a player can type.
/// </summary>
public class ItemGiveParserTests
{
	private const string Q = "\"";

	[Fact]
	public void SelectorAndDefinition_AreParsed()
	{
		Assert.True(ItemGiveParser.TryParse(["@p", "bandage"], out var request, out var error));

		Assert.Null(error);
		Assert.Equal("@p", request.Selector);
		Assert.Equal("bandage", request.DefinitionId);
		Assert.Equal(1, request.Count);
		Assert.Empty(request.StateText);
	}

	[Fact]
	public void TargetIsRequiredAndCanBeAPlayerName()
	{
		Assert.False(ItemGiveParser.TryParse(["bandage"], out _, out var error));
		Assert.Contains("Usage:", error);
		Assert.True(ItemGiveParser.TryParse(["Kim", "bandage"], out var request, out _));
		Assert.Equal("Kim", request.Selector);
		Assert.Equal("bandage", request.DefinitionId);
	}

	[Theory]
	[InlineData("1", 1)]
	[InlineData("2", 2)]
	[InlineData("128", 128)]
	public void CountFollowsTheDefinition(string count, int expected)
	{
		Assert.True(ItemGiveParser.TryParse(["@p", "bandage", count], out var request, out _));
		Assert.Equal(expected, request.Count);
		Assert.Empty(request.StateText);
	}

	[Fact]
	public void StateAttachedToTheItemId_IsParsedIntoTheCanonicalText()
	{
		Assert.True(ItemGiveParser.TryParse(
			["@p", "waterbottle{Liquids:[{LiquidId:'water',Amount:500}],Condition:0.8}", "1"],
			out var request,
			out var error));

		Assert.Null(error);
		Assert.Equal("waterbottle", request.DefinitionId);
		Assert.Equal(1, request.Count);
		Assert.NotEmpty(request.StateText);
		Assert.Equal(
			"{Liquids:[{LiquidId:" + Q + "water" + Q + ",Amount:500}],Condition:0.8d}",
			request.StateText);
	}

	/// <summary>The console tokenizer keeps a braced group together, so the state may contain spaces and still be ONE token.</summary>
	[Fact]
	public void StateWithSpaces_IsStillOneArgument()
	{
		Assert.True(ItemGiveParser.TryParse(["@p", "largebattery{Components: {BatteryItem: {charge: 0.9, on: true}}}"], out var request, out _));

		Assert.Equal("largebattery", request.DefinitionId);
		Assert.NotEmpty(request.StateText);
		Assert.Contains("Components:{BatteryItem:{charge:0.9d,on:true}}", request.StateText);
	}

	[Fact]
	public void StateSeparatedFromTheItemId_IsRefusedWithTheUsage()
	{
		Assert.False(ItemGiveParser.TryParse(["@p", "bandage", "{Condition:0.5}"], out _, out var error));
		Assert.Contains("Usage:", error);
	}

	[Fact]
	public void StateThatIsNotACompound_IsRefusedByName()
	{
		// The attached form always begins with '{', so a non-compound state reaches the parser
		// through the WIRE text (a member's request); the attached form's own bracket mistake is
		// answered as a separator mistake instead.
		Assert.False(ItemGiveParser.TryParseState("[1,2]", out _, out _, out var error));
		Assert.Contains("is a compound", error);

		Assert.False(ItemGiveParser.TryParse(["@p", "bandage[1,2]"], out _, out var attached));
		Assert.Contains("attaches to the item id with '{'", attached);
	}

	[Fact]
	public void MalformedState_IsRefusedWithTheParserPosition()
	{
		Assert.False(ItemGiveParser.TryParse(["@p", "bandage{Condition:}"], out _, out var error));
		Assert.Contains("The state is not SNBT:", error);
		Assert.Contains("at ", error);
	}

	[Fact]
	public void StateLongerThanTheWireBound_IsRefused()
	{
		var text = "{Condition:0.5," + new string('x', ItemGiveParser.MaxStateLength) + "}";
		Assert.False(ItemGiveParser.TryParse(["@p", "bandage" + text], out _, out var error));
		Assert.Contains("at most", error);
	}

	/// <summary>The item-target words name an ITEM on the other verbs; a give names the body that receives it, so the word is answered rather than read as a definition id.</summary>
	[Theory]
	[InlineData("id")]
	[InlineData("slot")]
	[InlineData("cursor")]
	public void ItemTargetKeyword_IsRefusedByName(string keyword)
	{
		Assert.False(ItemGiveParser.TryParse(["@s", keyword, "5", "bandage"], out _, out var error));
		Assert.Contains("names an item, not a definition", error);
	}

	/// <summary>
	/// The wrong order is the one shape that could be swallowed: <c>@p slot 2 bandage</c> spells
	/// the read grammar's "item in slot 2" if the selector parser is allowed to consume two
	/// tokens, and the operator's destination slot would vanish silently. It is refused by name
	/// instead.
	/// </summary>
	[Fact]
	public void SlotBeforeTheDefinition_IsRefusedRatherThanDropped()
	{
		Assert.False(ItemGiveParser.TryParse(["@p", "slot", "2", "bandage"], out _, out var error));
		Assert.Contains("names an item, not a definition", error);
		Assert.Contains("/give @p bandage 2", error);
	}

	[Fact]
	public void NoDefinition_IsRefusedWithTheUsage()
	{
		Assert.False(ItemGiveParser.TryParse(["@p"], out _, out var error));
		Assert.Contains("Usage:", error);
		Assert.Contains("/give", error);
	}

	[Fact]
	public void EmptyLine_IsRefusedWithTheUsage()
	{
		Assert.False(ItemGiveParser.TryParse([], out _, out var error));
		Assert.Contains("Usage:", error);
	}

	[Theory]
	[InlineData("x")]
	[InlineData("-1")]
	[InlineData("0")]
	[InlineData("1.5")]
	[InlineData("129")]
	[InlineData("999999999999")]
	public void CountMustBeAPositiveBoundedInteger(string count)
	{
		Assert.False(ItemGiveParser.TryParse(["@p", "bandage", count], out _, out var error));
		Assert.Contains("128", error);
	}

	[Fact]
	public void CountFollowsAttachedStateAndSlotSyntaxIsGone()
	{
		Assert.True(ItemGiveParser.TryParse(["@p", "bandage{Condition:0.5}", "5"], out var request, out _));
		Assert.Equal(5, request.Count);
		Assert.False(ItemGiveParser.TryParse(["@p", "bandage", "slot", "2"], out _, out _));
		Assert.False(ItemGiveParser.TryParse(["@p", "bandage", "2", "1"], out _, out _));
	}

	[Fact]
	public void TryParseState_AcceptsTheWireTextAndRejectsAGarbageList()
	{
		Assert.True(ItemGiveParser.TryParseState("{Condition:0.5}", out var state, out var canonical, out _));
		Assert.NotNull(state);
		Assert.Equal("{Condition:0.5d}", canonical);

		Assert.True(ItemGiveParser.TryParseState("", out var none, out var empty, out _));
		Assert.Null(none);
		Assert.Empty(empty);

		Assert.False(ItemGiveParser.TryParseState("[1,2]", out _, out _, out var error));
		Assert.Contains("is a compound", error);
	}
}
