using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// Registers the current mod's preferences and host rules. Register each key
/// once during binding. Label and help delegates resolve in the active language.
/// </summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public interface IModConfiguration
{
	/// <summary>Register a local action on the game's Input tab. Use a Unity KeyCode name or None.</summary>
	IModKeybind Keybind(string key, string defaultKey, Func<string> label);

	/// <summary>Register an on/off switch.</summary>
	IModSetting<bool> Toggle(string key, bool defaultValue, Func<string> label,
		Func<string>? description = null, ModSettingScope scope = ModSettingScope.Local);

	/// <summary>Store an option key. The label of each option may change with the language.</summary>
	IModSetting<string> Dropdown(string key, string defaultValue, IReadOnlyList<string> options,
		Func<string, string> optionLabel, Func<string> label, Func<string>? description = null,
		ModSettingScope scope = ModSettingScope.Local);

	/// <summary>Register a finite floating point value with inclusive limits.</summary>
	IModSetting<float> Slider(string key, float defaultValue, float minimum, float maximum,
		Func<string> label, Func<string>? description = null, ModSettingScope scope = ModSettingScope.Local);

	/// <summary>Register a single line of text with a positive character limit.</summary>
	IModSetting<string> Text(string key, string defaultValue, int maxLength, Func<string> label,
		Func<string>? description = null, ModSettingScope scope = ModSettingScope.Local);

	/// <summary>Draw a custom editor for a bool, int, float or string. Commit through the supplied handle. Use valueLabel to describe the effective rule to guests.</summary>
	IModSetting<T> Custom<T>(string key, T defaultValue, Predicate<T> validate,
		Action<IModUiLayout, IModSetting<T>> draw, Func<string> label, Func<string>? description = null,
		ModSettingScope scope = ModSettingScope.Local, Func<T, string>? valueLabel = null);
}
