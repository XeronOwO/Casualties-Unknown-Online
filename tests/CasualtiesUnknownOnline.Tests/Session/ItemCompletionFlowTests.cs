using System;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Data;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Content;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

public class ItemCompletionFlowTests
{
	[Theory]
	[InlineData("casualties_unknown:heatresistantalloy", "heatresistantalloy")]
	[InlineData("casualties_unknown:indestructiblealloy", "indestructiblealloy")]
	[InlineData("some_very_long_mod_namespace:bandage", "bandage")]
	public void AConstrainedResourceRowKeepsThePathWithoutChangingTheInsertedId(string id, string path)
	{
		var row = new CommandSuggestion(id, CommandSuggestionHint.ResourceLocation);
		var label = row.LabelWithin(25, text => text.Length);
		Assert.True(label.Length <= 25);
		Assert.EndsWith("…:" + path, label);
		Assert.Equal(id, row.LabelWithin(id.Length, text => text.Length));
		Assert.Equal(id, row.Text);
	}

	[Fact]
	public void LongResourcePathsKeepBothEndsVisible()
	{
		var id = "casualties_unknown:water" + new string('x', 80) + "bottle";
		var row = new CommandSuggestion(id, CommandSuggestionHint.ResourceLocation);
		var label = row.LabelWithin(25, text => text.Length);
		Assert.True(label.Length <= 25);
		Assert.StartsWith("…:water", label);
		Assert.EndsWith("bottle", label);
		Assert.Equal(id, row.Text);
	}

	[Fact]
	public void EitherSummonGroupCanCompleteTheSameAddressRegardlessOfRegistrationOrder()
	{
		var id = ContentId.Parse("example:snare");
		ResourceLocationEntry[] entries = [new(id, ModContentKind.Item, "Portable snare"), new(id, ModContentKind.Building, "Fixed snare")];
		foreach (var source in new[] { entries, entries.Reverse().ToArray() })
		{
			var (host, _) = CreateSession(services => services.AddSingleton<IResourceLocationSource>(new StubResourceSource(source)));
			var completion = host.Services.GetRequiredService<ICommandCompletionSource>();
			Assert.Equal(id.ToString(), Assert.Single(completion.Suggest("/spawn snare")).Text);
			Assert.Equal(id.ToString(), Assert.Single(completion.Suggest("/spawn Fixed")).Text);
			Assert.Equal(id.ToString(), Assert.Single(completion.Suggest("/spawn Portable")).Text);
			Assert.Equal(id.ToString(), Assert.Single(completion.Suggest("/summon item Portable")).Text);
			Assert.Equal(id.ToString(), Assert.Single(completion.Suggest("/summon entity Fixed")).Text);
		}
	}

