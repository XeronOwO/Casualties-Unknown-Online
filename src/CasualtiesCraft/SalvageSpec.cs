using System.Collections.Generic;
using System.IO;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

internal sealed class SalvageSpec
{
	public string Id { get; set; } = "";
	public Part[] Parts { get; set; } = [];

	internal static IReadOnlyDictionary<ContentId, SalvageSpec> Load()
	{
		var recipes = new Dictionary<ContentId, SalvageSpec>();
		foreach (var row in Catalog.Rows<SalvageSpec>("salvage.json"))
		{
			if (!recipes.TryAdd(row.Validate(), row))
			{
				throw new InvalidDataException($"Duplicate salvage recipe for {row.Id}.");
			}
		}
		return recipes;
	}

	internal static bool CanCut(int intelligence, bool held, bool favourite) => intelligence >= 10 && held && !favourite;

	internal ContentId Validate()
	{
		if (!ContentId.TryParse(Id, out var input) || input.ToString() != Id
			|| (!input.IsBuiltIn && input.Namespace != Catalog.ModId) || Parts.Length == 0)
		{
			throw new InvalidDataException($"Invalid salvage input '{Id}'.");
		}
		foreach (var part in Parts)
		{
			if (!ContentId.TryParse(part.Id, out var address) || !address.IsBuiltIn || address.ToString() != part.Id
				|| part.Count <= 0 || !(part.Condition is >= 0f and <= 1f))
			{
				throw new InvalidDataException($"Invalid salvage output '{part.Id}' for '{Id}'.");
			}
		}
		return input;
	}

	internal sealed class Part
	{
		public string Id { get; set; } = "";
		public float Condition { get; set; }
		public int Count { get; set; } = 1;
	}
}
