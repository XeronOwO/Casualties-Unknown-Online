using System;
using System.Collections.Generic;
using System.Linq;

namespace CasualtiesUnknownOnline.RecursiveCrafting.Core.Crafting;

/// <summary>
/// The recursive-chain judgement the recipe panel asks: is this recipe craftable from what the player holds
/// RIGHT NOW, reachable through other recipes, or not craftable at all — and through which steps.
///
/// <para>
/// The rules the resolver makes explicit:
/// </para>
/// <list type="number">
/// <item>An ingredient line consumes matching stacks until it has the units it asks for AND their summed
/// condition — the "two into one" case: two half-spent items satisfy a line that asks for one unit at
/// condition 1.</item>
/// <item>A missing line is satisfied by a recipe that produces it; that recipe's own ingredients are resolved
/// first, so a chain of any depth up to <see cref="MaximumDepth"/> resolves, and the steps come out in the
/// order they must run (deepest first, the target's own click last and not listed).</item>
/// <item>A recipe already on the current path is never used again: a cycle is not a chain. A line naming a
/// quality is only satisfied by held units carrying it (a crafted unit carries none in this model yet).</item>
/// <item>A line nothing can produce stops the chain, and the id is returned as the blocker so the panel can
/// say why instead of only "cannot be crafted".</item>
/// </list>
/// </summary>
public static class CraftChainResolver
{
	/// <summary>How deep a chain may go. Each step is a recipe run by a player; eight is already a long chain.</summary>
	public const int MaximumDepth = 8;

	/// <summary>Shared by all alternatives in one query, including failed trials and repeated production.</summary>
	public const int MaximumCandidateChecks = 256;

	/// <summary>Resolve one recipe against the player's held stacks.</summary>
	public static CraftResolution Resolve(CraftRecipe target, IReadOnlyCollection<CraftRecipe> recipes, IReadOnlyCollection<CraftStack> inventory)
	{
		if (target is null)
		{
			throw new ArgumentNullException(nameof(target));
		}

		if (recipes is null)
		{
			throw new ArgumentNullException(nameof(recipes));
		}

		if (inventory is null)
		{
			throw new ArgumentNullException(nameof(inventory));
		}

		return ResolveIndexed(target, Index(recipes), inventory);
	}

	public static Dictionary<string, CraftRecipe[]> Index(IEnumerable<CraftRecipe> recipes) =>
		recipes
			.GroupBy(recipe => recipe.ResultItemId, StringComparer.Ordinal)
			.ToDictionary(
				group => group.Key,
				group => group.OrderBy(recipe => recipe.Id, StringComparer.Ordinal).ToArray(),
				StringComparer.Ordinal);

	public static CraftResolution ResolveIndexed(CraftRecipe target, Dictionary<string, CraftRecipe[]> byResult, IReadOnlyCollection<CraftStack> inventory)
	{
		var attempt = new Attempt([.. inventory.Select(stack => new HeldItem(stack))], []);
		var path = new List<string> { target.Id };
		var remaining = MaximumCandidateChecks;
		var blocker = TrySatisfyAll(target.Ingredients, path, byResult, attempt, ref remaining);
		if (remaining < 0)
		{
			return CraftResolution.SearchLimit();
		}
		if (blocker is not null)
		{
			return CraftResolution.Unreachable(blocker);
		}

		return attempt.Steps.Count == 0 ? CraftResolution.Now() : CraftResolution.ThroughSteps(attempt.Steps);
	}

	/// <summary>Check missing rows even if another row blocks the recipe. Only successful rows spend stock.</summary>
	public static bool[] AvailableIngredients(CraftRecipe target, Dictionary<string, CraftRecipe[]> byResult,
		IReadOnlyCollection<CraftStack> inventory)
	{
		var attempt = new Attempt([.. inventory.Select(stack => new HeldItem(stack))], []);
		var path = new List<string> { target.Id };
		var remaining = MaximumCandidateChecks;
		var available = new bool[target.Ingredients.Count];
		for (var i = 0; i < available.Length && remaining >= 0; i++)
		{
			var trial = attempt.Clone();
			if (TrySatisfyLine(target.Ingredients[i], path, byResult, trial, ref remaining) == null)
			{
				available[i] = true;
				attempt = trial;
			}
		}
		return available;
	}

