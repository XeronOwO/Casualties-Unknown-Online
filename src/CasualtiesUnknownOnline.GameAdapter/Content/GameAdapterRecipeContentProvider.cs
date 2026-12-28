using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.GameAdapter.Items;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.GameAdapter.Content;

/// <summary>
/// Binds <see cref="IModRecipeDefinition"/> definitions from shared-content mods
/// into the vanilla recipe table. It waits for <c>Recipes.recipes</c> to be
/// initialized, builds plain game <c>Recipe</c> objects from the mod DTO, and
/// injects them exactly once per recipe-table generation.
///
/// <para>
/// A reference that resolves to nothing is refused rather than injected as a
/// recipe that can never be crafted: unknown result/ingredient items and liquids,
/// and — through <see cref="ICraftingQualitySource"/> and the vanilla tables — a
/// crafting-quality label the ingredient's own direction cannot provide at an
/// amount the ingredient asks for.
/// </para>
/// </summary>
public sealed class GameAdapterRecipeContentProvider(
	ILogger<GameAdapterRecipeContentProvider> log,
	IEnumerable<ICraftingQualitySource> qualitySources) : IContentBindingProvider, ICuoService
{
	private readonly ILogger<GameAdapterRecipeContentProvider> _log = log;
	private readonly IReadOnlyList<ICraftingQualitySource> _qualitySources = [.. qualitySources];
	private readonly Dictionary<string, IModRecipeDefinition> _definitions = [];
	private readonly HashSet<string> _injectedKeys = [];
	private readonly HashSet<string> _failedKeys = [];
	private readonly List<ModGameRecipe> _controlled = [];
	private int _processedCount;
	private List<Recipe>? _lastRecipeList;

	/// <inheritdoc />
	public string Kind => ModContentKind.Recipe;

	/// <inheritdoc />
	public bool TryBind(ModContentRegistration registration)
	{
		if (registration.Definition is not IModRecipeDefinition definition)
		{
			_log.LogWarning(
				"[RecipeContent] {ModId}/{Id} claims kind {Kind} but is a {Type}, not an {Expected} — refused.",
				registration.ModId, registration.Definition.Id, registration.Definition.Kind,
				registration.Definition.GetType().Name, nameof(IModRecipeDefinition));
			return false;
		}

		var id = registration.Definition.Id;
		if (string.IsNullOrWhiteSpace(id))
		{
			_log.LogWarning("[RecipeContent] {ModId} registered a recipe with an empty id — refused.", registration.ModId);
			return false;
		}

		if (definition.Ingredients is not { Count: > 0 })
		{
			_log.LogWarning("[RecipeContent] {ModId}/{Id} has no ingredients — refused.", registration.ModId, id);
			return false;
		}

		if (!ModContentPolicy.ValidateReferences(definition, out var field))
		{
			_log.LogWarning("[RecipeContent] {ModId}/{Id} has invalid {Field}. Use canonical namespace:path references.",
				registration.ModId, id, field);
			return false;
		}

		var key = registration.TryGetCanonicalId(out var address) ? address.ToString() : id;
		if (_definitions.ContainsKey(key))
		{
			_log.LogWarning(
				"[RecipeContent] {ModId}/{Id} is already registered by another recipe-content provider/definition — refused.",
				registration.ModId, id);
			return false;
		}

		_definitions.Add(key, definition);
		_log.LogInformation(
			"[RecipeContent] accepted {ModId}/{Id} (schema {SchemaVersion}); injection waits for the vanilla recipe table.",
			registration.ModId, id, registration.Definition.SchemaVersion);
		return true;
	}

	public void Initialize()
	{
	}

	public void Start()
	{
	}

	public void Update()
	{
		if (Recipes.recipes is null || Item.GlobalItems is null || Liquids.Registry is null)
		{
			_lastRecipeList = null;
			return;
		}

		if (!ReferenceEquals(_lastRecipeList, Recipes.recipes))
		{
			_lastRecipeList = Recipes.recipes;
			_processedCount = 0;
			_controlled.Clear();
			_injectedKeys.Clear(); // a new game/layer rebuilt the table; re-inject every accepted definition
			_failedKeys.Clear();   // failed reference checks are retried against the new world's tables
		}

		var changed = false;
		if (_definitions.Count != _processedCount)
		{
			var before = Recipes.recipes.Count;
			InjectPending();
			changed = before != Recipes.recipes.Count;
		}

		foreach (var recipe in _controlled)
		{
			changed |= recipe.Refresh(_log);
		}

		if (changed && PlayerCamera.main is not null)
		{
			RefreshSelection();
			RecipeUnlockApply.RefreshCraftingList();
		}
	}

	private static void RefreshSelection()
	{
		var camera = PlayerCamera.main;
		if (camera == null || camera.body == null)
		{
			return;
		}

		var table = Recipes.recipes;
		bool Unavailable(int index) => (uint)index >= table.Count || table[index] is IModRecipeAccess { Enabled: false };
		if (camera.pinnedRecipe is int pinned && Unavailable(pinned))
		{
			// Calling PinRecipe would change the selection and play an unsolicited click.
			HarmonyLib.AccessTools.PropertySetter(typeof(PlayerCamera), nameof(PlayerCamera.pinnedRecipe))
				.Invoke(camera, [null]);
		}
		if (Unavailable(camera.selectedRecipe))
		{
			camera.selectedRecipe = Math.Max(0, table.FindIndex(recipe => recipe.visible));
		}
	}

	private void InjectPending()
	{
		var existingKeys = new HashSet<string>(Recipes.recipes.Select(BuildRecipeKey), StringComparer.Ordinal);
		foreach (var pair in _definitions)
		{
			if (_injectedKeys.Contains(pair.Key) || _failedKeys.Contains(pair.Key))
			{
				continue;
			}

			var recipe = BuildRecipe(pair.Key, pair.Value);
			if (recipe is null)
			{
				_failedKeys.Add(pair.Key);
				_log.LogWarning("[RecipeContent] {Id} could not be built — skipped.", pair.Key);
				continue;
			}

			var key = BuildRecipeKey(recipe);
			if (!existingKeys.Add(key))
			{
				_injectedKeys.Add(pair.Key);
				_log.LogDebug("[RecipeContent] {Id} is already present in the vanilla recipe table; no duplicate injected.", pair.Key);
				continue;
			}

			recipe.index = Recipes.recipes.Count;
			Recipes.recipes.Add(recipe);
			if (pair.Value is IModRecipeAccess)
			{
				_controlled.Add(recipe);
			}
			_injectedKeys.Add(pair.Key);
			_log.LogInformation(
				"[RecipeContent] injected {Id} (result {Result}, {IngredientCount} ingredients) into Recipes.recipes.",
				pair.Key, pair.Value.ResultItemId, ModDeclarationCollections.OrEmpty(pair.Value.Ingredients).Count);
		}

		_processedCount = _definitions.Count;
	}

	public void Stop()
	{
	}

	public void Dispose()
	{
	}

	private ModGameRecipe? BuildRecipe(string id, IModRecipeDefinition definition)
	{
		if (!ModContentPolicy.ValidateReferences(definition, out var field))
		{
			_log.LogWarning("[RecipeContent] {Id} has invalid {Field} at injection.", id, field);
			return null;
		}

		if (!TryParseCategory(definition.Category, out var category))
		{
			_log.LogWarning("[RecipeContent] {Id} has unknown category {Category} — skipped.", id, definition.Category);
			return null;
		}

		if (!TryResolve(definition.ResultItemId, definition.ResultIsLiquid, out var resultId))
		{
			_log.LogWarning(
				"[RecipeContent] {Id} references unknown {Kind} '{Result}' — skipped.",
				id, definition.ResultIsLiquid ? "liquid" : "item", definition.ResultItemId);
			return null;
		}

		var recipe = new ModGameRecipe(definition as IModRecipeAccess)
		{
			result = new RecipeResult
			{
				id = resultId,
				isLiquid = definition.ResultIsLiquid,
				amount = definition.ResultAmount <= 0 ? 1 : definition.ResultAmount,
				resultCondition = definition.ResultCondition,
				dontDrainResultLiquid = definition.DontDrainResultLiquid
			},
			INT = definition.Intelligence,
			category = category,
			isRepair = definition.IsRepair,
			items = []
		};

		foreach (var ingredient in ModDeclarationCollections.OrEmpty(definition.Ingredients))
		{
			var specific = !string.IsNullOrEmpty(ingredient.ItemId);
			var itemId = string.Empty;
			if (specific && !TryResolve(ingredient.ItemId, ingredient.IsLiquid, out itemId))
			{
				_log.LogWarning(
					"[RecipeContent] {Id} references unknown ingredient {Kind} '{Item}' — skipped recipe.",
					id, ingredient.IsLiquid ? "liquid" : "item", ingredient.ItemId);
				return null;
			}

			CraftingQuality? quality = null;
			if (!specific)
			{
				if (!ModContentPolicy.TryReference(ingredient.Quality, out var label))
				{
					return null;
				}

				var name = label.IsBuiltIn ? label.Path : label.ToString();
				var amount = CraftingQualityDeclarations.ReachableAmount(ingredient.QualityAmount);
				if (!CanSatisfyQuality(name, ingredient.IsLiquid, amount))
				{
					_log.LogWarning(
						"[RecipeContent] {Id} requires crafting quality '{Quality}' that no {Kind} provides at an amount this recipe can reach — skipped recipe.",
						id, ingredient.Quality, ingredient.IsLiquid ? "liquid" : "item");
					return null;
				}

				quality = new CraftingQuality(name, amount);
			}

			recipe.items.Add(new RecipeItem(ingredient.MinimumCondition < 0f ? 0f : ingredient.MinimumCondition)
			{
				specific = specific,
				specificId = itemId,
				isLiquid = ingredient.IsLiquid,
				quality = quality,
				destroyItem = ingredient.DestroyItem,
				ignoredId = recipe.isRepair ? string.Empty : resultId
			});
		}

		recipe.Refresh(_log, initialize: true);
		recipe.hasMadeBefore = recipe.StartsCrafted;
		return recipe;
	}

	private bool TryResolve(string reference, bool liquid, out string path)
	{
		var kind = liquid ? ModContentKind.Liquid : ModContentKind.Item;
		return CraftingReference.TryResolve(reference, liquid, _qualitySources.FirstOrDefault(source => source.Kind == kind), out path);
	}

	/// <summary>
	/// True when a provider in the ingredient's OWN direction declares the label
	/// with an amount the recipe can reach.
	///
	/// <para>
	/// Direction: the game's matcher is direction-selected — an item ingredient is
	/// matched against <c>item.Stats.qualities</c> and a liquid one against the
	/// liquid type's qualities (<c>RecipeItem.GetMatchingItem</c>) — and the two
	/// vanilla vocabularies do not overlap, so a label carried only by the other
	/// direction could never be consumed and must not count as provided.
	/// </para>
	///
	/// <para>
	/// Amount: for an ITEM ingredient the matcher asks
	/// <c>q.amount &gt;= target.amount</c> against a fixed declared amount, so a
	/// label nobody declares that high is unreachable. For a LIQUID ingredient the
	/// amounts are scaled by the volume in a container (<c>GetScaledQualities</c>),
	/// so only presence is asked for.
	/// </para>
	/// </summary>
	private bool CanSatisfyQuality(string qualityId, bool isLiquid, float requiredAmount)
	{
		var kind = isLiquid ? ModContentKind.Liquid : ModContentKind.Item;
		foreach (var source in _qualitySources)
		{
			if (string.Equals(source.Kind, kind, StringComparison.Ordinal)
				&& source.ProvidesQuality(qualityId, isLiquid ? 0f : requiredAmount))
			{
				return true;
			}
		}

		if (isLiquid)
		{
			return Liquids.Registry.Values.Any(liquid => Carries(liquid.qualities, qualityId, 0f));
		}

		return Item.GlobalItems.Values.Any(stats => Carries(stats.qualities, qualityId, requiredAmount));
	}

	private static bool Carries(List<CraftingQuality> qualities, string qualityId, float requiredAmount) =>
		qualities.Any(quality =>
			string.Equals(quality.id, qualityId, StringComparison.Ordinal) && quality.amount >= requiredAmount);

	private static string BuildRecipeKey(Recipe recipe)
	{
		var ingredients = string.Join("|", recipe.items.Select(item =>
			$"{item.specificId}|{item.isLiquid}|{item.minimumCondition}|{item.destroyItem}|{item.quality?.id}|{item.quality?.amount}"));
		return $"{recipe.isRepair}|{recipe.INT}|{recipe.category}|{recipe.result.dontDrainResultLiquid}|{recipe.result.id}|{recipe.result.amount}|{recipe.result.resultCondition}|{recipe.result.isLiquid}|{ingredients}";
	}

	private static bool TryParseCategory(string category, out Recipes.RecipeCategory value)
	{
		switch (category?.Trim().ToLowerInvariant())
		{
			case ModRecipeCategory.Materials:
				value = Recipes.RecipeCategory.Materials;
				return true;
			case ModRecipeCategory.Tools:
				value = Recipes.RecipeCategory.Tools;
				return true;
			case ModRecipeCategory.Medicine:
				value = Recipes.RecipeCategory.Medicine;
				return true;
			case ModRecipeCategory.Utilities:
				value = Recipes.RecipeCategory.Utilities;
				return true;
			case ModRecipeCategory.Food:
				value = Recipes.RecipeCategory.Food;
				return true;
			default:
				value = default;
				return false;
		}
	}
}
