using BepInEx.Configuration;

namespace CasualtiesUnknownOnline.Runtime.Configuration;

/// <summary>The player's local choice of recipe frame and text colors.</summary>
public sealed class RecipeColorPreference
{
	internal const bool Default = true;
	private readonly ConfigEntry<bool> _entry;

	internal RecipeColorPreference(ConfigFile file)
	{
		_entry = file.Bind("UI", "RecipeColors", Default,
			"Highlight recipes in green when all ingredients are available and dark red when any are missing. Disable for white and gray.");
	}

	internal bool Current
	{
		get => _entry.Value;
		set => _entry.Value = value;
	}
}
