using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

internal sealed class ModConfigurationAdapter(
	ModConfigurationStore store, ModManifest manifest, Func<SessionRole> role, ILogger log)
	: IModConfiguration, IModConfigurationFile<ConfigFile>
{
	private readonly List<IModSettingBinding> _entries = [];
	private readonly List<ModKeybind> _bindings = [];
	private ConfigFile? _file;
	private bool _closed;

	internal string Id => manifest.Id;
	internal string DisplayName => manifest.DisplayName;
	internal bool Has(ModSettingScope scope) => _entries.Any(e => e.Scope == scope);
	internal SessionRole Role => role();
	internal ILogger Log => log;
	internal IReadOnlyList<IModSettingBinding> Entries => _entries;

	public void UseFile(ConfigFile file)
	{
		if (_file != null || _closed)
		{
			throw new InvalidOperationException("Choose the mod's BepInEx file before registering settings.");
		}
		_file = file ?? throw new ArgumentNullException(nameof(file));
	}

	public IModKeybind Keybind(string key, string defaultKey, Func<string> label)
	{
		if (_closed || !ModConfigurationStore.SafeName(key) || label == null || string.IsNullOrEmpty(defaultKey)
			|| defaultKey.Length > 48 || !char.IsLetter(defaultKey[0]) || !defaultKey.All(char.IsLetterOrDigit))
		{
			throw new ArgumentException("Supply a unique action key, a Unity key name and a label.");
		}
		var file = _file ??= store.OpenFile(Id);
		var entry = file.Bind("Input", key, defaultKey, "Key for this action in the game's Input tab.");
		var binding = store.AddBinding(Id, entry, () => DisplayName + " · " + label());
		_bindings.Add(binding);
		return binding;
	}

	public IModSetting<bool> Toggle(string key, bool defaultValue, Func<string> label,
		Func<string>? description = null, ModSettingScope scope = ModSettingScope.Local) =>
		Register(key, defaultValue, label, description, scope, _ => true,
			(ui, setting, title) => ui.Toggle(key, title, setting.Value, value => setting.TrySet(value)), store.ToggleLabel);

	public IModSetting<string> Dropdown(string key, string defaultValue, IReadOnlyList<string> options,
		Func<string, string> optionLabel, Func<string> label, Func<string>? description = null,
		ModSettingScope scope = ModSettingScope.Local)
	{
		if (options == null || optionLabel == null || options.Count == 0
			|| options.Distinct(StringComparer.Ordinal).Count() != options.Count
			|| options.Any(value => string.IsNullOrWhiteSpace(value) || !IsSupported(value, scope)))
		{
			throw new ArgumentException("Supply distinct nonempty option keys and a label function.", nameof(options));
		}
		var keys = options.ToArray();
		return Register(key, defaultValue, label, description, scope, value => keys.Contains(value),
			(ui, setting, title) => ui.Dropdown(key, title, keys.Select(optionLabel).ToArray(),
				Array.IndexOf(keys, setting.Value), index => setting.TrySet(keys[index])), optionLabel);
	}

	public IModSetting<float> Slider(string key, float defaultValue, float minimum, float maximum,
		Func<string> label, Func<string>? description = null, ModSettingScope scope = ModSettingScope.Local)
	{
		if (!float.IsFinite(minimum) || !float.IsFinite(maximum) || maximum <= minimum)
		{
			throw new ArgumentException("Expected finite, increasing slider limits.");
		}
		return Register(key, defaultValue, label, description, scope, value => value >= minimum && value <= maximum,
			(ui, setting, title) => ui.Slider(key, title, setting.Value, minimum, maximum, value => setting.TrySet(value)));
	}

	public IModSetting<string> Text(string key, string defaultValue, int maxLength, Func<string> label,
		Func<string>? description = null, ModSettingScope scope = ModSettingScope.Local)
	{
		if (maxLength < 1 || (scope == ModSettingScope.Rule && maxLength > ModRuleValueMsg.MaxValue))
		{
			throw new ArgumentOutOfRangeException(nameof(maxLength));
		}
		return Register(key, defaultValue, label, description, scope, value => value.Length <= maxLength,
			(ui, setting, title) => ui.TextField(key, title, setting.Value, value => setting.TrySet(value), maxLength));
	}

	public IModSetting<T> Custom<T>(string key, T defaultValue, Predicate<T> validate,
		Action<IModUiLayout, IModSetting<T>> draw, Func<string> label, Func<string>? description = null,
		ModSettingScope scope = ModSettingScope.Local, Func<T, string>? valueLabel = null)
	{
		if (draw == null)
		{
			throw new ArgumentNullException(nameof(draw));
		}
		return Register(key, defaultValue, label, description, scope, validate,
			(ui, setting, title) =>
			{
				ui.Label(title);
				draw(ui, setting);
			}, valueLabel);
	}

	internal static bool IsSupported<T>(T value, ModSettingScope scope)
	{
		if (value is string text && typeof(T) == typeof(string))
		{
			return text.Trim() == text && !text.Any(char.IsControl)
				&& (scope != ModSettingScope.Rule || TomlTypeConverter.ConvertToString(value, typeof(T)).Length <= ModRuleValueMsg.MaxValue);
		}
		return typeof(T) == typeof(int) || typeof(T) == typeof(bool)
			|| (typeof(T) == typeof(float) && value is float number && float.IsFinite(number));
	}

	private IModSetting<T> Register<T>(string key, T defaultValue, Func<string> label, Func<string>? description,
		ModSettingScope scope, Predicate<T> validate, Action<IModUiLayout, IModSetting<T>, string> draw, Func<T, string>? format = null)
	{
		if (_closed || !ModConfigurationStore.SafeName(key) || label == null || validate == null
			|| scope is not (ModSettingScope.Local or ModSettingScope.Rule)
			|| !IsSupported(defaultValue, scope) || !validate(defaultValue))
		{
			throw new ArgumentException("Expected a valid setting key, label, type, scope and default value.", nameof(key));
		}
		if (scope == ModSettingScope.Rule && (manifest.NetworkMode is NetworkMode.ClientOnly or NetworkMode.Cosmetic or NetworkMode.Unspecified
			|| !ModConfigurationStore.SafeName(Id) || store.Rules.Count() >= ModRuleValueMsg.MaxCount))
		{
			throw new InvalidOperationException("This mod cannot register another multiplayer rule.");
		}
		if (_entries.Any(e => e.Scope == scope && string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase)))
		{
			throw new InvalidOperationException("This mod has already registered the setting.");
		}
		var file = _file ??= store.OpenFile(Id);
		var section = scope == ModSettingScope.Rule ? "Rules" : "General";
		var entry = file.Bind(section, key, defaultValue, description?.Invoke() ?? label());
		var setting = new ModSetting<T>(this, entry, defaultValue, scope, validate, label, description,
			draw, format ?? (value => TomlTypeConverter.ConvertToString(value!, typeof(T))));
		_entries.Add(setting);
		if (scope == ModSettingScope.Rule)
		{
			NotifyChange();
		}
		return setting;
	}

	internal void NotifyChange() => store.NotifyChange();

	internal List<OnlineUiRowModel> Build(ModSettingScope scope, IDictionary<string, Action<OnlineUiIntent>> actions,
		Action? onError = null)
	{
		var rows = new List<OnlineUiRowModel>();
		foreach (var view in Render(scope, onError))
		{
			rows.AddRange(view.Rows);
			foreach (var action in view.Actions)
			{
				actions.Add(action.Key, action.Value);
			}
		}
		return rows;
	}

	internal IEnumerable<ModUiLayoutBuilder> Render(ModSettingScope scope, Action? onError = null)
	{
		foreach (var entry in _entries.Where(e => e.Scope == scope).ToArray())
		{
			var view = new ModUiLayoutBuilder($"settings.{Id.Length}:{Id}.{scope}.{entry.Key.Length}:{entry.Key}.", (action, intent) =>
			{
				if (_closed || (scope == ModSettingScope.Rule && Role == SessionRole.Guest))
				{
					return;
				}
				try
				{
					action(intent);
				}
				catch (Exception ex)
				{
					log.LogWarning("[Config] {Mod}/{Key} editor refused input ({Reason}).", Id, entry.Key, ex.GetType().Name);
				}
			});
			try
			{
				entry.Draw(view);
			}
			catch (Exception ex)
			{
				log.LogWarning("[Config] Cannot draw {Mod}/{Key} ({Reason}).", Id, entry.Key, ex.GetType().Name);
				onError?.Invoke();
				continue;
			}
			yield return view;
		}
	}

	internal void Close()
	{
		_closed = true;
		foreach (var binding in _bindings)
		{
			store.RemoveBinding(binding);
		}
		_bindings.Clear();
		foreach (var entry in _entries)
		{
			entry.Dispose();
		}
		if (_entries.Any(e => e.Scope == ModSettingScope.Rule))
		{
			NotifyChange();
		}
		_entries.Clear();
	}
}