	/// <summary>Null when every line was satisfied; otherwise the ingredient id that stopped the chain.</summary>
	private static string? TrySatisfyAll(
		IReadOnlyList<CraftIngredient> ingredients,
		List<string> path,
		Dictionary<string, CraftRecipe[]> byResult,
		Attempt attempt,
		ref int remaining)
	{
		foreach (var ingredient in ingredients)
		{
			var blocker = TrySatisfyLine(ingredient, path, byResult, attempt, ref remaining);
			if (blocker is not null)
			{
				return blocker;
			}
		}

		return null;
	}

	/// <summary>
	/// Null when every line was satisfied; otherwise the id (or, for a tag line, the quality) that stopped the
	/// chain. A TAG line is satisfied only from the inventory: this model does not know what qualities a crafted
	/// unit carries, so it never invents one — the honest answer is "not in hand", with the tag named.
	/// </summary>
	private static string? TrySatisfyLine(
		CraftIngredient ingredient,
		List<string> path,
		Dictionary<string, CraftRecipe[]> byResult,
		Attempt attempt,
		ref int remaining)
	{
		if (ingredient.LiquidId is { } liquid)
		{
			if (attempt.Held.Any(item => item.Drain(liquid, ingredient.TotalCondition)))
			{
				return null;
			}
			if (path.Count > MaximumDepth || !byResult.TryGetValue(liquid, out var sources))
			{
				return liquid;
			}
			return MakeLiquid(liquid, ingredient.TotalCondition, sources, path, byResult, attempt, ref remaining) ? null : liquid;
		}

		var blockerName = ingredient.ItemId ?? ingredient.Quality ?? "?";
		while (true)
		{
			if (TryConsume(attempt.Held, ingredient))
			{
				return null;
			}

			if (path.Count > MaximumDepth || ingredient.ItemId is null || ingredient.ItemId == ingredient.IgnoredId
				|| (!ingredient.DestroyItem && ingredient.TotalCondition > 1f)
				|| !byResult.TryGetValue(ingredient.ItemId, out var candidates))
			{
				return blockerName;
			}

			if (!TryCraftOne(ingredient, candidates, path, byResult, attempt, ref remaining))
			{
				return blockerName;
			}
		}
	}

	// Native liquid results top up one compatible carried bottle or create a
	// new one. Try each route on its own stock, including repeated batches.
	private static bool MakeLiquid(string id, float volume, CraftRecipe[] sources, List<string> path,
		Dictionary<string, CraftRecipe[]> byResult, Attempt attempt, ref int remaining)
	{
		foreach (var source in sources)
		{
			if (!source.LiquidResult || !(source.ResultCondition > 0) || !float.IsFinite(source.ResultCondition)
				|| source.ResultAmount < 1 || path.Contains(source.Id))
			{
				continue;
			}

			var trial = attempt.Clone();
			path.Add(source.Id);
			while (--remaining >= 0 && TrySatisfyAll(source.Ingredients, path, byResult, trial, ref remaining) == null)
			{
				var bottle = trial.Pour(source);
				trial.Steps.Add(new CraftStep(source.Id, 1));
				if (bottle.Drain(id, volume))
				{
					path.RemoveAt(path.Count - 1);
					attempt.ReplaceWith(trial);
					return true;
				}

				if (bottle.Source.LiquidCapacity < volume && source.BottleCapacity < volume)
				{
					break;
				}
			}
			path.RemoveAt(path.Count - 1);
			if (remaining < 0)
			{
				return false;
			}
		}
		return false;
	}

