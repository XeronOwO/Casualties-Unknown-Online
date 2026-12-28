using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Abstractions;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

internal sealed class ModSetting<T> : IModSetting<T>, IModSettingBinding
{
	private readonly ModConfigurationAdapter _owner;
	private readonly ConfigEntry<T> _entry;
	private readonly Predicate<T> _validate;
	private readonly Func<string> _label;
	private readonly Func<string>? _description;
	private readonly Action<IModUiLayout, IModSetting<T>, string> _draw;
	private readonly Func<T, string> _format;
	private T _announced;
	private T _local;
	private bool _disposed;
	private bool _restoring;

	internal ModSetting(ModConfigurationAdapter owner, ConfigEntry<T> entry, T defaultValue, ModSettingScope scope,
		Predicate<T> validate, Func<string> label, Func<string>? description,
		Action<IModUiLayout, IModSetting<T>, string> draw, Func<T, string> format)
	{
		_owner = owner;
		_entry = entry;
		DefaultValue = defaultValue;
		_announced = defaultValue;
		Scope = scope;
		_validate = validate;
		_label = label;
		_description = description;
		_draw = draw;
		_format = format;
		_local = defaultValue;
		AcceptLocal();
		_entry.SettingChanged += Changed;
	}

	public string Key => _entry.Definition.Key;
	public string ModId => _owner.Id;
	public ModSettingScope Scope { get; }
	public T DefaultValue { get; }
	private bool IsGuestRule => Scope == ModSettingScope.Rule && _owner.Role == SessionRole.Guest;
	public T Value => IsGuestRule ? _announced : _local;
	public bool CanEdit => !_disposed && !IsGuestRule;
	public string Serialized => TomlTypeConverter.ConvertToString(_local!, typeof(T));

	public bool TrySet(T value)
	{
		if (!CanEdit || !Valid(value))
		{
			return false;
		}
		var previous = _local;
		try
		{
			_entry.Value = value;
			if (!_entry.ConfigFile.SaveOnConfigSet)
			{
				_entry.ConfigFile.Save();
			}
			return EqualityComparer<T>.Default.Equals(_local, value);
		}
		catch (Exception ex)
		{
			_owner.Log.LogWarning("[Config] Cannot save {Mod}/{Key} ({Reason}).", ModId, Key, ex.GetType().Name);
			Restore(previous);
			return false;
		}
	}

	private bool Valid(T value)
	{
		try
		{
			return ModConfigurationAdapter.IsSupported(value, Scope) && _validate(value);
		}
		catch (Exception ex)
		{
			_owner.Log.LogWarning("[Config] Validator failed for {Mod}/{Key} ({Reason}).", ModId, Key, ex.GetType().Name);
			return false;
		}
	}

	private void Changed(object sender, EventArgs args)
	{
		if (_restoring || _disposed)
		{
			return;
		}
		var previous = _local;
		AcceptLocal();
		if (Scope == ModSettingScope.Rule && !EqualityComparer<T>.Default.Equals(_local, previous))
		{
			_owner.NotifyChange();
		}
	}

	private void AcceptLocal()
	{
		if (Valid(_entry.Value))
		{
			_local = _entry.Value;
			return;
		}
		_owner.Log.LogWarning("[Config] Rejected invalid local value for {Mod}/{Key}. Keeping the last valid value.", ModId, Key);
		Restore(_local);
	}

	private void Restore(T previous)
	{
		_restoring = true;
		_local = previous;
		try
		{
			_entry.Value = previous;
		}
		catch (Exception ex)
		{
			_owner.Log.LogWarning("[Config] Could not restore {Mod}/{Key} on disk ({Reason}).", ModId, Key, ex.GetType().Name);
		}
		finally
		{
			_restoring = false;
		}
	}

	public string Title
	{
		get
		{
			try
			{
				return _label();
			}
			catch (Exception ex)
			{
				_owner.Log.LogWarning("[Config] Cannot label {Mod}/{Key} ({Reason}).", ModId, Key, ex.GetType().Name);
				return Key;
			}
		}
	}

	public string Describe(string serialized)
	{
		try
		{
			return _format(TomlTypeConverter.ConvertToValue<T>(serialized));
		}
		catch (Exception ex)
		{
			_owner.Log.LogWarning("[Config] Cannot format {Mod}/{Key} ({Reason}).", ModId, Key, ex.GetType().Name);
			return serialized;
		}
	}

	public bool TrySetSerialized(string serialized) => TryParse(serialized, out var value) && TrySet(value);

	public Action? Stage(string serialized) =>
		TryParse(serialized, out var value) ? () => _announced = value : null;

	private bool TryParse(string serialized, out T value)
	{
		try
		{
			value = TomlTypeConverter.ConvertToValue<T>(serialized);
			return Valid(value) && TomlTypeConverter.ConvertToString(value!, typeof(T)) == serialized;
		}
		catch (Exception ex)
		{
			_owner.Log.LogWarning("[Config] Cannot parse {Mod}/{Key} ({Reason}).", ModId, Key, ex.GetType().Name);
			value = default!;
			return false;
		}
	}

	public void Reset() => _announced = DefaultValue;

	public void Draw(ModUiLayoutBuilder view)
	{
		var label = _label();
		var hint = _description?.Invoke();
		if (CanEdit)
		{
			view.Draw(ui => _draw(ui, this, label));
		}
		else
		{
			view.Draw(ui => ui.Label($"{label}: {_format(Value)}"));
		}
		view.ApplyHelp(hint);
	}

	public void Dispose()
	{
		_disposed = true;
		_entry.SettingChanged -= Changed;
	}
}
