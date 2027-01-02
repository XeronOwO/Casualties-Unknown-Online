using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

internal static class Catalog
{
	internal const string ModId = "casualties_craft";
	internal const string Domain = ModId + ".";

	// The source art uses the game's eight-pixel world grid, including wearable layers and masks.
	internal static string WorldSprite(string name) => ModSprite.Embedded(name, pixelsPerUnit: 8);

	internal static string Read(string name)
	{
		using var stream = typeof(Catalog).Assembly.GetManifestResourceStream(name)
			?? throw new InvalidDataException($"Missing CasualtiesCraft resource {name}.");
		using var reader = new StreamReader(stream);
		return reader.ReadToEnd();
	}

	internal static T[] Rows<T>(string name) =>
		JsonSerializer.Deserialize<T[]>(Read(name), new JsonSerializerOptions
		{
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		}) ?? throw new InvalidDataException($"Empty CasualtiesCraft resource {name}.");

	internal static string Key(string group, string id) => Domain + group + "." + id;

	internal static List<IModCraftingQuality> Qualities(Dictionary<string, float> qualities) =>
		[.. qualities.Select(entry => new ModCraftingQuality { Id = entry.Key, Amount = entry.Value })];

	internal static IEnumerable<ModLiquidDefinition> Liquids(Func<string, string> text, BloodReserve reserve)
	{
		yield return Liquid("fuel", 1f, 0.4f, 0.1f, 20f, 5f, false);
		yield return Liquid("blueblood", 0.3f, 0.5f, 1f, 0f, 0f, true, true);
		yield return Liquid("concentratednutrientsolution", 1f, 0f, 0.7f, 0f, 0f, true);

		ModLiquidDefinition Liquid(string name, float red, float green, float blue,
			float value, float sickness, bool injectable, bool blood = false) => new()
			{
				Id = name,
				DisplayName = text(Domain + "other." + name),
				Description = text(Domain + "other." + name + "dsc"),
				ColorR = red,
				ColorG = green,
				ColorB = blue,
				ValuePerLiter = value,
				InjectionSickness = sickness,
				Injectable = injectable,
				BloodAppearance = blood ? reserve : null,
				Qualities = blood ? [new ModCraftingQuality { Id = "casualties_unknown:blood" }] : []
			};
	}

	internal static IEnumerable<ModBuildingDefinition> Buildings(Func<string, string> text)
	{
		yield return Wall("plasticexplosive", "plastic_explosive_pack.png", 20, false, true);
		yield return Wall("asepticoperatingtable_building", "aseptic_operating_table.png", 5000, true, false);
		yield return Wall("lime_note", "lime_note.png", 50, false, false);

		ModBuildingDefinition Wall(string name, string art, int health, bool metal, bool solid) => new()
		{
			Id = name,
			DisplayName = text(Domain + "building." + name),
			Description = text(Domain + "building." + name + "dsc"),
			SpritePath = WorldSprite(art),
			Solid = solid,
			SpawnComponents = name switch
			{
				"plasticexplosive" => [typeof(WallCharge).AssemblyQualifiedName!],
				"lime_note" => [typeof(LimeNote).AssemblyQualifiedName!],
				"asepticoperatingtable_building" => [typeof(OperatingTable).AssemblyQualifiedName!],
				_ => []
			},
			Health = health,
			Metallic = metal,
			RequireGround = false,
			RandomFlip = false,
			SurfaceOffset = 0,
			Placement = ModBuildingPlacement.Wall,
			SpawnLayers = ModBuildingDefinition.AllLayersExcept(1, 2)
		};
	}
}
