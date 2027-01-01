using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CasualtiesCraft;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameAdapter.Content;
using CasualtiesUnknownOnline.RecursiveCrafting.Core.Crafting;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using ModelRecipe = CasualtiesUnknownOnline.RecursiveCrafting.Core.Crafting.CraftRecipe;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

/// <summary>
/// The crafting-quality label contract across the three content providers: a mod
/// item's declared qualities must reach the field the game's own recipe matcher
/// reads (<c>ItemInfo.qualities</c> via <c>Item.GetQualityThatMeetsCriteria</c>),
/// a label the game could not match must be refused at bind, and a recipe
/// ingredient whose label no provider in ITS OWN direction can satisfy must be
/// refused instead of injected as a recipe that can never be crafted — the game's
/// matcher is direction-selected (an item ingredient is matched against item
/// qualities, a liquid one against liquid qualities) and amount-aware. The test
/// project never compile-references GameAdapter, so the whole contract is driven
/// reflectively.
/// </summary>
[Collection(GameAssemblyCollection.Name)]
[Trait("Category", "Integration")]
public class CraftingQualityLabelTests(NativeLiquids nativeLiquids)
{
	private const string ItemProviderType = "CasualtiesUnknownOnline.GameAdapter.Content.GameAdapterItemContentProvider";
	private const string RecipeProviderType = "CasualtiesUnknownOnline.GameAdapter.Content.GameAdapterRecipeContentProvider";
	private const string LiquidProviderType = "CasualtiesUnknownOnline.GameAdapter.Content.GameAdapterLiquidContentProvider";
	private const string QualitySourceType = "CasualtiesUnknownOnline.GameAdapter.Content.ICraftingQualitySource";

	private static object CreateItemProvider() => CreateProvider(ItemProviderType, []);

	private static object CreateLiquidProvider() => CreateProvider(LiquidProviderType, []);

	private static object CreateRecipeProvider(params object[] qualitySources)
	{
		var sourceType = GameAssemblyHost.Adapter.GetType(QualitySourceType, throwOnError: true)!;
		var sources = Array.CreateInstance(sourceType, qualitySources.Length);
		for (var i = 0; i < qualitySources.Length; i++)
		{
			sources.SetValue(qualitySources[i], i);
		}

		return CreateProvider(RecipeProviderType, [sources]);
	}

	private static object CreateProvider(string typeName, object[] extraArguments)
	{
		var providerType = GameAssemblyHost.Adapter.GetType(typeName, throwOnError: true)!;
		var loggerType = typeof(NullLogger<>).MakeGenericType(providerType);
		var logger = loggerType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
			?? loggerType.GetField("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
			?? throw new InvalidOperationException("NullLogger.Instance not found.");
		return GameAdapterProviderFactory.Create(providerType, logger, extraArguments);
	}