	[Fact]
	public void SummonUsesBareBuildingIdsAndFiltersUnrelatedKinds()
	{
		var recipes = Enumerable.Range(0, 65)
			.Select(i => new ResourceLocationEntry(ContentId.Parse($"casualties_unknown:crate{i}"), ModContentKind.Recipe, "Recipe"));
		ResourceLocationEntry[] entries = [.. recipes,
			new(ContentId.Parse("example:cratebox"), ModContentKind.Building, "Storage"),
			new(ContentId.Parse("example:item"), ModContentKind.Building, "Reserved"),
			new(ContentId.Parse("casualties_unknown:cratesupply"), ModContentKind.Item, "Supply"),
			new(ContentId.Parse("casualties_unknown:cursor"), ModContentKind.Item, "Cursor")];
		var (host, _) = CreateSession(services => services.AddSingleton<IResourceLocationSource>(new StubResourceSource(entries)));
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();

		foreach (var prefix in new[] { "crate", "example:c", "Stor" })
		{
			var prefab = Assert.Single(completion.Suggest("/summon " + prefix));
			Assert.Equal("cratebox", prefab.Text);
			Assert.True(WorldSummonParser.TryParse([prefab.Text, "player"], out var request, out var error), error);
			Assert.Equal(WorldSummonKind.Entity, request.Kind);
			Assert.Equal("cratebox", request.PrefabId);
		}

		Assert.Equal(["item", "entity"], completion.Suggest("/summon ").Select(c => c.Text));
		Assert.Equal("example:cratebox", Assert.Single(completion.Suggest("/summon entity Stor")).Text);
		Assert.Equal("example:item", Assert.Single(completion.Suggest("/summon entity example:i")).Text);
		Assert.Empty(completion.Suggest("/summon entity casualties_unknown:player"));
		Assert.Empty(completion.Suggest("/summon entity cratesupply"));
		Assert.Equal("casualties_unknown:cratesupply", Assert.Single(completion.Suggest("/summon item crate")).Text);

		var names = completion.Suggest("/spawn ").Select(c => c.Text).ToArray();
		Assert.Contains("example:cratebox", names);
		Assert.Contains("casualties_unknown:cratesupply", names);
		Assert.DoesNotContain("item", names);
		Assert.DoesNotContain("entity", names);
		Assert.Equal("example:cratebox", Assert.Single(completion.Suggest("/spawn Stor")).Text);
		Assert.Equal(["example:item", "testdeclared:declared.item"], completion.Suggest("/spawn item").Select(c => c.Text));
		Assert.Equal(2, completion.Suggest("/spawn crate").Count);
		Assert.Empty(completion.Suggest("/spawn casualties_unknown:player"));
		Assert.Empty(completion.Suggest("/summon casualties_unknown:player"));
		Assert.Contains(completion.Suggest("/summon medcrate \"\""), candidate => candidate.Text == "player");
		Assert.Empty(completion.Suggest("/summon medcrate player {"));
		Assert.Empty(completion.Suggest("/summon item cratebox{} "));
		Assert.Empty(completion.Suggest("/summon item casualties_unknown: "));
		Assert.Equal("casualties_unknown:cratesupply", Assert.Single(completion.Suggest("/summon item crate")).Text);
		Assert.Equal("casualties_unknown:cratesupply", Assert.Single(completion.Suggest("/give @s crate")).Text);
		Assert.DoesNotContain(completion.Suggest("/give @s casualties_unknown:cursor"), candidate => candidate.Text == "casualties_unknown:cursor");
		Assert.Empty(completion.Suggest("/give @s cursor "));
	}

	[Fact]
	public void ItemIdsOccupyDifferentArgumentsForGiveAndSummon()
	{
		var (host, _) = CreateSession(services => services.AddSingleton<IResourceLocationSource>(new StubResourceSource(
			new ResourceLocationEntry(ContentId.Parse("casualties_unknown:widget"), ModContentKind.Item, "Widget"),
			new ResourceLocationEntry(ContentId.Parse("casualties_unknown:widgetrecipe"), ModContentKind.Recipe, "Recipe"))));
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();

		foreach (var line in new[] { "/give Kim wid", "/give @s wid", "/summon item wid" })
		{
			Assert.Equal("casualties_unknown:widget", Assert.Single(completion.Suggest(line)).Text);
		}

		Assert.Empty(completion.Suggest("/give wid"));
		Assert.DoesNotContain(completion.Suggest("/give "), candidate => candidate.Text == "casualties_unknown:widget");
		Assert.Contains(completion.Suggest("/give "), candidate => candidate.Text == "@s");
		Assert.Equal("item", Assert.Single(completion.Suggest("/summon it")).Text);
		Assert.Empty(completion.Suggest("/summon wid"));
		Assert.DoesNotContain(completion.Suggest("/summon item waterbottle"), candidate => candidate.Text.EndsWith("{"));
		Assert.Contains(completion.Suggest("/summon item waterbottle "), candidate => candidate.Text == "{");
		Assert.Contains(completion.Suggest("/summon item casualties_unknown:waterbottle player {Li"), candidate => candidate.Text == "{Liquids:");
		Assert.Empty(completion.Suggest("/summon item waterbottle missing {Li"));
	}

