using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

/// <summary>
/// The <c>/summon</c> HOST half through the real console, the real session and the production composition root:
/// the verb asks the scene seam for the position, the seam summons the object and reports it through the family's
/// own landed path (<see cref="FakeWorldSummon"/> documents which one), and the answer names what was created and
/// where. The <c>item</c> type word is Minecraft's shape — the type first, the definition its argument — and the
/// item entity it makes goes through the same creation port and the same world-item creation the give ladder's
/// drop uses (pinned at the adapter by <c>WorldSummonContractGateTests</c>; this suite pins the console/service).
///
/// <para>
/// The permission cases and the member's request/answer path are
/// <see cref="CommandConsoleMemberWorldSummonTests"/>'s. The scene seam's own half — instantiation, the real
/// prefab tables, and the classification the seam performs against them — is the Game Adapter's and has no test
/// host: <see cref="FakeWorldSummon"/> replaces that whole half, the production sentences and port calls are
/// pinned by <c>WorldSummonContractGateTests</c>, and the acceptance batch reads the real materialization live.
/// </para>
/// </summary>
[Trait("Category", "Integration")]
public class CommandConsoleWorldSummonTests
{
	[Fact]
	public void EntityGroupAcceptsOwnedIdsAndRejectsForeignAddresses()
	{
		var (host, summon) = CreateSummonSession();
		Assert.Contains("Summoned beartrap", Run(host, "/summon entity casualties_unknown:beartrap player"));
		Assert.Contains("Summoned medcrate", Run(host, "/summon entity medcrate"));
		Assert.DoesNotContain("Summoned", Run(host, "/summon entity other:beartrap player"));
		Assert.DoesNotContain("Summoned", Run(host, "/summon entity"));
		Assert.Equal(2, summon.Attempts.Count);
		Assert.Equal(2, Registry(host).Entries.Count);
	}

	[Fact]
	public void Host_SummonsAnEntity_ReportsTheCreationAndAnswersThePosition()
	{
		var (host, summon) = CreateSummonSession();

		var answer = Run(host, "/summon beartrap player");

		Assert.Equal("player-1001: Summoned beartrap at (1.0, 2.0).", answer);
		var creation = Assert.Single(Registry(host).Entries);
		Assert.Equal("beartrap", creation.Id);
		Assert.Equal(1f, creation.Position.X);
		Assert.Equal(2f, creation.Position.Y);
		Assert.Equal(WorldSummonAnchor.Player, summon.LastAnchor);
	}

	/// <summary>The pointer is the native default, so an invocation with no position is aimed where the player points.</summary>
	[Fact]
	public void Host_SummonsWithNoPosition_AtThePointer()
	{
		var (host, summon) = CreateSummonSession();

		var answer = Run(host, "/summon medcrate");

		Assert.Equal("player-1001: Summoned medcrate at (10.0, 20.0).", answer);
		Assert.Equal(WorldSummonAnchor.Cursor, summon.LastAnchor);
	}

	[Fact]
	public void Host_SummonsAtALiteralPoint()
	{
		var (host, summon) = CreateSummonSession();

		var answer = Run(host, "/summon medcrate 12.5,-3");

		Assert.Equal("player-1001: Summoned medcrate at (12.5, -3.0).", answer);
		Assert.Null(summon.LastAnchor); // a typed point is not a keyword
	}

	/// <summary>The item type word: the definition is the type's argument, and the result is a world item entity.</summary>
	[Fact]
	public void Host_SummonsAnItemEntity_WritesTheWorldRowAndAnswersItsInstanceId()
	{
		var (host, summon) = CreateSummonSession();

		var answer = Run(host, "/summon item bandage player");

		var item = Assert.Single(summon.CreatedItems);
		Assert.Equal($"player-1001: Summoned bandage (#{item.InstanceId}) at (1.0, 2.0).", answer);
		Assert.True(WorldItems(host).IsWorldItemRegistered(item.InstanceId));
		var row = Kernel(host).FindItem(item.InstanceId);
		Assert.NotNull(row);
		Assert.Equal(ItemLocationKind.World, row!.Value.Location.Kind);
		Assert.Equal(1f, row.Value.Data.Condition);
	}

	/// <summary>The item's state is bound BEFORE the creation (the give's rule): the row and the answer name the state the object really carries.</summary>
	[Fact]
	public void Host_SummonsAnItemEntityWithState_AppliesItBeforeTheCreation()
	{
		var (host, summon) = CreateSummonSession();

		var answer = Run(host, "/summon item bandage player {Condition:0.25f}");

		var item = Assert.Single(summon.CreatedItems);
		Assert.Equal(0.25f, item.Condition);
		// The state is its own PART of the answer (`summon.answer.state`), so it reads as its own line after the sentence that named the creation.
		Assert.Contains($"Summoned bandage (#{item.InstanceId}) at (1.0, 2.0)", answer);
		Assert.Contains("Its state: {Condition:0.25f,", answer);
		Assert.Equal(0.25f, Kernel(host).FindItem(item.InstanceId)!.Value.Data.Condition);
	}

