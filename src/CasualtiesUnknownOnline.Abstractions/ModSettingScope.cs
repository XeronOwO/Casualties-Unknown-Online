namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>Who owns the value while connected to a multiplayer session.</summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public enum ModSettingScope
{
	/// <summary>A preference on this installation. It never travels with the rules.</summary>
	Local,

	/// <summary>The host's saved preference, read-only on a member for the duration of a session.</summary>
	Rule,
}
