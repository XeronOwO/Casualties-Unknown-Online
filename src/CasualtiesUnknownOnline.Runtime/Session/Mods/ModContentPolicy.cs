using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

/// <summary>
/// The pure safety rails for the mod content registry. Definitions are typed and
/// process-local, but without caps a broken or hostile mod could fill the
/// registry without bound or poison it with unusable ids. Ids/kinds are bounded
/// by grammar/length/count, schema versions by sign — all errors are refused
/// with a log, never silently truncated.
/// </summary>
internal static class ModContentPolicy
{
	public const int MaxKindLength = 64;
	public const int MaxDefinitionsPerMod = 1024;

	/// <summary>
	/// Content ids must already be canonical <see cref="ContentId"/> path
	/// segments: lower-case ASCII <c>[a-z0-9][a-z0-9_.-]{0,94}</c>. Upper-case,
	/// whitespace, the namespace separator, and over-length ids are refused so
	/// the framework can always derive an unambiguous <c>namespace:id</c>.
	/// </summary>
	public static bool IsValidId(string? id) => ContentId.IsValidPath(id);

	internal static bool TryReference(string? text, out ContentId address) =>
		ContentId.TryParse(text, out address) && address.ToString() == text;

	// A declaration owns a local path. A reference can point at any registered
	// namespace and must be unambiguous before any game table exists.
	internal static bool ValidateReferences(IModContentDefinition definition, out string field)
	{
		var qualities = definition switch
		{
			IModItemDefinition item => item.Qualities,
			IModLiquidDefinition liquid => liquid.Qualities,
			_ => null
		};
		if (qualities != null)
		{
			for (var index = 0; index < qualities.Count; index++)
			{
				if (!TryReference(qualities[index]?.Id, out _))
				{
					field = $"Qualities[{index}].Id";
					return false;
				}
			}
		}

		if (definition is IModLiquidVessel vessel && !string.IsNullOrEmpty(vessel.InitialLiquidId)
			&& !TryReference(vessel.InitialLiquidId, out _))
		{
			field = nameof(vessel.InitialLiquidId);
			return false;
		}

		if (definition is IModRecipeDefinition recipe)
		{
			if (!TryReference(recipe.ResultItemId, out _))
			{
				field = nameof(recipe.ResultItemId);
				return false;
			}

			var ingredients = recipe.Ingredients;
			if (ingredients is null || ingredients.Count == 0)
			{
				field = nameof(recipe.Ingredients);
				return false;
			}

			for (var i = 0; i < ingredients.Count; i++)
			{
				var ingredient = ingredients[i];
				if (ingredient is null || string.IsNullOrEmpty(ingredient.ItemId) == string.IsNullOrEmpty(ingredient.Quality)
					|| !TryReference(string.IsNullOrEmpty(ingredient.ItemId) ? ingredient.Quality : ingredient.ItemId, out _))
				{
					field = $"Ingredients[{i}] (specify exactly one of ItemId and Quality)";
					return false;
				}
			}
		}

		field = string.Empty;
		return true;
	}

	/// <summary>Content kinds must be non-empty, not all whitespace, and within the length cap.</summary>
	public static bool IsValidKind(string? kind) =>
		!string.IsNullOrWhiteSpace(kind) && kind!.Length <= MaxKindLength;

	/// <summary>Content schema versions must be positive; the framework never invents a version.</summary>
	public static bool IsValidSchemaVersion(int schemaVersion) => schemaVersion > 0;

	/// <summary>Adding a brand-new definition must not exceed the per-mod count cap.</summary>
	public static bool CanAdd(int currentCount) => currentCount < MaxDefinitionsPerMod;
}