	/// <summary>
	/// What both VERBS' ANSWERS share: one canonical document for one state text. The give to a full body answers
	/// through its drop rung and the summon through its own seam, and each answer names the document its creation
	/// bound. This is the console/service half — the shape of the two answers. That both verbs reach the SAME
	/// adapter creation (and so cannot materialize an item differently) is pinned by
	/// <c>WorldSummonContractGateTests</c>, because the adapter is not compiled into this suite; the live item
	/// entities are acceptance rows 3 and 5.
	/// </summary>
	[Fact]
	public void ASummonedItemEntity_AndAGivenDrop_PrintTheSameCanonicalStateDocument()
	{
		var (host, summon) = CreateSummonSession();
		Characters(host).SaveCharacterData(GuestId, Snapshot(GuestId, conscious: true,
			Item(4100, "backpack", slot: 0), Item(4101, "bandage", slot: 1), Item(4102, "knife", slot: 2),
			Item(4103, "bandage", slot: 3), Item(4104, "bandage", slot: 4), Item(4105, "bandage", slot: 5)));

		var given = Run(host, "/give @a[id=2001] bandage{Condition:0.25f}");
		var summoned = Run(host, "/summon item bandage player {Condition:0.25f}");

		// Both answers carry the canonical state document, each behind its own catalogue sentence (`give.answer.state` for the give, the summon's own
		// wording for the summon), so the comparison starts at the document itself: the first `{`.
		Assert.Contains("{Condition:0.25f,", given);
		Assert.Contains("{Condition:0.25f,", summoned);
		var givenDoc = given.Substring(given.IndexOf('{'));
		var summonedDoc = summoned.Substring(summoned.IndexOf('{'));
		Assert.Equal(givenDoc, summonedDoc);
		Assert.Single(summon.CreatedItems);
	}

	[Fact]
	public void BuiltInItemAddressesResolveToBareKeysForInventoryAndWorldState()
	{
		var (host, summon) = CreateSummonSession();
		Characters(host).SaveHostCharacterData(Snapshot(HostId, conscious: true));

		Run(host, "/give @s casualties_unknown:waterbottle{Condition:0.25f}");
		Run(host, "/summon item CASUALTIES_UNKNOWN:WaterBottle player {Condition:0.5f}");

		var carried = Assert.Single(Characters(host).GetHostCharacterData()!.Items);
		var loose = Assert.Single(summon.CreatedItems);
		Assert.Equal(FakeItemState.WaterBottle, carried.ItemId);
		Assert.Equal(FakeItemState.WaterBottle, loose.ItemId);
		Assert.Equal(0.25f, Kernel(host).FindItem(carried.InstanceId)!.Value.Data.Condition);
		Assert.Equal(0.5f, Kernel(host).FindItem(loose.InstanceId)!.Value.Data.Condition);
	}

	[Theory]
	[InlineData("flasks")]
	[InlineData("cu")]
	public void Host_GivesAndSummonsTheAdvertisedModItem_WithTheSameBareGameId(string owner)
	{
		var (host, summon) = CreateSummonSession();
		var grant = Assert.IsType<FakeItemGrantSource>(host.Services.GetRequiredService<IItemGrantSource>());
		Characters(host).SaveHostCharacterData(Snapshot(HostId, conscious: true));
		host.Services.GetRequiredService<ModContentStore>().Add("test.flasks", owner, new ModItemDefinition { Id = FakeItemState.WaterBottle });
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();
		var id = Assert.Single(completion.Suggest($"/give @s {owner}:wa")).Text;
		Assert.Equal($"{owner}:waterbottle", id);

		Run(host, "/give @s " + id + "{Condition:0.25f}");
		Run(host, "/summon item " + id + " player {Condition:0.5f}");

		Assert.Equal(FakeItemState.WaterBottle, Assert.Single(grant.Attempts));
		Assert.Equal(FakeItemState.WaterBottle, Assert.Single(summon.Attempts).PrefabId);
		var carried = Assert.Single(Characters(host).GetHostCharacterData()!.Items);
		var loose = Assert.Single(summon.CreatedItems);
		Assert.Equal(FakeItemState.WaterBottle, carried.ItemId);
		Assert.Equal(FakeItemState.WaterBottle, loose.ItemId);
		var carriedRow = Kernel(host).FindItem(carried.InstanceId)!.Value;
		var looseRow = Kernel(host).FindItem(loose.InstanceId)!.Value;
		Assert.Equal(FakeItemState.WaterBottle, carriedRow.Identity.DefinitionId);
		Assert.Equal(FakeItemState.WaterBottle, looseRow.Identity.DefinitionId);
		Assert.Equal(0.25f, carriedRow.Data.Condition);
		Assert.Equal(0.5f, looseRow.Data.Condition);
	}

