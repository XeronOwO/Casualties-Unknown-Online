namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// Optional policy on an <see cref="IModRecipeDefinition"/>. Keep the declaration
/// registered on every peer so its index survives rule changes and restores.
/// All getters run on the game thread. They should be cheap and side-effect free.
/// </summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public interface IModRecipeAccess
{
	/// <summary>Whether this player may see and use the recipe under the current rules.</summary>
	bool Enabled { get; }

	/// <summary>Show an enabled recipe independently of the normal intelligence threshold.</summary>
	bool AlwaysVisible { get; }

	/// <summary>Omit this recipe from random blueprint selection on all peers.</summary>
	bool ExcludeFromRandomBlueprints { get; }

	/// <summary>Initialize the recipe as previously crafted, without awarding a first-craft bonus.</summary>
	bool StartsCrafted { get; }
}