	/// <summary>Try the candidates in id order on a CLONE; the first that resolves is committed and returns true.</summary>
	private static bool TryCraftOne(
		CraftIngredient ingredient,
		CraftRecipe[] candidates,
		List<string> path,
		Dictionary<string, CraftRecipe[]> byResult,
		Attempt attempt,
		ref int remaining)
	{
		var before = attempt.CountMatching(ingredient);
		foreach (var candidate in candidates)
		{
			if (--remaining < 0)
			{
				return false;
			}

			var condition = candidate.ResultCondition;
			if (candidate.LiquidResult || path.Contains(candidate.Id) || candidate.ResultAmount < 1 || !float.IsFinite(condition) || condition < 0f
				|| (ingredient.NoMaxCondition && condition >= 0.991f)
				|| (condition == 0f && ingredient.TotalCondition > 0f)
				|| (ingredient.SingleItem && condition < ingredient.TotalCondition)
				|| (!ingredient.DestroyItem && condition < ingredient.TotalCondition))
			{
				continue;
			}

			var trial = attempt.Clone();
			path.Add(candidate.Id);
			var blocker = TrySatisfyAll(candidate.Ingredients, path, byResult, trial, ref remaining);
			path.RemoveAt(path.Count - 1);
			if (remaining < 0)
			{
				return false;
			}
			if (blocker != null)
			{
				continue;
			}

			trial.Held.Add(new HeldItem(new CraftStack(candidate.ResultItemId, candidate.ResultAmount, condition)));
			// A round trip can spend the same stock it returns. Reject it before committing
			// the trial so another recipe can still use the original stock.
			if (trial.CountMatching(ingredient) <= before)
			{
				continue;
			}

			trial.Steps.Add(new CraftStep(candidate.Id, 1));
			attempt.ReplaceWith(trial);
			return true;
		}

		return false;
	}

	/// <summary>Consume matching stacks until the line is satisfied; commits the consumption only on success.</summary>
	private static bool TryConsume(List<HeldItem> held, CraftIngredient ingredient)
	{
		if (ingredient.SingleItem)
		{
			var item = held.FirstOrDefault(stack => stack.Matches(ingredient) && stack.Condition >= ingredient.TotalCondition);
			if (item is null)
			{
				return false;
			}
			if (!ingredient.DestroyItem)
			{
				item.Use(ingredient);
			}
			else if (--item.Amount == 0)
			{
				held.Remove(item);
			}
			return true;
		}

		var matches = held
			.Where(stack => stack.Matches(ingredient))
			.OrderByDescending(stack => stack.Condition)
			// Deterministic across stacks of equal condition: by id, then the tag list's own first tag.
			.ThenBy(stack => stack.Id, StringComparer.Ordinal)
			.ThenBy(stack => stack.Source.Qualities.FirstOrDefault(), StringComparer.Ordinal)
			.ToList();

		if (!ingredient.DestroyItem)
		{
			var tool = matches.FirstOrDefault(stack => stack.Condition >= ingredient.TotalCondition);
			if (tool is null)
			{
				return false;
			}
			tool.Use(ingredient);
			return true;
		}

		var plan = new List<(HeldItem Stack, int Take)>();
		var units = 0L;
		var condition = 0f;
		foreach (var stack in matches)
		{
			// A mod can declare a large batch. Find the shortest usable prefix without
			// visiting every unit, even when its condition is zero.
			var take = (int)Math.Min(stack.Amount, Math.Max(0L, ingredient.Amount - units));
			if (condition + take * stack.Condition < ingredient.TotalCondition)
			{
				var upper = stack.Amount;
				while (take < upper)
				{
					var mid = take + (upper - take) / 2;
					if (condition + mid * stack.Condition >= ingredient.TotalCondition)
					{
						upper = mid;
					}
					else
					{
						take = mid + 1;
					}
				}
			}

			units += take;
			condition += take * stack.Condition;
			if (take > 0)
			{
				plan.Add((stack, take));
			}
		}

		if (units < ingredient.Amount || condition < ingredient.TotalCondition)
		{
			return false;
		}

		foreach (var (stack, take) in plan)
		{
			stack.Amount -= take;
		}

		held.RemoveAll(stack => stack.Amount <= 0);
		return true;
	}

