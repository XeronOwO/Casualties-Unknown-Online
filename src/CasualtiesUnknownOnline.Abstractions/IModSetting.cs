namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>A validated setting in a mod's BepInEx configuration file.</summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public interface IModSetting<T>
{
	/// <summary>Stable storage key within the mod and scope.</summary>
	string Key { get; }

	/// <summary>Local configuration or a host-owned rule.</summary>
	ModSettingScope Scope { get; }

	/// <summary>The effective value, including host overrides for members.</summary>
	T Value { get; }

	/// <summary>The declared default. A member uses it until the first valid rule announcement.</summary>
	T DefaultValue { get; }

	/// <summary>False for guest rules and for a setting whose mod has unloaded.</summary>
	bool CanEdit { get; }

	/// <summary>Validate, persist and apply a change on the game thread. Returns false on refusal.</summary>
	bool TrySet(T value);
}