	private static bool TryBind(object provider, IModContentDefinition definition, string? contentNamespace = "mymod")
	{
		var bind = provider.GetType().GetMethod(
			"TryBind", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("TryBind not found.");
		var registration = new ModContentRegistration("mod.a", definition, contentNamespace);
		return (bool)bind.Invoke(provider, [registration])!;
	}

	private static void InvokeUpdate(object provider)
	{
		var update = provider.GetType().GetMethod(
			"Update", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("Update not found.");
		update.Invoke(provider, null);
	}

	/// <summary>
	/// The three tables the providers read, plus the locale the liquid provider
	/// writes on injection. <c>Item.GlobalItems</c> and <c>Recipes.recipes</c> are
	/// built together by <c>WorldGeneration.Awake</c> (items first) and
	/// <c>Liquids.Registry</c>'s only assignment is its own static constructor, so
	/// a real session always has all three by the time a recipe is built; this test
	/// builds them the same way so the providers see the composition they see in
	/// game. <c>Locale.currentLang</c> is installed because the provider's first
	/// locale step is <c>Locale.LoadLanguage()</c>, which reads Unity's data path
	/// and throws outside the game — the game's own <c>Language()</c> builds every
	/// dictionary the provider touches.
	/// </summary>
	private static void PrepareGameTables()
	{
		SetStaticField("Item", "GlobalItems", NewGameTable("ItemInfo"));
		SetStaticField("Liquids", "Registry", NewGameTable("LiquidType"));
		SetStaticField("Recipes", "recipes", NewGameList("Recipe"));
		SetStaticField("Locale", "currentLang", Activator.CreateInstance(GameType("Language"))!);
	}

	private static void AddVanillaItem(string id, params (string Id, float Amount)[] qualities)
	{
		var info = Activator.CreateInstance(GameType("ItemInfo"))!;
		info.GetType().GetField("qualities")!.SetValue(info, BuildQualityList(qualities));
		((IDictionary)GetStaticField("Item", "GlobalItems"))[id] = info;
	}

	private static void AddVanillaLiquid(string id, params (string Id, float Amount)[] qualities)
	{
		var liquid = Activator.CreateInstance(GameType("LiquidType"))!;
		liquid.GetType().GetField("qualities")!.SetValue(liquid, BuildQualityList(qualities));
		((IDictionary)GetStaticField("Liquids", "Registry"))[id] = liquid;
	}

	private static object BuildQualityList((string Id, float Amount)[] qualities)
	{
		var qualityType = GameType("CraftingQuality");
		var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(qualityType))!;
		foreach (var quality in qualities)
		{
			list.Add(Activator.CreateInstance(qualityType, [quality.Id, quality.Amount])!);
		}

		return list;
	}

	private static IList GetQualities(string tableTypeName, string tableField, string id)
	{
		var entry = ((IDictionary)GetStaticField(tableTypeName, tableField))[id]!;
		return (IList)entry.GetType().GetField("qualities")!.GetValue(entry)!;
	}

	private static IList GetItemQualities(string id) => GetQualities("Item", "GlobalItems", id);

	private static IList GetLiquidQualities(string id) => GetQualities("Liquids", "Registry", id);

	private static IList GetInjectedRecipes() => (IList)GetStaticField("Recipes", "recipes");

	private static List<string> GetInjectedResultIds() =>
		[.. GetInjectedRecipes().Cast<object>().Select(RecipeResultId)];

	/// <summary>
	/// The game's own match, not a re-read of the DTO: the matcher answers with the
	/// quality it accepted (null when none does), asking <c>q.amount &gt;=
	/// target.amount</c>.
	/// </summary>
	private static object? MatchQuality(string qualityId, float amount, IList qualities)
	{
		var target = Activator.CreateInstance(GameType("CraftingQuality"), [qualityId, amount])!;
		var match = GameType("Item").GetMethod(
			"GetQualityThatMeetsCriteria", BindingFlags.Public | BindingFlags.Static)!;
		return match.Invoke(null, [target, qualities]);
	}

	private static string QualityId(object quality) =>
		(string?)quality.GetType().GetField("id")!.GetValue(quality) ?? string.Empty;

	private static float QualityAmount(object quality) =>
		(float)quality.GetType().GetField("amount")!.GetValue(quality)!;

	private static string RecipeResultId(object recipe)
	{
		var result = recipe.GetType().GetField("result")!.GetValue(recipe)!;
		return (string?)result.GetType().GetField("id")!.GetValue(result) ?? string.Empty;
	}

	private static ModItemDefinition ItemWithQuality(string id, string qualityId, float amount) => new()
	{
		Id = id,
		DisplayName = "Mod weave",
		Qualities = [new ModCraftingQuality { Id = qualityId, Amount = amount }]
	};

	private static ModRecipeDefinition RecipeByQuality(
		string id,
		string resultItemId,
		string qualityId,
		float amount = 1f,
		bool isLiquid = false) => new()
		{
			Id = id,
			ResultItemId = resultItemId,
			Ingredients = [new ModRecipeIngredient { Quality = qualityId, QualityAmount = amount, IsLiquid = isLiquid }]
		};

	private static Type GameType(string name) =>
		GameAssemblyHost.ResolveType(name) ?? throw new InvalidOperationException($"{name} not found in the game assembly.");

	private static object GetStaticField(string typeName, string fieldName) =>
		GameType(typeName).GetField(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!
			.GetValue(null)!;

	private static void SetStaticField(string typeName, string fieldName, object value) =>
		GameType(typeName).GetField(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!
			.SetValue(null, value);

	private static object NewGameTable(string elementTypeName)
	{
		var dictionaryType = typeof(Dictionary<,>).MakeGenericType(typeof(string), GameType(elementTypeName));
		return Activator.CreateInstance(dictionaryType)!;
	}

	private static object NewGameList(string elementTypeName)
	{
		var listType = typeof(List<>).MakeGenericType(GameType(elementTypeName));
		return Activator.CreateInstance(listType)!;
	}

	[Fact]
	public void ItemQualities_SatisfyTheVanillaRecipeMatcher()
	{
		var provider = CreateItemProvider();
		Assert.True(TryBind(provider, ItemWithQuality("custom_weave", "casualties_unknown:dressing", 2f)));
		Assert.True(TryBind(provider, ItemWithQuality("custom_bundle", "mymod:material", 0f)));

		PrepareGameTables();
		InvokeUpdate(provider);

		var weave = GetItemQualities("custom_weave");
		Assert.Single(weave);
		Assert.Equal("dressing", QualityId(weave[0]!));
		Assert.Equal(2f, QualityAmount(weave[0]!));

		var accepted = MatchQuality("dressing", 1f, weave);
		Assert.NotNull(accepted);
		Assert.Equal(2f, QualityAmount(accepted!));
		Assert.Null(MatchQuality("rippable", 1f, weave));

		// A non-positive declared amount is normalised to 1, the same rule the
		// liquid provider applies, so the label is still matchable.
		var bundle = GetItemQualities("custom_bundle");
		Assert.Equal(1f, QualityAmount(bundle[0]!));
		Assert.NotNull(MatchQuality("mymod:material", 1f, bundle));
	}

	[Fact]
	public void TryBind_RefusesAQualityLabelThatIsNotCanonical()
	{
		var provider = CreateItemProvider();

		Assert.False(TryBind(provider, ItemWithQuality("bare", "rippable", 1f)));
		Assert.True(TryBind(provider, ItemWithQuality("native", "casualties_unknown:rippable", 1f)));
		Assert.True(TryBind(provider, ItemWithQuality("namespaced", "mymod:material", 1f)));
		Assert.False(TryBind(provider, ItemWithQuality("underscored", "a1_b2", 1f)));

		// Everything the game's ordinal comparison could never match.
		Assert.False(TryBind(provider, ItemWithQuality("empty", string.Empty, 1f)));
		Assert.False(TryBind(provider, ItemWithQuality("padded", " rippable", 1f)));
		Assert.False(TryBind(provider, ItemWithQuality("upper_bare", "Rippable", 1f)));
		Assert.False(TryBind(provider, ItemWithQuality("upper_namespaced", "mymod:Material", 1f)));
		Assert.False(TryBind(provider, ItemWithQuality("two_separators", "mymod:sub:material", 1f)));
		Assert.False(TryBind(provider, ItemWithQuality("no_path", "mymod:", 1f)));
		Assert.False(TryBind(provider, ItemWithQuality("no_namespace", ":material", 1f)));
		Assert.False(TryBind(provider, ItemWithQuality("spaced_path", "mymod:mat erial", 1f)));
	}

	[Fact]
	public void LiquidQualities_AreValidatedAndMaterialized()
	{
		var provider = CreateLiquidProvider();
		Assert.False(TryBind(provider, new ModLiquidDefinition
		{
			Id = "bad_native",
			Qualities = [new ModCraftingQuality { Id = "blood" }]
		}));
		Assert.True(TryBind(provider, new ModLiquidDefinition
		{
			Id = "custom_solvent",
			DisplayName = "Mod solvent",
			Qualities = [new ModCraftingQuality { Id = "mymod:solvent", Amount = 0f }]
		}));
		Assert.False(TryBind(provider, new ModLiquidDefinition
		{
			Id = "bad_solvent",
			Qualities = [new ModCraftingQuality { Id = "mymod:Solvent" }]
		}));

		PrepareGameTables();
		InvokeUpdate(provider);

		// The same label rule and the same amount normalisation as the item side.
		var qualities = GetLiquidQualities("custom_solvent");
		Assert.Single(qualities);
		Assert.Equal("mymod:solvent", QualityId(qualities[0]!));
		Assert.Equal(1f, QualityAmount(qualities[0]!));
	}

	[Fact]
	public void TryBind_TreatsAnExplicitNullQualityListAsNoQualities()
	{
		var itemProvider = CreateItemProvider();
		Assert.True(TryBind(itemProvider, new ModItemDefinition
		{
			Id = "no_qualities",
			DisplayName = "Plain",
			Qualities = null!
		}));

		var liquidProvider = CreateLiquidProvider();
		Assert.True(TryBind(liquidProvider, new ModLiquidDefinition
		{
			Id = "no_qualities_liquid",
			DisplayName = "Plain liquid",
			Qualities = null!
		}));

		// A recipe with no ingredients is refused for that reason, not with the
		// binder's logged exception.
		var recipeProvider = CreateRecipeProvider();
		Assert.False(TryBind(recipeProvider, new ModRecipeDefinition
		{
			Id = "no_ingredients",
			ResultItemId = "casualties_unknown:log",
			Ingredients = null!
		}));
	}

	[Fact]
	public void NaturalLootPreservesNativeOrderAndOnlyExcludesActualInjections()
	{
		var saved = GetStaticField("Liquids", "Registry");
		var language = GetStaticField("Locale", "currentLang");
		try
		{
			SetStaticField("Liquids", "Registry", NewGameTable("LiquidType"));
			SetStaticField("Locale", "currentLang", Activator.CreateInstance(GameType("Language"))!);
			var provider = CreateLiquidProvider();
			var registry = (IDictionary)GetStaticField("Liquids", "Registry");
			IDictionary Pool() => (IDictionary)provider.GetType()
				.GetMethod("NaturalLootPool", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(provider, null)!;
			AddVanillaLiquid("water");
			AddVanillaLiquid("fuel");
			AddVanillaLiquid("milk");
			Assert.Same(registry, Pool());
			foreach (var spec in Catalog.Liquids(id => id, new BloodReserve()))
			{
				Assert.True(TryBind(provider, spec, Catalog.ModId));
			}
			Assert.True(TryBind(provider, new ModLiquidDefinition { Id = "tonic", DisplayName = "Tonic" }, "sample"));
			InvokeUpdate(provider);
			Assert.Equal(["water", "fuel", "milk"], Pool().Keys.Cast<string>());
			Assert.True(registry.Contains("blueblood"));
			Assert.True(registry.Contains("concentratednutrientsolution"));
			Assert.True(registry.Contains("tonic"));
			AddVanillaLiquid("blueblood");
			Assert.Equal(["water", "fuel", "milk", "blueblood"], Pool().Keys.Cast<string>());
			SetStaticField("Liquids", "Registry", NewGameTable("LiquidType"));
			AddVanillaLiquid("water");
			InvokeUpdate(provider);
			Assert.Equal(["water"], Pool().Keys.Cast<string>());
		}
		finally
		{
			SetStaticField("Liquids", "Registry", saved);
			SetStaticField("Locale", "currentLang", language);
		}
	}

	[Fact]
	public void CasualtiesCraftBindsEveryRecipeAgainstTheNativeItemLiquidAndRecipeTables()
	{
		var fields = new[] { ("Item", "GlobalItems"), ("Liquids", "Registry"), ("Recipes", "recipes"),
			("Locale", "currentLang"), ("ItemLootPool", "pool") };
		var saved = fields.Select(pair => GetStaticField(pair.Item1, pair.Item2)).ToArray();
		try
		{
			PrepareGameTables();
			nativeLiquids.Populate((IDictionary)GetStaticField("Liquids", "Registry"));
			GameType("Item").GetMethod("SetupItems")!.Invoke(null, null);
			GameType("Recipes").GetMethod("SetUpRecipes")!.Invoke(null, null);
			var native = GetInjectedRecipes().Count;
			Assert.True(((IDictionary)GetStaticField("Liquids", "Registry")).Contains("biochem"), "Missing native biochemical fluid.");
			Assert.True(((IDictionary)GetStaticField("Item", "GlobalItems")).Contains("dryfoliage"), "Missing native dry foliage.");
			var nativeLiquidIds = ((IDictionary)GetStaticField("Liquids", "Registry")).Keys.Cast<string>().ToArray();
			var liquidProvider = CreateLiquidProvider();
			var itemProvider = CreateProvider(ItemProviderType, [new ModItemEffectStore(), new FakeSessionControl(), liquidProvider]);
			var recipeProvider = CreateRecipeProvider(itemProvider, liquidProvider);

			var reserve = new BloodReserve();
			foreach (var liquid in Catalog.Liquids(key => key, reserve))
			{
				Assert.True(TryBind(liquidProvider, liquid, Catalog.ModId), liquid.Id);
			}
			InvokeUpdate(liquidProvider);
			var blood = (GameAdapterLiquidContentProvider)liquidProvider;
			Assert.Equal(nativeLiquidIds, blood.NaturalLootPool().Keys);
			Assert.Equal("", blood.LocalBloodId());
			reserve.Infuse(2500f);
			Assert.Equal("casualties_craft:blueblood", blood.LocalBloodId());
			foreach (var row in Catalog.Rows<ItemSpec>("items.json"))
			{
				var item = row.Build(key => key, true);
				item.TemplateId = ""; // No Unity resource loader in the test host.
				Assert.True(TryBind(itemProvider, item, Catalog.ModId), row.Id);
			}
			InvokeUpdate(itemProvider);
			var recipes = Catalog.Rows<RecipeSpec>("recipes.json");
			foreach (var spec in recipes)
			{
				Assert.True(TryBind(recipeProvider, spec.Build(), Catalog.ModId), spec.Key);
			}
			InvokeUpdate(recipeProvider);
			var results = GetInjectedResultIds().Skip(native).ToArray();
			Assert.Equal(recipes.Select(spec => spec.Result.Split(':')[1]), results);
			InvokeUpdate(recipeProvider);
			Assert.Equal(native + 138, GetInjectedRecipes().Count);
			Assert.NotNull(MatchQuality("casualties_craft:precisioncrafting", 40f, GetItemQualities("precisionworkbench")));
			Assert.NotNull(MatchQuality("blood", 1f, GetLiquidQualities("blueblood")));
			AssertScrapLoop();
			AddVanillaLiquid("blueblood");
			Assert.Equal("", blood.LocalBloodId());
		}
		finally
		{
			for (var i = 0; i < fields.Length; i++)
			{
				SetStaticField(fields[i].Item1, fields[i].Item2, saved[i]);
			}
		}
	}

	private static void AssertScrapLoop()
	{
		const string assemblyName = "CasualtiesUnknownOnline.RecursiveCrafting";
		var type = Assembly.Load(assemblyName).GetType(assemblyName + ".GameCraftingTable", throwOnError: true)!;
		var rows = (IEnumerable)type.GetMethod("ReadRecipes", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null)!;
		var recipes = rows.Cast<object>().Select(row => row.GetType()
			.GetProperty("Recipe", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(row))
			.OfType<ModelRecipe>().ToArray();
		var pack = Assert.Single(recipes, recipe => recipe.ResultItemId == "scrapcube");
		var unpack = Assert.Single(recipes, recipe => recipe.ResultItemId == "scrapmetal");
		Assert.Equal(0.9f, unpack.ResultCondition);
		var fluid = new CraftStack("bottle", 1, 1, [], false, new Dictionary<string, float> { ["biochem"] = 10 });
		var cube = new CraftStack("scrapcube", 1, 1);
		Assert.Equal(CraftReachability.Unreachable, CraftChainResolver.Resolve(pack, recipes, [fluid]).Reachability);
		Assert.Equal(CraftReachability.Unreachable, CraftChainResolver.Resolve(unpack, recipes, [fluid]).Reachability);
		Assert.Equal(CraftReachability.Now, CraftChainResolver.Resolve(unpack, recipes, [cube]).Reachability);
		Assert.Equal(CraftReachability.Now, CraftChainResolver.Resolve(pack, recipes, [new CraftStack("scrapmetal", 1, 0.9f), fluid]).Reachability);
		var full = new ModelRecipe("test.full", "test", [new CraftIngredient("scrapmetal", totalCondition: 1)]);
		Assert.Equal(CraftReachability.Unreachable, CraftChainResolver.Resolve(full, recipes, [cube, fluid]).Reachability);
	}

	private sealed class ControlledRecipe : IModRecipeDefinition, IModRecipeAccess
	{
		public string Kind => ModContentKind.Recipe;
		public string Id => "recipe.controlled";
		public int SchemaVersion => 1;
		public string ResultItemId => "casualties_unknown:plank";
		public bool ResultIsLiquid => false;
		public int ResultAmount => 1;
		public float ResultCondition => 0.9f;
		public bool DontDrainResultLiquid => false;
		public int Intelligence => 6;
		public string Category => ModRecipeCategory.Materials;
		public bool IsRepair => false;
		public List<IModRecipeIngredient> Ingredients { get; } = [new ModRecipeIngredient { ItemId = "casualties_unknown:log" }];
		public bool Enabled { get; set; }
		public bool AlwaysVisible => true;
		public bool ExcludeFromRandomBlueprints => true;
		public bool StartsCrafted => true;
	}

	[Fact]
	public void TogglingAccessKeepsTheRowIndexAndCraftHistoryUntilTheTableIsRebuilt()
	{
		var provider = CreateRecipeProvider();
		var declaration = new ControlledRecipe();
		Assert.True(TryBind(provider, declaration));
		for (var generation = 0; generation < 2; generation++)
		{
			PrepareGameTables();
			AddVanillaItem("log");
			AddVanillaItem("plank");
			InvokeUpdate(provider);
			var recipe = Assert.Single(GetInjectedRecipes())!;
			var access = Assert.IsAssignableFrom<IModRecipeAccess>(recipe);
			Assert.False(access.Enabled);
			Assert.True(access.ExcludeFromRandomBlueprints);
			Assert.True((bool)recipe.GetType().GetField("hasMadeBefore")!.GetValue(recipe)!);
			recipe.GetType().GetField("hasMadeBefore")!.SetValue(recipe, false);
			foreach (var enabled in new[] { true, false })
			{
				declaration.Enabled = enabled;
				InvokeUpdate(provider);
				Assert.Equal(enabled, access.Enabled);
				Assert.Same(recipe, Assert.Single(GetInjectedRecipes()));
				Assert.Equal(0, recipe.GetType().GetField("index")!.GetValue(recipe));
				Assert.False((bool)recipe.GetType().GetField("hasMadeBefore")!.GetValue(recipe)!);
			}
		}
	}

	[Fact]
	public void DistinctOwnersCanDeclareTheSameRecipePathAndInvalidatedInputsAreRefused()
	{
		PrepareGameTables();
		AddVanillaItem("log");
		AddVanillaItem("plank");
		AddVanillaItem("beam");
		var provider = CreateRecipeProvider();
		var first = new ModRecipeDefinition
		{
			Id = "recipe.cut",
			ResultItemId = "casualties_unknown:plank",
			Ingredients = [new ModRecipeIngredient { ItemId = "casualties_unknown:log" }]
		};
		var second = new ModRecipeDefinition
		{
			Id = first.Id,
			ResultItemId = "casualties_unknown:beam",
			Ingredients = first.Ingredients
		};
		var changed = new ModRecipeDefinition
		{
			Id = "recipe.changed",
			ResultItemId = "casualties_unknown:log",
			Ingredients = first.Ingredients
		};

		Assert.True(TryBind(provider, first, "one"));
		Assert.True(TryBind(provider, second, "two"));
		Assert.True(TryBind(provider, changed));
		changed.ResultItemId = "log";
		InvokeUpdate(provider);
		InvokeUpdate(provider);
		Assert.Equal(new[] { "plank", "beam" }, GetInjectedResultIds());
	}

	[Fact]
	public void RecipeReferencesResolveOnlyAgainstTheActualOwnerAndKind()
	{
		var items = CreateItemProvider();
		var liquids = CreateLiquidProvider();
		var recipes = CreateRecipeProvider(items, liquids);
		PrepareGameTables();
		AddVanillaItem("wood");
		AddVanillaLiquid("water");
		Assert.True(TryBind(items, new ModItemDefinition { Id = "arrow" }, "craft"));
		Assert.True(TryBind(items, ItemWithQuality("wood", "craft:missing", 1f), "craft"));
		Assert.True(TryBind(items, new ModItemDefinition { Id = "legacy" }, null));
		Assert.True(TryBind(liquids, new ModLiquidDefinition { Id = "water" }, "chem"));
		Assert.True(TryBind(liquids, new ModLiquidDefinition { Id = "fuel" }, "chem"));
		InvokeUpdate(liquids);
		InvokeUpdate(items);

		void Add(string key, string result, string input, bool fluid = false, bool outputFluid = false)
		{
			Assert.True(TryBind(recipes, new ModRecipeDefinition
			{
				Id = key,
				ResultItemId = result,
				ResultIsLiquid = outputFluid,
				Ingredients = [new ModRecipeIngredient { ItemId = input, IsLiquid = fluid }]
			}));
		}

		Add("make", "craft:arrow", "casualties_unknown:wood");
		Add("mix", "chem:fuel", "casualties_unknown:water", true, true);
		Add("burn", "casualties_unknown:wood", "chem:fuel", true);
		Assert.True(TryBind(recipes, RecipeByQuality("shadowed.label", "craft:arrow", "craft:missing")));
		Add("legacy", "casualties_unknown:legacy", "craft:arrow");
		Add("shadowed.liquid", "chem:water", "craft:arrow", false, true);
		Add("wrong.owner", "another:arrow", "craft:arrow");
		Add("wrong.input", "casualties_unknown:wood", "other:wood");
		Add("shadowed", "craft:wood", "craft:arrow");
		Add("false.builtin", "casualties_unknown:arrow", "craft:arrow");
		Add("wrong.kind", "craft:arrow", "chem:fuel");
		Add("wrong.fluid", "craft:arrow", "other:fuel", true);
		Add("false.builtin.liquid", "casualties_unknown:fuel", "craft:arrow", false, true);
		InvokeUpdate(recipes);

		Assert.Equal(new[] { "arrow", "fuel", "wood" }, GetInjectedResultIds());
		Assert.Equal(new[] { "wood", "water", "fuel" }, GetInjectedRecipes().Cast<object>().Select(row =>
		{
			var ingredient = Assert.Single((IList)row.GetType().GetField("items")!.GetValue(row)!)!;
			return (string)ingredient.GetType().GetField("specificId")!.GetValue(ingredient)!;
		}));
	}

	[Fact]
	public void Recipe_IsRefusedWhenNoProviderInItsOwnDirectionCarriesTheLabel()
	{
		var itemProvider = CreateItemProvider();
		Assert.True(TryBind(itemProvider, ItemWithQuality("custom_weave", "mymod:material", 1f)));
		Assert.True(TryBind(itemProvider, new ModItemDefinition { Id = "custom_plain", DisplayName = "Plain" }));

		var recipeProvider = CreateRecipeProvider(itemProvider);
		Assert.True(TryBind(recipeProvider, RecipeByQuality("weavable", "mymod:custom_weave", "mymod:material")));
		Assert.True(TryBind(recipeProvider, RecipeByQuality("dead", "mymod:custom_plain", "mymod:absent")));

		PrepareGameTables();
		InvokeUpdate(itemProvider);
		InvokeUpdate(recipeProvider);

		Assert.Equal(new[] { "custom_weave" }, GetInjectedResultIds());
	}

	[Fact]
	public void Recipe_IsInjectedFromAModDeclarationBeforeTheItemIsMaterialized()
	{
		// The source-first order, isolated: the mod item is bound but NEVER
		// injected into the table, so nothing but the provider's own declaration
		// can answer for its label.
		var itemProvider = CreateItemProvider();
		Assert.True(TryBind(itemProvider, ItemWithQuality("custom_weave", "mymod:material", 1f)));

		var recipeProvider = CreateRecipeProvider(itemProvider);
		Assert.True(TryBind(recipeProvider, RecipeByQuality("weavable", "casualties_unknown:log", "mymod:material")));

		PrepareGameTables();
		AddVanillaItem("log");
		InvokeUpdate(recipeProvider);

		Assert.Equal(new[] { "log" }, GetInjectedResultIds());
	}

	[Fact]
	public void Recipe_IsInjectedFromAModLiquidDeclarationBeforeTheLiquidIsMaterialized()
	{
		// The load-bearing half of the source-first order: the liquid provider is
		// registered AFTER the recipe provider, so a liquid bound in this frame is
		// still missing from Liquids.Registry when the recipe is built.
		var liquidProvider = CreateLiquidProvider();
		Assert.True(TryBind(liquidProvider, new ModLiquidDefinition
		{
			Id = "custom_solvent",
			Qualities = [new ModCraftingQuality { Id = "mymod:solvent", Amount = 0.5f }]
		}));

		var recipeProvider = CreateRecipeProvider(liquidProvider);
		Assert.True(TryBind(recipeProvider, RecipeByQuality("solvent_recipe", "casualties_unknown:log", "mymod:solvent", 0f, isLiquid: true)));

		PrepareGameTables();
		AddVanillaItem("log");
		InvokeUpdate(recipeProvider);

		Assert.Equal(new[] { "log" }, GetInjectedResultIds());
	}

	[Fact]
	public void Recipe_IsInjectedWhenAVanillaItemProvidesItsQuality()
	{
		var recipeProvider = CreateRecipeProvider();
		Assert.True(TryBind(recipeProvider, RecipeByQuality("choppable", "casualties_unknown:log", "casualties_unknown:cutting", 4f)));
		Assert.True(TryBind(recipeProvider, RecipeByQuality("unprovided", "casualties_unknown:log", "casualties_unknown:flogiston")));

		PrepareGameTables();
		AddVanillaItem("log", ("cutting", 200f));
		InvokeUpdate(recipeProvider);

		Assert.Equal(new[] { "log" }, GetInjectedResultIds());
	}

	[Fact]
	public void Recipe_IsInjectedWhenAVanillaLiquidProvidesItsQuality()
	{
		var recipeProvider = CreateRecipeProvider();
		Assert.True(TryBind(recipeProvider, RecipeByQuality("drinkable", "casualties_unknown:log", "casualties_unknown:water", 50f, isLiquid: true)));
		Assert.True(TryBind(recipeProvider, RecipeByQuality("unprovided", "casualties_unknown:plank", "casualties_unknown:flogiston", 50f, isLiquid: true)));

		PrepareGameTables();
		AddVanillaItem("log");
		AddVanillaItem("plank");
		AddVanillaLiquid("cleanwater", ("water", 0.5f));
		InvokeUpdate(recipeProvider);

		// Nothing but the liquid table carries 'water', so the liquid half of the
		// vocabulary is what injected this recipe.
		Assert.Equal(new[] { "log" }, GetInjectedResultIds());
	}

	[Fact]
	public void Recipe_IsRefusedWhenTheLabelComesFromTheOtherDirection()
	{
		// The matcher is direction-selected: an item ingredient is matched against
		// item qualities and a liquid one against liquid qualities, and the two
		// vanilla vocabularies do not overlap. Each recipe below finds its label in
		// the OTHER direction's table only, so neither can ever be crafted.
		var recipeProvider = CreateRecipeProvider();
		Assert.True(TryBind(recipeProvider, RecipeByQuality("item_asking_for_water", "casualties_unknown:log", "casualties_unknown:water")));
		Assert.True(TryBind(recipeProvider, RecipeByQuality("liquid_asking_for_cutting", "casualties_unknown:plank", "casualties_unknown:cutting", 1f, isLiquid: true)));

		PrepareGameTables();
		AddVanillaItem("log", ("cutting", 200f));
		AddVanillaItem("plank");
		AddVanillaLiquid("cleanwater", ("water", 0.5f));
		InvokeUpdate(recipeProvider);

		Assert.Empty(GetInjectedResultIds());
	}

	[Fact]
	public void Recipe_IsRefusedWhenNoProviderReachesItsAmount()
	{
		// The matcher asks `q.amount >= target.amount` against a FIXED declared
		// amount in the item direction, so presence alone is not matchability.
		var itemProvider = CreateItemProvider();
		Assert.True(TryBind(itemProvider, ItemWithQuality("custom_weave", "mymod:material", 1f)));

		var recipeProvider = CreateRecipeProvider(itemProvider);
		Assert.True(TryBind(recipeProvider, RecipeByQuality("reachable", "casualties_unknown:log", "mymod:material", 1f)));
		Assert.True(TryBind(recipeProvider, RecipeByQuality("mod_short", "casualties_unknown:plank", "mymod:material", 5f)));
		Assert.True(TryBind(recipeProvider, RecipeByQuality("vanilla_short", "casualties_unknown:beam", "casualties_unknown:cutting", 4f)));

		PrepareGameTables();
		AddVanillaItem("log");
		AddVanillaItem("plank");
		AddVanillaItem("beam");
		AddVanillaItem("axe", ("cutting", 1f));
		InvokeUpdate(itemProvider);
		InvokeUpdate(recipeProvider);

		Assert.Equal(new[] { "log" }, GetInjectedResultIds());
	}
}