	[Fact]
	public void ModItemCompletionKeepsTheNamespaceButLooksUpTheBarePrefabForState()
	{
		var (host, _) = CreateSession();
		var store = host.Services.GetRequiredService<ModContentStore>();
		store.Add("test.flasks", "flasks", new ModItemDefinition { Id = FakeItemState.WaterBottle });
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();

		var give = Assert.Single(completion.Suggest("/give @s flasks:wa")).Text;
		var summon = Assert.Single(completion.Suggest("/summon item flasks:wa")).Text;
		Assert.Equal("flasks:waterbottle", give);
		Assert.Equal(give, summon);
		Assert.Equal(give + "{Liquids:", Assert.Single(completion.Suggest("/give @s " + give + "{Li")).Text);
		Assert.Equal("{Liquids:", Assert.Single(completion.Suggest("/summon item " + summon + " player {Li")).Text);
		Assert.Empty(completion.Suggest("/give @s " + give + " "));
		Assert.Contains(completion.Suggest("/summon item " + summon + " "), candidate => candidate.Text == "player");
		Assert.Empty(completion.Suggest("/give @s unknown:waterbottle{Li"));
		Assert.Empty(completion.Suggest("/summon item unknown:waterbottle {Li"));
		Assert.Empty(completion.Suggest("/give @s casualties_unknown:waterbottle "));
		Assert.Empty(completion.Suggest("/summon item casualties_unknown:waterbottle "));

		// A second owner makes the bare game-table key ambiguous, including for an already typed id.
		store.Add("test.other", "other", new ModItemDefinition { Id = FakeItemState.WaterBottle });
		Assert.Empty(completion.Suggest("/give @s flasks:wa"));
		Assert.Empty(completion.Suggest("/summon item other:wa"));
		Assert.Empty(completion.Suggest("/give @s " + give + "{Li"));
		Assert.Empty(completion.Suggest("/summon item other:waterbottle {Li"));
		Assert.Empty(completion.Suggest("/give @s " + give + " "));
		Assert.Empty(completion.Suggest("/summon item " + summon + " "));
		Assert.Empty(completion.Suggest("/give @s waterbottle{Li"));
		Assert.Empty(completion.Suggest("/summon item waterbottle {Li"));
		Assert.Empty(completion.Suggest("/give @s waterbottle "));
		Assert.Empty(completion.Suggest("/summon item waterbottle "));
	}

	[Fact]
	public void TabCompletesNestedValuesAndSeparatorsUntilTheParserAcceptsTheItem()
	{
		var (host, _) = CreateSession();
		var session = new ConsoleInputSession(host.Services.GetRequiredService<ICommandControl>(), host.Services.GetRequiredService<ICommandCompletionSource>());
		session.Open();
		session.SetInput("/give @p waterbottle{Condition:0.5, Li");
		Assert.Equal("Liquids:", Assert.Single(session.LiveSuggestions).DisplayText);
		Assert.True(session.CycleCompletion()); // Liquids:
		Assert.True(session.CycleCompletion()); // [
		Assert.True(session.CycleCompletion()); // {
		Assert.True(session.CycleCompletion()); // LiquidId:
		session.InsertText("'wa");
		Assert.True(session.CycleCompletion());
		Assert.True(session.CycleCompletion()); // ,Amount:
		Assert.Equal("""/give @p waterbottle{Condition:0.5, Liquids:[{LiquidId:"water",Amount:""", session.Input);
		session.InsertText("250f");
		Assert.True(session.CycleCompletion()); // }
		Assert.Contains(session.LiveSuggestions, candidate => candidate.Text.EndsWith(",{"));
		Assert.True(session.CycleCompletion()); // ]
		Assert.DoesNotContain(session.LiveSuggestions, candidate => candidate.Text.EndsWith(",Condition:"));
		session.AcceptSuggestion(Assert.Single(session.LiveSuggestions, candidate => candidate.Text.EndsWith(",Favourited:")));
		Assert.True(session.CycleCompletion()); // true
		Assert.True(session.CycleCompletion()); // }

		Assert.True(ItemGiveParser.TryParse([.. CommandLineTokenizer.Tokenize(session.Input).Skip(1).Select(t => t.Unquoted)], out var request, out var error), error);
		Assert.Equal("""{Condition:0.5d,Liquids:[{LiquidId:"water",Amount:250f}],Favourited:true}""", request.StateText);
	}

