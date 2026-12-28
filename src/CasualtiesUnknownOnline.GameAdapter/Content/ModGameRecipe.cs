using System;
using CasualtiesUnknownOnline.Abstractions;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.GameAdapter.Content;

/// <summary>Keep the native row and its saved progress stable while the mod changes availability.</summary>
internal sealed class ModGameRecipe(IModRecipeAccess? policy) : Recipe, IModRecipeAccess
{
	public bool Enabled { get; private set; } = true;
	public bool AlwaysVisible { get; private set; }
	public bool ExcludeFromRandomBlueprints { get; private set; }
	public bool StartsCrafted { get; private set; }

	private bool _failed;

	internal bool Refresh(ILogger log, bool initialize = false)
	{
		if (policy == null)
		{
			return false;
		}

		var enabled = Enabled;
		var visible = AlwaysVisible;
		try
		{
			if (initialize)
			{
				StartsCrafted = policy.StartsCrafted;
			}

			Enabled = policy.Enabled;
			AlwaysVisible = policy.AlwaysVisible;
			ExcludeFromRandomBlueprints = policy.ExcludeFromRandomBlueprints;
			if (_failed)
			{
				log.LogInformation("[RecipeContent] Restored access checks for {Id}.", result.id);
				_failed = false;
			}
		}
		catch (Exception ex)
		{
			Enabled = false;
			AlwaysVisible = false;
			ExcludeFromRandomBlueprints = true;
			if (!_failed)
			{
				log.LogWarning(ex, "[RecipeContent] Disabled {Id} because its access check failed.", result.id);
				_failed = true;
			}
		}

		return Enabled != enabled || AlwaysVisible != visible;
	}
}
