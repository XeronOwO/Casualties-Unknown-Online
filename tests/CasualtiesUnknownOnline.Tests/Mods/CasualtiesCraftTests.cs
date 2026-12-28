using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using CasualtiesCraft;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class CasualtiesCraftTests
{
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

		var liquids = Catalog.Liquids(k => text[k]).ToArray();
		var buildings = Catalog.Buildings(k => text[k]).ToArray();
		Assert.Equal(3, liquids.Length);
		Assert.Equal(3, buildings.Length);
		var ids = new HashSet<string>();
		foreach (var entry in items.Cast<IModContentDefinition>().Concat(liquids).Concat(buildings)
			.Concat(Catalog.Rows<RecipeSpec>("recipes.json").Select(recipe => recipe.Build())))
		{
			Assert.True(ContentId.IsValidPath(entry.Id), entry.Id);
			Assert.True(ids.Add(entry.Id), entry.Id);
		}

		void CheckSprite(string path)
		{
			Assert.True(ModSprite.TryParseEmbedded(path, out var name, out _));
			Assert.Contains(name, art);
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
		var liquids = Catalog.Liquids(k => k).Select(liquid => liquid.Id).ToHashSet();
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
