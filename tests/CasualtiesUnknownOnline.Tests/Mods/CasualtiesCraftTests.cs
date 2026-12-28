using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using CasualtiesCraft;
using CasualtiesUnknownOnline.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class CasualtiesCraftTests
{
	private static Dictionary<string, string> Language(string code) =>
		JsonSerializer.Deserialize<Dictionary<string, string>>(Catalog.Read(code + ".json"))!;

	[Theory]
	[InlineData("en")]
	[InlineData("zh")]
	public void EmbeddedContentResolvesEveryNameAndItemSprite(string language)
	{
		var text = Language(language);
		Assert.Equal(Language("en").Keys.Order(), text.Keys.Order());
		Assert.All(text, entry =>
		{
			Assert.StartsWith("casualtiescraft.", entry.Key);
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
		Assert.Equal("plushie", Assert.Single(specs, spec => spec.Disabled).Key);
		var rows = specs.ToDictionary(spec => spec.Key, spec => spec.Build());
		Assert.Equal(26, rows.Values.Count(row => row.IsRepair));
		Assert.Equal(19, rows.Values.Count(row => row.ResultIsLiquid));
		Assert.Equal(943, rows.Values.Sum(row => row.Ingredients.Count));
		Assert.Contains(rows["dryfoliage"].Ingredients, part => part.Quality == "cutting" && !part.DestroyItem);
		Assert.Contains(rows["dryfoliage"].Ingredients, part => part.IsLiquid && part.MinimumCondition == 5f);
		Assert.Contains(rows["alginate"].Ingredients, part => part.IsLiquid && part.Quality == "disinfectant" && part.QualityAmount == 5f);
		Assert.Equal(20f, rows["biochem_by_sap"].ResultCondition);
		Assert.Equal(rows["casualtiescraft_fuel_by_oil"].ResultItemId, rows["casualtiescraft_fuel_by_produce"].ResultItemId);
		var items = Catalog.Rows<ItemSpec>("items.json").Select(item => item.Id).ToHashSet();
		var liquids = Catalog.Liquids(k => k).Select(liquid => liquid.Id).ToHashSet();
		foreach (var row in rows.Values)
		{
			CheckReference(row.ResultItemId, row.ResultIsLiquid);
			foreach (var part in row.Ingredients)
			{
				Assert.NotEqual(part.ItemId.Length == 0, part.Quality.Length == 0);
				CheckReference(part.ItemId, part.IsLiquid);
			}
		}

		void CheckReference(string id, bool liquid)
		{
			if (id.StartsWith(Catalog.Prefix, StringComparison.Ordinal))
			{
				Assert.Contains(id, liquid ? liquids : items);
			}
		}
	}
}