	[Theory]
	[InlineData("{Liquids:[", "]")]
	[InlineData("{Favourited:true, ", "}")]
	[InlineData("{Liquids:[{LiquidId:'water', Amount:3},", "]")]
	public void EmptyOrTrailingCommaCanCloseWithoutInventingAnEntry(string text, string closing)
	{
		var schema = FakeItemState.DefinitionSchema(FakeItemState.WaterBottle)!;
		Assert.True(SnbtCompletion.TryFragments(text, schema.Root, out var prefix, out var fragments));
		Assert.Equal(text, prefix);
		Assert.Contains(fragments, fragment => fragment.Text == closing);
	}

	[Theory]
	[InlineData("{Condition:1,Condition:1,")]
	[InlineData("{Condition:,F")]
	[InlineData("{Condition:1e")]
	[InlineData("{Liquids:[{LiquidId:'water'}]")]
	[InlineData("{Liquids:[{LiquidId:'water',Amount:3]")]
	[InlineData("{Favourited:tr,")]
	public void MalformedStateNeverAdvancesToTheNextKey(string text)
	{
		var schema = FakeItemState.DefinitionSchema(FakeItemState.WaterBottle)!;
		SnbtCompletion.TryFragments(text, schema.Root, out _, out var fragments);
		Assert.Empty(fragments);
	}

	[Fact]
	public void NumericStateSuggestions_StopAtInvalidValuesAcrossAllItemCommands()
	{
		var (host, _) = CreateSession();
		var bottle = Item(4101, FakeItemState.WaterBottle, slot: 1);
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(kernel.TrySpawnCarried(HostId, bottle.InstanceId, bottle.ItemId, bottle, out _, out _));
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();

		foreach (var prefix in new[] { "/give @s waterbottle", "/summon item waterbottle player ", "/data merge id 4101 " })
		{
			Assert.Empty(completion.Suggest(prefix + "{Condition:-1"));
			Assert.Empty(completion.Suggest(prefix + "{Condition:-1,F"));
			Assert.Empty(completion.Suggest(prefix + "{Condition:2147483648L"));
			Assert.Empty(completion.Suggest(prefix + "{Condition:1e39d"));
			Assert.Empty(completion.Suggest(prefix + "{Liquids:[{Amount:-0.1f"));
			Assert.Empty(completion.Suggest(prefix + "{Liquids:[{LiquidId:'water',Amount:-1}"));
			Assert.Contains(completion.Suggest(prefix + "{Condition:0"), suggestion => suggestion.DisplayText == ",Favourited:");
			Assert.Contains(completion.Suggest(prefix + "{Liquids:[{LiquidId:'water',Amount:0f"), suggestion => suggestion.DisplayText == "}");
		}

		Assert.Empty(completion.Suggest("/data modify id 4101 Liquids append {LiquidId:'water',Amount:-1"));
		Assert.Empty(completion.Suggest("/give @s largebattery{Components:{BatteryItem:{charge:1e39d"));
		Assert.Contains(completion.Suggest("/give @s largebattery{Components:{BatteryItem:{charge:-1.5"), suggestion => suggestion.DisplayText == ",on:");
	}