	[Theory]
	[InlineData("unknown:waterbottle", false)]
	[InlineData("casualties_unknown:waterbottle", false)]
	[InlineData("flasks:waterbottle", true)]
	[InlineData("other:waterbottle", true)]
	[InlineData("waterbottle", true)]
	public void Host_NeverCreatesAnItemFromAnUnknownOrAmbiguousModAddress(string id, bool duplicate)
	{
		var (host, summon) = CreateSummonSession();
		var grant = Assert.IsType<FakeItemGrantSource>(host.Services.GetRequiredService<IItemGrantSource>());
		Characters(host).SaveHostCharacterData(Snapshot(HostId, conscious: true));
		var store = host.Services.GetRequiredService<ModContentStore>();
		store.Add("test.flasks", "flasks", new ModItemDefinition { Id = FakeItemState.WaterBottle });
		if (duplicate)
		{
			store.Add("test.other", "other", new ModItemDefinition { Id = FakeItemState.WaterBottle });
		}

		Assert.Contains(id, Run(host, "/give @s " + id));
		Assert.Contains(id, Run(host, "/summon item " + id + " player"));

		Assert.Empty(grant.Attempts);
		Assert.Empty(summon.Attempts);
		Assert.Empty(Characters(host).GetHostCharacterData()!.Items);
		Assert.Empty(WorldItems(host).GetWorldItemsForDiagnostics());
	}

	[Fact]
	public void Host_SummonsAnAnimal_IsAcknowledgedByKeyAndNotRecordedAsAMaterializableCreation()
	{
		var (host, _) = CreateSummonSession();

		var answer = Run(host, "/summon spider player");

		Assert.Equal("player-1001: Summoned spider at (1.0, 2.0).", answer);
		Assert.Equal(0, Registry(host).Count);
		Assert.Equal(1, Registry(host).AnimalCount);
	}

	[Fact]
	public void Host_SummonsAPrefabTheBuildDoesNotKnow_IsRefusedByName()
	{
		var (host, summon) = CreateSummonSession();

		var answer = Run(host, "/summon notanprefab");

		// The refusal is a keyed answer now: the catalogue's sentence, not the "Refused: <host's English>" wrapper.
		Assert.Contains("Unknown world entity 'notanprefab'", answer);
		Assert.Equal(0, Registry(host).Count);
		Assert.Empty(WorldItems(host).GetWorldItemsForDiagnostics());
		Assert.Equal(("notanprefab", WorldSummonKind.Entity, ""), Assert.Single(summon.Attempts));
	}

	/// <summary>
	/// The type word is enforced, not guessed: a bare item id is refused with the spelling that works, and
	/// <c>item</c> with an entity prefab is refused by name — before anything is created either way.
	/// </summary>
	[Fact]
	public void Host_SummonsAnItemDefinitionWithoutTheItemWord_IsRefusedWithTheSpelling()
	{
		var (host, summon) = CreateSummonSession();

		var answer = Run(host, "/summon bandage player");

		Assert.Contains("is an item definition, so it is summoned as a loose item entity: /summon item bandage", answer);
		Assert.Empty(summon.CreatedItems);
		Assert.Empty(WorldItems(host).GetWorldItemsForDiagnostics());
	}

	[Fact]
	public void Host_SummonsAnEntityPrefabWithTheItemWord_IsRefusedByName()
	{
		var (host, summon) = CreateSummonSession();

		var answer = Run(host, "/summon item beartrap player");

		Assert.Contains("'beartrap' is not an item. For a world entity, use /summon entity beartrap.", answer);
		Assert.Empty(summon.CreatedItems);
		Assert.Equal(0, Registry(host).Count);
	}

	[Fact]
	public void Host_SummonsAnEntityWithAState_IsRefusedBeforeAnythingIsCreated()
	{
		var (host, _) = CreateSummonSession();

		var answer = Run(host, "/summon beartrap player {Condition:0.5f}");

		Assert.Contains("takes no state argument", answer);
		Assert.Equal(0, Registry(host).Count);
	}

	/// <summary>The scene's own refusal ("no world", "no body") is answered where the verb was typed, and nothing is created or sent.</summary>
	[Fact]
	public void Host_SummonWhenThePositionCannotBeResolved_IsRefusedByName()
	{
		var (host, summon) = CreateSummonSession();
		summon.AnchorRefusal = "this client is not in a world, so there is no layer to create anything in.";

		var answer = Run(host, "/summon item bandage player");

		// The refusal is the catalogue's own sentence now (`summon.answer.refused_not_in_world`), not a "Refused: <host's English>" wrapper.
		Assert.Contains("This client is not in a world, so there is no layer to create anything in.", answer);
		Assert.Empty(summon.Attempts);
		Assert.Empty(WorldItems(host).GetWorldItemsForDiagnostics());
	}

