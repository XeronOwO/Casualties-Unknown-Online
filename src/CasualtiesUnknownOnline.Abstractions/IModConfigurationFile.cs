namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// Optional bridge for mods that also run as standalone BepInEx plugins.
/// Use the ConfigFile specialization on IModContext.Configuration before
/// registering settings to share the exact file and its live entries.
/// </summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public interface IModConfigurationFile<in TFile>
{
	/// <summary>Use an existing BepInEx configuration for this mod's settings.</summary>
	void UseFile(TFile file);
}