	[Theory]
	[InlineData(SaveableFieldKind.Int, "-2147483648", true)]
	[InlineData(SaveableFieldKind.Int, "2147483648L", false)]
	[InlineData(SaveableFieldKind.Int, "2.0", false)]
	[InlineData(SaveableFieldKind.Enum, "2147483647L", true)]
	[InlineData(SaveableFieldKind.Enum, "-2147483649L", false)]
	[InlineData(SaveableFieldKind.Enum, "1f", false)]
	[InlineData(SaveableFieldKind.Float, "-3.4e38d", true)]
	[InlineData(SaveableFieldKind.Float, "-3.5e38d", false)]
	[InlineData(SaveableFieldKind.Float, "2147483648L", false)]
	public void ComponentCompletion_ClosesOnlyWhenTheFieldCanBind(int kind, string literal, bool valid)
	{
		var capture = new CharacterItemMsg
		{
			Components = [new ComponentStateMsg { TypeName = "Meter", Fields = [new ComponentFieldMsg { Name = "reading", Kind = kind }] }],
		};
		var text = "{Condition:1,Favourited:false,Liquids:[],Components:{Meter:{reading:" + literal;
		Assert.True(SnbtCompletion.TryFragments(text, FakeItemState.Schema(capture).Root, out _, out var fragments));
		if (valid)
		{
			Assert.Equal("}", Assert.Single(fragments).Text);
		}
		else
		{
			Assert.Empty(fragments);
		}

		Assert.True(SnbtParser.TryParse(text + "}}}", out var document, out var error), error);
		Assert.Equal(valid, FakeItemState.TryBind(capture, document, out _, out _));
	}

	[Fact]
	public void ShallowMergeRequiresNestedReplacementsButGiveOverlaysFields()
	{
		var schema = FakeItemState.DefinitionSchema(FakeItemState.LargeBattery)!;
		const string text = "{Components:{BatteryItem:{charge:1";
		Assert.True(SnbtCompletion.TryFragments(text, schema.Root, out _, out var give));
		Assert.Contains(give, fragment => fragment.Text == "}");
		Assert.True(SnbtCompletion.TryFragments(text, schema.Root, out _, out var merge, SnbtCompletion.Mode.Merge));
		Assert.Equal(",on:", Assert.Single(merge).Text);
		Assert.True(SnbtCompletion.TryFragments(text + ",on:true}}", schema.Root, out _, out var done, SnbtCompletion.Mode.Merge));
		Assert.Contains(done, fragment => fragment.Text == "}");
	}

	[Fact]
	public void DottedComponentNamesStayOnePathSegment()
	{
		Assert.True(SnbtParser.TryParse("{Components:{'Example.Device':{enabled:true}}}", out var document, out _));
		var component = Assert.Single(ItemDataPathCompletion.Suggest(document, "Components.Exam", false));
		Assert.True(component.IsDataPath);
		Assert.Equal("\"Example.Device\"", component.DisplayText);
		Assert.Equal("Components.\"Example.Device\"", component.Text);
		var field = Assert.Single(ItemDataPathCompletion.Suggest(document, component.Text + ".en", false));
		Assert.Equal("enabled", field.DisplayText);
		Assert.True(NbtPathParser.TryParse(field.Text, out var path, out _));
		Assert.True(SnbtTree.TryResolve(document, path, out var value, out _));
		Assert.Equal(new SnbtBool(true), value);
	}

	[Fact]
	public void QuotedPathsPreserveTheTypedDelimiterAndResolveTheChosenField()
	{
		Assert.True(SnbtParser.TryParse("{Components:{\"Worker's.Device\":{enabled:true}}}", out var document, out _));
		var component = Assert.Single(ItemDataPathCompletion.Suggest(document, "Components.'Wor", false));
		Assert.Equal("Components.'Worker\\'s.Device'", component.Text);
		var field = Assert.Single(ItemDataPathCompletion.Suggest(document, component.Text + ".'en", false));
		Assert.Equal("'enabled'", field.DisplayText);
		Assert.True(NbtPathParser.TryParse(field.Text, out var path, out _));
		Assert.True(SnbtTree.TryResolve(document, path, out var value, out _));
		Assert.Equal(new SnbtBool(true), value);
	}