	/// <summary>One mutable held stack; the public model is immutable, this is the resolver's working copy.</summary>
	private sealed class HeldItem(CraftStack source)
	{
		internal CraftStack Source { get; } = source;
		internal string Id => Source.ItemId;
		internal int Amount { get; set; } = source.Amount;
		internal float Condition { get; private set; } = source.Condition;
		private Dictionary<string, float>? _remaining;

		internal bool Matches(CraftIngredient line)
		{
			if (Amount <= 0 || line.DestroyItem && (Source.HasBattery || Source.Liquids is { Count: > 0 })
				|| line.NoMaxCondition && Condition >= 0.991f || Source.DestroyAtZero && Condition <= 0f
				|| Id == line.IgnoredId || line.ItemId != null && Id != line.ItemId)
			{
				return false;
			}
			return line.Quality == null || (Source.QualityAmounts is { } strengths
				? strengths.TryGetValue(line.Quality, out var strength) && strength >= line.QualityAmount
				: Source.Qualities.Contains(line.Quality, StringComparer.Ordinal));
		}

		internal void Use(CraftIngredient line)
		{
			var wear = line.Quality != null && Source.QualityAmounts != null && Source.QualityAmounts[line.Quality] > 0
				? line.QualityAmount / Source.QualityAmounts[line.Quality] : line.TotalCondition;
			Condition = Math.Max(0f, Condition - wear);
		}

		internal bool TopUp(string id, float volume)
		{
			var current = _remaining ?? Source.Liquids;
			if (current == null || current.Count != 1 || !current.TryGetValue(id, out var available) || available <= 0
				|| Source.LiquidCapacity - available < volume)
			{
				return false;
			}

			_remaining ??= new Dictionary<string, float>(current, StringComparer.Ordinal);
			_remaining[id] = available + volume;
			return true;
		}

		internal bool Drain(string id, float volume)
		{
			var current = _remaining ?? Source.Liquids;
			if (current == null || !current.TryGetValue(id, out var available) || available < volume)
			{
				return false;
			}
			_remaining ??= new Dictionary<string, float>(current, StringComparer.Ordinal);
			_remaining[id] = available - volume < 0.5f ? 0 : available - volume;
			return true;
		}

		internal HeldItem Copy() => new(Source)
		{
			Amount = Amount,
			Condition = Condition,
			_remaining = _remaining == null ? null : new Dictionary<string, float>(_remaining, StringComparer.Ordinal),
		};
	}

	/// <summary>One attempt's working state: what is held and the steps taken so far.</summary>
	private sealed class Attempt(List<HeldItem> held, List<CraftStep> steps)
	{
		internal List<HeldItem> Held { get; private set; } = held;

		internal List<CraftStep> Steps { get; private set; } = steps;

		internal HeldItem Pour(CraftRecipe recipe)
		{
			var id = recipe.ResultItemId;
			var volume = recipe.ResultCondition;
			foreach (var item in Held)
			{
				if (item.TopUp(id, volume))
				{
					return item;
				}
			}

			var capacity = recipe.BottleCapacity > 0 ? recipe.BottleCapacity : volume;
			var contents = new Dictionary<string, float>(StringComparer.Ordinal) { [id] = Math.Min(volume, capacity) };
			var bottle = new HeldItem(new CraftStack("craftingbottle", 1, contents[id] / capacity, [], false,
				contents, liquidCapacity: capacity));
			Held.Add(bottle);
			return bottle;
		}

		internal long CountMatching(CraftIngredient line) =>
			Held.Where(item => item.Matches(line)).Sum(item => (long)item.Amount);

		internal Attempt Clone() => new([.. Held.Select(stack => stack.Copy())], [.. Steps]);

		internal void ReplaceWith(Attempt other)
		{
			Held = other.Held;
			Steps = other.Steps;
		}
	}
}