	/// <summary>The host's own standing is the online switch: neither the cheat switch nor a roster entry gates the host's own console.</summary>
	[Fact]
	public void Host_SummonsWhileTheMemberSwitchIsClosed()
	{
		var (host, _) = CreateSummonSession(memberCheatSwitch: false);

		var answer = Run(host, "/summon beartrap player");

		Assert.StartsWith("player-1001: Summoned beartrap", answer);
		Assert.Equal(1, Registry(host).Count);
	}

	[Theory]
	[InlineData("/summon", "Usage:")]
	[InlineData("/summon item", "/summon item <itemId>")]
	[InlineData("/summon beartrap nowhere", "'nowhere' is not a position")]
	[InlineData("/summon bandage{Condition:0.5f}", "The state is its own argument")]
	[InlineData("/summon beartrap player {Condition:0.5f} extra", "Usage:")]
	public void MalformedSummon_IsRefusedWithItsOwnSentence(string line, string expected)
	{
		var (host, summon) = CreateSummonSession();

		var answer = Run(host, line);

		Assert.Contains(expected, answer);
		Assert.Empty(summon.Attempts);
		Assert.Equal(0, Registry(host).Count);
	}

	[Theory]
	[InlineData("en", "'broken:' is not a namespaced ID. Use namespace:path, e.g. casualties_unknown:bandage.")]
	[InlineData("zh", "“broken:”不是有效的物品 ID。请使用“命名空间:物品名”格式，例如 casualties_unknown:bandage。")]
	public void MalformedItemAddressesSuggestTheBuiltInExampleInTheReadersLanguage(string language, string correction)
	{
		var (host, summon) = CreateSummonSession(language: language);
		var console = host.Services.GetRequiredService<ICommandControl>();
		foreach (var line in new[] { "/give @s broken:", "/summon item broken:" })
		{
			Assert.Contains(correction, Run(host, line));
			Assert.Equal(ConsoleLineKind.Error, console.Lines[^1].Kind);
		}

		Assert.Empty(Assert.IsType<FakeItemGrantSource>(host.Services.GetRequiredService<IItemGrantSource>()).Attempts);
		Assert.Empty(summon.Attempts);
	}

	private static (TestNode Host, FakeWorldSummon Summon) CreateSummonSession(bool memberCheatSwitch = false, string language = "en")
	{
		var rules = new MutableOptionsMonitor<HostRulesOptions>(
			new HostRulesOptions { AllowMemberCheatVerbs = memberCheatSwitch });
		var (host, _) = CreateSession(services =>
		{
			services.Replace(ServiceDescriptor.Singleton<IWorldSummon>(p => new FakeWorldSummon(
				p.GetRequiredService<IItemControl>(),
				p.GetRequiredService<IWorldControl>(),
				p.GetRequiredService<ISessionControl>())));
			// The give verb's creation port is the fixture's own too: the equivalence case compares the state the
			// two verbs bind, and both must come from the same table and the same bind.
			services.Replace(ServiceDescriptor.Singleton<IItemGrantSource>(new FakeItemGrantSource()));
			services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<HostRulesOptions>>(rules));
			services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<LocalizationOptions>>(
				new MutableOptionsMonitor<LocalizationOptions>(new() { Language = language })));
		});

		return (host, (FakeWorldSummon)host.Services.GetRequiredService<IWorldSummon>());
	}

	private static RuntimeEntityRegistry Registry(TestNode node) =>
		node.Services.GetRequiredService<RuntimeEntityRegistry>();

	private static ICharacterDataControl Characters(TestNode node) =>
		node.Services.GetRequiredService<ICharacterDataControl>();

	private static ItemService WorldItems(TestNode node) =>
		node.Services.GetRequiredService<ItemService>();

	private static ItemKernelAuthority Kernel(TestNode node) =>
		node.Services.GetRequiredService<ItemKernelAuthority>();

	/// <summary>
	/// Runs one console line and answers with EVERY line it printed, joined: a summon answer is more than one line (the created object, then the item's
	/// state as a second part), and a test that read only the last line would miss the first.
	/// </summary>
	private static string Run(TestNode node, string line)
	{
		var console = node.Services.GetRequiredService<ICommandControl>();
		var before = console.Lines.Count;
		Assert.True(console.TryExecute(line), $"'{line}' was not accepted by the console");
		var text = "";
		for (var i = before; i < console.Lines.Count; i++)
		{
			text = text.Length == 0 ? console.Lines[i].Text : text + "\n" + console.Lines[i].Text;
		}

		return text;
	}
}
