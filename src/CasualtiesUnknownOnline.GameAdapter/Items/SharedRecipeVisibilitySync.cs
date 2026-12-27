using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Run;
using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>
/// Tracks recipes a member can see through native Intelligence, shares those
/// identities with the run, and reapplies shared visibility when the game's
/// static recipe table is rebuilt. The native INT value remains local to each
/// crafter, so warnings and result quality continue to use that member's skill.
/// </summary>
internal sealed class SharedRecipeVisibilitySync(
	ICraftControl craft,
	ISessionControl session,
	IWorldControl world,
	RunCoordinator run,
	ILogger<SharedRecipeVisibilitySync> log)
{
	private readonly ICraftControl _craft = craft;
	private readonly ISessionControl _session = session;
	private readonly IWorldControl _world = world;
	private readonly RunCoordinator _run = run;
	private readonly ILogger<SharedRecipeVisibilitySync> _log = log;
	private readonly HashSet<int> _sharedRecipeIndexes = [];
	private readonly HashSet<int> _appliedByThisProjection = [];
	private List<Recipe>? _observedTable;
	private List<Recipe>? _appliedTable;
	private ulong? _runEpoch;
	private int _observedCount = -1;
	private int? _observedIntelligence;

	internal void Bind()
	{
		_craft.SharedRecipeVisibilityReceived += OnSharedRecipeVisibilityReceived;
		_session.SessionActivated += OnSessionActivated;
	}

	internal void Unbind()
	{
		_craft.SharedRecipeVisibilityReceived -= OnSharedRecipeVisibilityReceived;
		_session.SessionActivated -= OnSessionActivated;
		ResetForEpochChange();
		_runEpoch = null;
	}

	/// <summary>Called once per frame; the full table scan runs only on table/count or local-INT changes.</summary>
	internal void Update()
	{
		ObserveRunEpoch();
		var recipes = Recipes.recipes;
		if (recipes == null)
		{
			return;
		}

		if (!ReferenceEquals(_observedTable, recipes) || _observedCount != recipes.Count)
		{
			_observedTable = recipes;
			_observedCount = recipes.Count;
			_observedIntelligence = null;
			_sharedRecipeIndexes.UnionWith(RecipeUnlockTable.CaptureSharedKnownIndexes());
			var reappliedUnlocks = RecipeUnlockTable.ReapplyUnlocked(recipes);
			ApplySharedVisibility(recipes);
			if (reappliedUnlocks > 0)
			{
				RecipeUnlockApply.RefreshCraftingList();
			}
		}

		if (!_run.IsInWorld || _run.IsEnteringWorld || WorldGeneration.world == null || WorldGeneration.world.generatingWorld)
		{
			return;
		}

		var body = _run.LocalBody;
		if (body == null || body.skills == null)
		{
			return;
		}

		var intelligence = body.skills.INT;
		if (!RecipeVisibilityPolicy.ShouldScan(_observedIntelligence, intelligence))
		{
			return;
		}

		_observedIntelligence = intelligence;
		var newlyVisible = new List<int>();
		for (var index = 0; index < recipes.Count; index++)
		{
			var recipe = recipes[index];
			if (recipe != null && RecipeVisibilityPolicy.ShouldShareSkillVisibility(recipe.INT, recipe.specialKnown)
				&& RecipeVisibilityPolicy.IsVisibleAtIntelligence(intelligence, recipe.INT)
				&& !_sharedRecipeIndexes.Contains(index))
			{
				newlyVisible.Add(index);
			}
		}

		if (newlyVisible.Count > 0)
		{
			_craft.ReportSharedRecipeVisibility(newlyVisible);
		}
	}

	private void OnSessionActivated()
	{
		// A player can discover recipes while offline or solo. Re-scan the same
		// skill value after a session comes online so those discoveries join the run.
		_observedIntelligence = null;
	}

	private void OnSharedRecipeVisibilityReceived(ulong runEpoch, IReadOnlyList<int> recipeIndexes)
	{
		ObserveRunEpoch();
		if (runEpoch != _world.CurrentRunEpoch)
		{
			_log.LogWarning("[Crafting] ignored {Count} shared recipe(s) for run {ReportedEpoch}; this member is on run {CurrentEpoch}.",
				recipeIndexes.Count, runEpoch, _world.CurrentRunEpoch);
			return;
		}

		_sharedRecipeIndexes.UnionWith(recipeIndexes);
		RecipeUnlockTable.MarkSharedKnown(recipeIndexes);
		var recipes = Recipes.recipes;
		if (recipes != null)
		{
			ApplySharedVisibility(recipes);
		}
	}

	private void ObserveRunEpoch()
	{
		var current = _world.CurrentRunEpoch;
		if (_runEpoch == current)
		{
			return;
		}

		var changedRun = _runEpoch.HasValue;
		ResetForEpochChange();
		if (changedRun)
		{
			RecipeUnlockTable.ClearSharedKnown();
			RecipeUnlockTable.ClearUnlocked();
		}

		_runEpoch = current;
	}

	private void ResetForEpochChange()
	{
		if (_appliedTable != null && ReferenceEquals(_appliedTable, Recipes.recipes))
		{
			foreach (var index in _appliedByThisProjection)
			{
				if (index >= 0 && index < _appliedTable.Count && _appliedTable[index] is { } recipe)
				{
					recipe.specialKnown = false;
				}
			}
		}

		_sharedRecipeIndexes.Clear();
		_appliedByThisProjection.Clear();
		_appliedTable = null;
		_observedTable = null;
		_observedCount = -1;
		_observedIntelligence = null;
	}

	private void ApplySharedVisibility(List<Recipe> recipes)
	{
		if (!ReferenceEquals(_appliedTable, recipes))
		{
			_appliedByThisProjection.Clear();
			_appliedTable = recipes;
		}

		var changed = false;
		foreach (var index in _sharedRecipeIndexes)
		{
			if (index < 0 || index >= recipes.Count || recipes[index] is not { } recipe || recipe.specialKnown)
			{
				continue;
			}

			recipe.specialKnown = true;
			RecipeUnlockTable.MarkSharedKnown([index]);
			_appliedByThisProjection.Add(index);
			changed = true;
		}

		_appliedTable = recipes;
		if (changed)
		{
			RecipeUnlockApply.RefreshCraftingList();
		}
	}
}
