using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using CasualtiesCraft;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class CasualtiesCraftTests
{
	internal static void Install(IServiceCollection services)
	{
		TestNode.UseMods(services, typeof(Catalog).Assembly);
		var root = Path.Combine(TestScratch.Root, $"craft-{Guid.NewGuid():N}");
		services.AddSingleton(new ModConfigurationStore(root, NullLogger<ModConfigurationStore>.Instance));
	}

	[Fact]
	public void BothPeersRegisterTheVesselActionsWithoutTreatingFuelAsADrink()
	{
		var (host, guest) = TestNode.CreatePair(1001, 2001, 9001, Install);
		using (host)
		using (guest)
		{
			foreach (var node in new[] { host, guest })
			{
				var actions = node.Services.GetRequiredService<ModItemEffectStore>();
				var items = node.Services.GetRequiredService<ModService>().Entries.Select(row => row.Definition)
					.OfType<ModItemDefinition>().ToDictionary(row => row.Id);
				Check("transparentsyringe", ModVesselActions.Inject, false, true);
				Check("quantitativeinjector", ModVesselActions.DrawBlood | ModVesselActions.Inject, true, true);
				Check("transparentspraybottle", ModVesselActions.ApplyToLimb, false, true);
				Check("smallmedicinebottle", ModVesselActions.Drink, true, false);
				Check("makeshiftwaterjug", ModVesselActions.Drink, true, false);
				Check("fueldispenser", ModVesselActions.None, true, false);
				Check("liquidmaterialpack", ModVesselActions.None, false, false);
				Check("cleantowel", ModVesselActions.None, true, false);
				Check("wirecutter", ModVesselActions.None, true, false);
				Check("electricmachete", ModVesselActions.None, true, true);
				Check("woodbuildingpack", ModVesselActions.None, true, false);
				Check("plasticexplosivepack", ModVesselActions.None, true, false);
				Check("makeshiftbow", ModVesselActions.None, true, false);
				Check("metalbow", ModVesselActions.None, true, false);
				Check("titaniumbow", ModVesselActions.None, true, false);

				void Check(string id, ModVesselActions kind, bool inventory, bool limb)
				{
					Assert.Equal(kind, items[id].VesselActions);
					Assert.Equal(inventory, actions.FindUse(id) != null);
					Assert.Equal(limb, actions.FindLimbUse(id) != null);
				}
			}
		}
	}

	[Fact]
	public void InstalledPeersDiscoverEveryRowAndOnlyShareHostChoices()
	{
		var (host, guest) = TestNode.CreatePair(1001, 2001, 9001, Install);
		using (host)
		using (guest)
		{
			var hostContent = host.Services.GetRequiredService<ModService>().Entries;
			var guestContent = guest.Services.GetRequiredService<ModService>().Entries;
			Assert.Equal(188, hostContent.Count);
			Assert.Equal(5, hostContent.Count(row => row.Definition is IModMoodleDefinition));
			Assert.All(hostContent, row => Assert.Equal(Catalog.ModId, row.ModId));
			Assert.Equal(hostContent.Select(e => e.Definition.Id), guestContent.Select(e => e.Definition.Id));
			var recipes = guestContent.Select(e => e.Definition).OfType<IModRecipeAccess>().ToArray();
			Assert.Equal(138, recipes.Length);
			Assert.Equal(7, recipes.Count(recipe => !recipe.Enabled));
			Assert.Equal(11, recipes.Count(recipe => recipe.ExcludeFromRandomBlueprints));
			Assert.Equal(25, recipes.Count(recipe => recipe.StartsCrafted));
			var hostStore = host.Services.GetRequiredService<ModConfigurationStore>();
			var guestStore = guest.Services.GetRequiredService<ModConfigurationStore>();
			var owner = Assert.Single(hostStore.Mods);
			var member = Assert.Single(guestStore.Mods);
			Assert.Equal(2, owner.Render(ModSettingScope.Local).Count());
			Assert.Equal(7, hostStore.Snapshot().Count);
			Assert.All(member.Render(ModSettingScope.Rule), view => Assert.Empty(view.Actions));
			var rowId = "recipe.scrapmetal";
			var scrap = (IModRecipeAccess)guestContent.Single(row => row.Definition.Id == rowId).Definition;
			Assert.True(scrap.Enabled);
			var category = owner.Render(ModSettingScope.Rule).Single(view => view.Actions.Keys.Any(k => k.EndsWith(".materials", StringComparison.Ordinal)));
			var expand = Assert.Single(category.Actions);
			expand.Value(new OnlineUiIntent(OnlineUiIntentKind.ControlInvoked, expand.Key));
			var click = owner.Render(ModSettingScope.Rule).SelectMany(view => view.Actions)
				.Single(pair => pair.Key.EndsWith("casualties_craft:" + rowId, StringComparison.Ordinal));
			click.Value(new OnlineUiIntent(OnlineUiIntentKind.ControlToggled, click.Key, Flag: false));
			host.Update();
			Assert.False(scrap.Enabled);
			Assert.Equal(8, recipes.Count(recipe => !recipe.Enabled));
			Assert.DoesNotContain(member.Render(ModSettingScope.Rule).SelectMany(view => view.Rows).SelectMany(row => row.Elements),
				element => element.Text.Contains("-scrapmetal", StringComparison.Ordinal));
			guest.Steam.FireLobbyLeft(9001);
			Assert.True(scrap.Enabled);
		}
	}

	[Fact]
	public void AllRecipeSwitchesStayIndependentAcrossRestartsAndSurgeryAccessIsPersonal()
	{
		var root = Path.Combine(TestScratch.Root, $"rules-{Guid.NewGuid():N}");
		TestNode Open() => TestNode.Create(1001, new FakeNetwork(), new FakeSteamService(1001), pumpFirstFrame: true,
			extraRegistrations: services =>
			{
				TestNode.UseMods(services, typeof(Catalog).Assembly);
				services.AddSingleton(new ModConfigurationStore(root, NullLogger<ModConfigurationStore>.Instance));
			});

		using (var node = Open())
		{
			var service = node.Services.GetRequiredService<ModService>();
			var mod = Assert.IsType<CasualtiesCraftMod>(Assert.Single(service.LoadedMods));
			var rules = node.Services.GetRequiredService<ModConfigurationStore>();
			var options = Assert.Single(rules.Mods);
			var definitions = service.Entries.Select(entry => entry.Definition).OfType<IModRecipeAccess>().ToArray();
			Assert.Equal(0ul, mod.Context.GameState.PvpActivationId);
			Assert.False(mod.ArrowSelfHarm.Value);
			Assert.False(mod.UnrestrictedLoading.Value);
			Assert.True(mod.ReorderWearables.Value);
			Assert.True(mod.ReorderWearables.TrySet(false));
			mod.SurgeryUnlocked = true;
			Assert.Equal(137, definitions.Count(recipe => recipe.Enabled));
			var switches = 0;
			foreach (var view in options.Render(ModSettingScope.Rule).Where(v => v.Rows.Count == 2))
			{
				var expand = Assert.Single(view.Actions);
				expand.Value(new OnlineUiIntent(OnlineUiIntentKind.ControlInvoked, expand.Key));
			}
			foreach (var pair in options.Render(ModSettingScope.Rule).SelectMany(v => v.Actions)
				.Where(pair => pair.Key.Contains(Catalog.ModId + ":recipe.", StringComparison.Ordinal)))
			{
				var enabled = switches++ % 2 == 0;
				pair.Value(new OnlineUiIntent(OnlineUiIntentKind.ControlToggled, pair.Key, Flag: enabled));
				var key = pair.Key.Substring(pair.Key.LastIndexOf(':') + 1);
				var changed = service.Entries.Single(row => row.Definition.Id == key);
				Assert.Equal(enabled, ((IModRecipeAccess)changed.Definition).Enabled);
				Assert.All(rules.Snapshot(), rule => Assert.InRange(rule.Value.Length, 1, 512));
			}
			Assert.Equal(138, switches);
			Assert.Equal(69, definitions.Count(recipe => recipe.Enabled));
			var materials = (IModSetting<string>)options.Entries.Single(e => e.Key == "Recipes.materials");
			foreach (var invalid in new[] { "", "-scrapmetal,scrapmetal", "+arrow", "-not_a_recipe", "scrapmetal" })
			{
				Assert.False(materials.TrySet(invalid));
			}
		}

		using var reopened = Open();
		var restored = reopened.Services.GetRequiredService<ModService>();
		var current = Assert.IsType<CasualtiesCraftMod>(Assert.Single(restored.LoadedMods));
		Assert.False(current.ReorderWearables.Value);
		Assert.False(current.SurgeryUnlocked);
		current.SurgeryUnlocked = true;
		Assert.Equal(69, restored.Entries.Count(entry => entry.Definition is IModRecipeAccess { Enabled: true }));
		Assert.Single(Directory.GetFiles(root, "*.cfg", SearchOption.AllDirectories));
	}

	private static Dictionary<string, string> Language(string code) =>
		JsonSerializer.Deserialize<Dictionary<string, string>>(Catalog.Read(code + ".json"))!;

	[Fact]
	public void DeclarationsUseLocalPathsAndRecipesUseFullyQualifiedReferences()
	{
		var items = Catalog.Rows<ItemSpec>("items.json").Select(row => row.Build(k => k, true)).ToArray();
		var arrow = Assert.Single(items, item => item.Id == "arrow");
		var entry = new ModContentRegistration(Catalog.ModId, arrow, Catalog.ModId);
		Assert.True(entry.TryGetCanonicalId(out var address));
		Assert.Equal("casualties_craft:arrow", address.ToString());
		var recipes = Catalog.Rows<RecipeSpec>("recipes.json").Select(row => row.Build()).ToArray();
		Assert.Contains(recipes, row => row.Id == "recipe.arrow" && row.ResultItemId == address.ToString());
		Assert.Contains(recipes, row => row.Ingredients.Any(part => part.ItemId == "casualties_craft:precisioncomponent"));
		Assert.Contains(recipes, row => row.Ingredients.Any(part => part.IsLiquid && part.ItemId == "casualties_craft:fuel"));
		Assert.Contains(recipes, row => row.Ingredients.Any(part => part.Quality == "casualties_craft:crafting"));
		Assert.Contains(recipes, row => row.ResultItemId == "casualties_unknown:dryfoliage"
			&& row.Ingredients.Any(part => part.ItemId == "casualties_unknown:woodscraps"));
		var dispenser = Catalog.Rows<ItemSpec>("items.json").Single(item => item.Id == "fueldispenser");
		Assert.Equal("casualties_craft:fuel", dispenser.Build(k => k, false).InitialLiquidId);
		foreach (var data in new[] { "items.json", "recipes.json" })
		{
			Assert.DoesNotContain("casualtiescraft_", Catalog.Read(data));
		}
	}

	[Theory]
	[InlineData("arrow")]
	[InlineData("recipe.arrow")]
	[InlineData("other:recipe.arrow")]
	[InlineData("casualties_unknown:recipe.arrow")]
	[InlineData("casualties_craft:arrow")]
	[InlineData("casualties_craft:recipe.")]
	[InlineData("casualties_craft:recipe.Arrow")]
	public void RecipeKeysMustIdentifyThisModsOwnRecipes(string key)
	{
		Assert.Throws<InvalidDataException>(() => new RecipeSpec { Key = key }.Build());
	}

	[Theory]
	[InlineData("en")]
	[InlineData("zh")]
	public void EmbeddedContentResolvesEveryNameAndItemSprite(string language)
	{
		var text = Language(language);
		Assert.Equal(Language("en").Keys.Order(), text.Keys.Order());
		Assert.All(text, entry =>
		{
			Assert.StartsWith("casualties_craft.", entry.Key);
			Assert.False(string.IsNullOrWhiteSpace(entry.Value));
		});

		var assembly = typeof(Catalog).Assembly;
		var art = assembly.GetManifestResourceNames().Where(name => name.EndsWith(".png", StringComparison.Ordinal)).ToHashSet();
		Assert.Equal(62, art.Count);
		foreach (var name in art)
		{
			using var stream = assembly.GetManifestResourceStream(name);
			Span<byte> header = new byte[8];
			stream!.ReadExactly(header);
			Assert.True(header.SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }));
		}

		var items = Catalog.Rows<ItemSpec>("items.json").Select(item => item.Build(k => text[k], true)).ToList();
		Assert.Equal(39, items.Count);
		Assert.Equal(9, items.Count(item => item.Wearable != null));
		Assert.Equal(5, items.Count(item => item.Container != null));
		Assert.Equal(7, items.Count(item => item.Battery != null));
		Assert.Equal(11, items.Count(item => item.DropSources != ModItemDropSource.None));
		Assert.Equal(2, items.Count(item => item.SpawnFrequency == 5));
		Assert.Equal(9, items.Count(item => item.SpawnFrequency == 2));
		Assert.All(items.SelectMany(item => item.Qualities), q => Assert.True(ModContentPolicy.TryReference(q.Id, out _)));
		foreach (var item in items)
		{
			var visual = Assert.IsType<ModItemVisual>(item.Visual);
			CheckSprite(visual.BaseSpritePath);
			foreach (var other in visual.MultiWornSprites.Select(limb => limb.SpritePath)
				.Append(visual.WornSpritePath).Append(visual.LiquidMaskPath).Where(path => path != ""))
			{
				CheckSprite(other);
			}
		}

		var reserve = new BloodReserve();
		CheckSprite(reserve.WallSprite);
		var liquids = Catalog.Liquids(k => text[k], reserve).ToArray();
		var buildings = Catalog.Buildings(k => text[k]).ToArray();
		Assert.Equal(3, liquids.Length);
		Assert.All(liquids.SelectMany(liquid => liquid.Qualities), q => Assert.True(ModContentPolicy.TryReference(q.Id, out _)));
		Assert.Equal(3, buildings.Length);
		Assert.All(buildings, building =>
		{
			Assert.Empty(building.TemplateId);
			CheckSprite(building.SpritePath);
			Assert.Equal(building.Id == "plasticexplosive", building.Solid);
			Assert.Equal(ModBuildingGenerationStyle.None, building.GenerationStyle);
		});
		var ids = new HashSet<string>();
		foreach (var entry in items.Cast<IModContentDefinition>().Concat(liquids).Concat(buildings)
			.Concat(Catalog.Rows<RecipeSpec>("recipes.json").Select(recipe => recipe.Build())))
		{
			Assert.True(ContentId.IsValidPath(entry.Id), entry.Id);
			Assert.True(ids.Add(entry.Id), entry.Id);
		}

		void CheckSprite(string path)
		{
			Assert.True(ModSprite.TryParseEmbedded(path, out var name, out var pixelsPerUnit));
			Assert.Contains(name, art);
			Assert.Equal(8, pixelsPerUnit);
		}
	}

	[Fact]
	public void AlternateOutputsRetainedToolsAndProgressionSurviveExpansion()
	{
		var specs = Catalog.Rows<RecipeSpec>("recipes.json");
		Assert.Equal(138, specs.Length);
		Assert.Equal(25, specs.Count(spec => spec.Known));
		Assert.Equal(6, specs.Count(spec => spec.Surgery));
		Assert.Equal(10, specs.Where(spec => spec.ExcludeBlueprint).Select(spec => spec.Result).Distinct().Count());
		Assert.Equal("casualties_craft:recipe.plushie", Assert.Single(specs, spec => spec.Disabled).Key);
		var rows = specs.ToDictionary(spec => spec.Key, spec => spec.Build());
		foreach (var (key, recipe) in rows)
		{
			Assert.Equal(key, Catalog.ModId + ":" + recipe.Id);
		}

		var unpack = rows["casualties_craft:recipe.scrapmetal"];
		Assert.Equal("casualties_unknown:scrapmetal", unpack.ResultItemId);
		Assert.Equal(0.9f, unpack.ResultCondition);
		Assert.Equal("casualties_unknown:scrapcube", Assert.Single(unpack.Ingredients).ItemId);
		var arrow = rows["casualties_craft:recipe.arrow"];
		Assert.Equal(new[] { 0.9f, 0f, 0f, 10f }, arrow.Ingredients.Select(part => part.MinimumCondition));
		Assert.Equal(26, rows.Values.Count(row => row.IsRepair));
		Assert.Equal(19, rows.Values.Count(row => row.ResultIsLiquid));
		Assert.Equal(943, rows.Values.Sum(row => row.Ingredients.Count));
		var slots = rows.Values.SelectMany(row => row.Ingredients).ToArray();
		Assert.Equal(758, slots.Count(part => part.MinimumCondition == 0f));
		Assert.Equal(57, slots.Count(part => part.MinimumCondition == 0.9f));
		Assert.Contains(rows["casualties_craft:recipe.dryfoliage"].Ingredients, part => part.Quality == "casualties_unknown:cutting" && !part.DestroyItem);
		Assert.Contains(rows["casualties_craft:recipe.dryfoliage"].Ingredients, part => part.IsLiquid && part.MinimumCondition == 5f);
		Assert.Contains(rows["casualties_craft:recipe.alginate"].Ingredients, part => part.IsLiquid && part.Quality == "casualties_unknown:disinfectant" && part.QualityAmount == 5f);
		Assert.Equal(20f, rows["casualties_craft:recipe.biochem_by_sap"].ResultCondition);
		Assert.Equal(rows["casualties_craft:recipe.fuel_by_oil"].ResultItemId, rows["casualties_craft:recipe.fuel_by_produce"].ResultItemId);
		var items = Catalog.Rows<ItemSpec>("items.json").Select(item => item.Id).ToHashSet();
		var liquids = Catalog.Liquids(k => k, new BloodReserve()).Select(liquid => liquid.Id).ToHashSet();
		var referencedItems = new HashSet<string>();
		var referencedLiquids = new HashSet<string>();
		foreach (var row in rows.Values)
		{
			CheckReference(row.ResultItemId, row.ResultIsLiquid);
			foreach (var part in row.Ingredients)
			{
				Assert.NotEqual(part.ItemId.Length == 0, part.Quality.Length == 0);
				if (part.Quality.Length > 0)
				{
					Assert.Equal(part.Quality, ContentId.Parse(part.Quality).ToString());
					continue;
				}

				CheckReference(part.ItemId, part.IsLiquid);
			}
		}

		Assert.Equal(38, referencedItems.Count);
		Assert.True(liquids.SetEquals(referencedLiquids));

		void CheckReference(string id, bool liquid)
		{
			var address = ContentId.Parse(id);
			Assert.Equal(id, address.ToString());
			if (address.IsBuiltIn)
			{
				Assert.DoesNotContain(address.Path, liquid ? liquids : items);
				return;
			}

			Assert.Equal(Catalog.ModId, address.Namespace);
			Assert.Contains(address.Path, liquid ? liquids : items);
			(liquid ? referencedLiquids : referencedItems).Add(address.Path);
		}
	}
}