	[Fact]
	public void CompletingInsideAQuotedComponentKeepsItsDescendants()
	{
		Assert.True(SnbtParser.TryParse("{Components:{'Example.Device':{enabled:true}}}", out var document, out _));
		const string prefix = "/data get id 4101 ";
		const string partial = "Components.'Exam";
		var component = Assert.Single(ItemDataPathCompletion.Suggest(document, partial, false));
		var edit = ConsoleCompletionEdit.For(prefix + partial + "ple.Old'.enabled", prefix.Length + partial.Length, component);
		Assert.Equal(prefix + "Components.'Example.Device'.enabled", edit.Text);
		Assert.Equal(edit.Text.IndexOf(".enabled", StringComparison.Ordinal), edit.Cursor);
	}

	[Theory]
	[InlineData("Components.Exam", "Components.\"Example.Device\".values[0]")]
	[InlineData("Components.'Example.Device'.va", "Components.'Example.Device'.values[0]")]
	[InlineData("Components.'Example\\x2eDevice'.va", "Components.'Example\\x2eDevice'.values[0]")]
	public void RemoveFindsListElementsUnderQuotedComponents(string input, string expected)
	{
		Assert.True(SnbtParser.TryParse("{Components:{'Example.Device':{values:[true]}}}", out var document, out _));
		var choice = Assert.Single(ItemDataPathCompletion.Suggest(document, input, true));
		Assert.Equal(expected, choice.Text);
		Assert.True(NbtPathParser.TryParse(choice.Text, out var path, out _));
		Assert.True(SnbtTree.TryResolve(document, path, out var value, out _));
		Assert.Equal(new SnbtBool(true), value);
	}

	[Fact]
	public void LongPathsShowOnlyTheActiveStepAndInsertTheWholePath()
	{
		const string source = "{Components:{'Example.Storage.TemperatureController':{'level.max':1,'level.min':0}}}";
		const string parent = "Components.\"Example.Storage.TemperatureController\"";
		const string prefix = "/data get id 4101 ";
		Assert.True(SnbtParser.TryParse(source, out var document, out _));
		var fields = ItemDataPathCompletion.Suggest(document, parent + ".level", false);
		Assert.Equal(["\"level.max\"", "\"level.min\""], fields.Select(field => field.DisplayText));
		var line = prefix + parent + ".level";
		foreach (var field in fields)
		{
			Assert.True(field.ResetCycle);
			var edit = ConsoleCompletionEdit.For(line, line.Length, field);
			Assert.Equal(prefix + parent + "." + field.DisplayText, edit.Text);
			Assert.Equal(edit.Text.Length, edit.Cursor);
		}
	}

	[Theory]
	[InlineData("Components.Device", "measurements[0]", "samples[0]")]
	[InlineData("Components.Dev", "Device.measurements[0]", "Device.samples[0]")]
	[InlineData("", "Components.Device.measurements[0]", "Components.Device.samples[0]")]
	public void RemoveLabelsKeepUntypedListNames(string input, string first, string second)
	{
		Assert.True(SnbtParser.TryParse("{Components:{Device:{measurements:[1],samples:[2]}}}", out var document, out _));
		var choices = ItemDataPathCompletion.Suggest(document, input, true);
		Assert.Equal([first, second], choices.Select(choice => choice.DisplayText));
		Assert.Equal(["Components.Device.measurements[0]", "Components.Device.samples[0]"], choices.Select(choice => choice.Text));
	}

