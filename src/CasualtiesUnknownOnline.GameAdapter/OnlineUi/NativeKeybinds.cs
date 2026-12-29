using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Microsoft.Extensions.Logging;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityApp = UnityEngine.Application;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

internal sealed class NativeKeybinds(ModConfigurationStore config, ILogger<NativeKeybinds> log) : IModInput, IDisposable
{
	private readonly Dictionary<string, SettingKeybind> _rows = [];
	private readonly Dictionary<string, string> _labels = [];
	private int _revision = -1;
	private int _blockedFrame = -1;
	internal static NativeKeybinds? Current { get; private set; }

	public void Sample(bool editing)
	{
		Current = this;
		if (_revision != config.BindingRevision)
		{
			Refresh();
		}
		var available = !editing && CanRead() && _blockedFrame != Time.frameCount;
		foreach (var binding in config.Bindings)
		{
			var key = KeyBinds.GetBind(binding.Id);
			if (key == KeyCode.None)
			{
				binding.Clear();
				continue;
			}
			Read(binding, key, available);
		}
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void Read(ModKeybind binding, KeyCode key, bool available) =>
		binding.Sample(available, Input.GetKeyDown(key), Input.GetKey(key));

	private static bool CanRead()
	{
		if (!UnityApp.isFocused || SettingsKeybindCapturePatch.IsWaiting
			|| (ConsoleScript.instance != null && ConsoleScript.instance.active))
		{
			return false;
		}
		var selected = EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
		return selected == null || !selected.activeInHierarchy
			|| (!selected.TryGetComponent<TMP_InputField>(out _) && !selected.TryGetComponent<InputField>(out _));
	}

	private void Refresh()
	{
		_revision = config.BindingRevision;
		_rows.Clear();
		foreach (var binding in config.Bindings)
		{
			var row = new SettingKeybind
			{
				category = Setting.SettingCategory.Input,
				name = binding.Id,
				value = Parse(binding.KeyName, binding.Default),
			};
			row.apply = () =>
			{
				_blockedFrame = Time.frameCount;
				binding.Rebind(row.value.ToString());
			};
			_rows.Add(row.name, row);
			KeyBinds.CacheBind(row);
		}
	}

	private static KeyCode Parse(string name, string fallback)
	{
		if (Enum.TryParse<KeyCode>(name, true, out var key) && Enum.IsDefined(typeof(KeyCode), key))
		{
			return key;
		}
		return Enum.TryParse(fallback, true, out key) && Enum.IsDefined(typeof(KeyCode), key)
			? key : KeyCode.None;
	}

	internal void Append(ref List<Setting> settings)
	{
		Refresh();
		_labels.Clear();
		settings = new List<Setting>(settings);
		foreach (var binding in config.Bindings)
		{
			var caption = binding.Id;
			try
			{
				caption = binding.Label;
			}
			catch (Exception ex)
			{
				log.LogWarning("Could not read the label of {Binding} ({Kind}).", binding.Id, ex.GetType().Name);
			}
			_labels.Add("gameset" + binding.Id, caption);
			settings.Add(_rows[binding.Id]);
		}
	}

	internal bool TryLabel(string key, out string label) => _labels.TryGetValue(key, out label!);

	internal void Reset()
	{
		foreach (var binding in config.Bindings)
		{
			binding.Rebind(binding.Default);
		}
		_blockedFrame = Time.frameCount;
		Refresh();
	}

	public void Dispose()
	{
		if (Current == this)
		{
			Current = null;
		}
	}
}