	[Fact]
	public void DataOffersRealPathsAndTypeAppropriateOperationsOnly()
	{
		var (host, guest) = CreateSession();
		var bottle = new CharacterItemMsg
		{
			InstanceId = 4101,
			ItemId = FakeItemState.WaterBottle,
			SlotIndex = 1,
			Condition = 1f,
			Liquids = [new LiquidStackMsg { LiquidId = "water", Amount = 250f }],
		};
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(kernel.TrySpawnCarried(HostId, bottle.InstanceId, bottle.ItemId, bottle, out _, out _));
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();
		string[] Words(string args) => [.. completion.Suggest("/data " + args).Select(s => s.Text)];
		CommandSuggestion Choice(string args, string word) => Assert.Single(completion.Suggest("/data " + args), s => s.Text == word);

		Assert.NotEqual(CommandSuggestionHint.None, Choice("get ", "cursor").Hint);
		Assert.NotEqual(CommandSuggestionHint.None, Choice("get @s ", "slot").Hint);
		Assert.NotEqual(CommandSuggestionHint.None, Choice("get i", "id").Hint);
		Assert.NotEqual(CommandSuggestionHint.None, Choice("modify id 4101 Liquids[0] ", "merge").Hint);
		Assert.All(completion.Suggest("/data modify id 4101 Liquids "), s => Assert.NotEqual(CommandSuggestionHint.None, s.Hint));
		Assert.NotEqual(Choice("modify id 4101 Liquids insert ", "0").Hint, Choice("modify id 4101 Liquids insert ", "1").Hint);
		Assert.Equal("item.hint.liquids", Assert.Single(Choice("get id 4101 L", "Liquids").Args));
		var amount = Choice("get id 4101 Liquids.[-1].A", "Liquids.[-1].Amount");
		Assert.Equal(CommandSuggestionHint.KeyedText, amount.Hint);
		Assert.Equal("item.hint.amount", Assert.Single(amount.Args));
		Assert.Contains("Liquids[0]", Words("get id 4101 Liquids["));
		Assert.Equal("[0]", Assert.Single(completion.Suggest("/data get id 4101 Liquids[")).DisplayText);
		Assert.Equal("[-1]", Assert.Single(completion.Suggest("/data remove id 4101 Liquids.[-")).DisplayText);
		Assert.Equal("Amount", Assert.Single(completion.Suggest("/data modify id 4101 Liquids[-1].A")).DisplayText);
		Assert.Contains("Liquids[-1].Amount", Words("get id 4101 Liquids[-1].A"));
		Assert.Contains("Liquids.[-1].Amount", Words("get id 4101 Liquids.[-1].A"));
		Assert.Empty(Words("get id 4101 Liquids[-2]."));
		Assert.Empty(Words("get id 4101 Liquids[]."));
		Assert.Empty(Words("get id 4101 Liquids[1]."));
		Assert.Equal(["Liquids[0]"], Words("remove id 4101 "));
		Assert.Equal(["set"], Words("modify id 4101 Favourited "));
		Assert.Equal(["true", "false"], Words("modify id 4101 Favourited set "));
		Assert.Equal(["set", "merge"], Words("modify id 4101 Liquids[0] "));
		Assert.Equal(["set", "append", "prepend", "insert"], Words("modify id 4101 Liquids "));
		Assert.Equal(["0", "1"], Words("modify id 4101 Liquids insert "));
		Assert.Empty(Words("modify id 4101 Liquids insert 2 {"));
		Assert.Contains("{LiquidId:", Words("modify id 4101 Liquids insert 0 {"));
		Assert.Contains("[{Amount:", Words("modify id 4101 Liquids set [{Am"));
		Assert.Contains("\"water\"", Words("modify id 4101 Liquids[0].LiquidId set wa"));
		Assert.Contains("{", Words("merge id 4101 "));
		Assert.Empty(Words("merge id 4101 extra {"));
		Assert.Empty(Words("modify id 4101 Liquids[5].Amount "));
		Assert.Empty(Words("modify id 4101 Favourited append "));
		Assert.Empty(guest.Services.GetRequiredService<ICommandCompletionSource>().Suggest("/data modify "));
	}
}
