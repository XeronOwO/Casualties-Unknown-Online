using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

/// <summary>One registry per client. Session overrides never enter the local ConfigFile.</summary>
public sealed class ModConfigurationStore
{
	private readonly Dictionary<string, ModConfigurationAdapter> _mods = new(StringComparer.OrdinalIgnoreCase);
	private readonly string? _root;
	private readonly ILogger _log;
	private readonly ILocalizationService? _language;

	internal ModConfigurationStore(string? root, ILogger<ModConfigurationStore> log, ILocalizationService? language = null)
	{
		_root = root;
		_log = log;
		_language = language;
	}

	internal string ToggleLabel(bool enabled) =>
		_language?.T(enabled ? "admin.rule_enabled" : "admin.rule_disabled") ?? enabled.ToString();

	internal event Action? RulesChanged;

	internal ModConfigurationAdapter Open(ModManifest manifest, Func<SessionRole> role)
	{
		var adapter = new ModConfigurationAdapter(this, manifest, role, _log);
		_mods.Add(manifest.Id, adapter);
		return adapter;
	}

	internal void Remove(string id)
	{
		if (_mods.TryGetValue(id, out var adapter) && adapter.Id == id)
		{
			_mods.Remove(id);
			adapter.Close();
		}
	}

	internal List<ModKeybind> Bindings { get; } = [];
	internal int BindingRevision { get; private set; }

	internal ModKeybind AddBinding(string owner, ConfigEntry<string> entry, Func<string> label)
	{
		var id = $"cuo:{owner}:{entry.Definition.Key}";
		if (Bindings.Any(binding => string.Equals(binding.Id, id, StringComparison.OrdinalIgnoreCase)))
		{
			throw new InvalidOperationException("Duplicate action name.");
		}
		var binding = new ModKeybind(id, entry, label);
		Bindings.Add(binding);
		BindingRevision++;
		return binding;
	}

	internal void RemoveBinding(ModKeybind binding)
	{
		binding.Clear();
		Bindings.Remove(binding);
		BindingRevision++;
	}

	internal IEnumerable<ModConfigurationAdapter> Mods => _mods.Values;

	internal ConfigFile OpenFile(string id)
	{
		if (_root == null)
		{
			throw new InvalidOperationException("A BepInEx configuration directory is required.");
		}
		if (!SafeName(id))
		{
			throw new ArgumentException("The mod id is not a safe configuration name.", nameof(id));
		}
		var directory = Directory.CreateDirectory(Path.Combine(_root, "CasualtiesUnknownOnline.Mods"));
		return new ConfigFile(Path.Combine(directory.FullName, "mod." + id + ".cfg"), saveOnInit: false);
	}

	internal static bool SafeName(string name) =>
		!string.IsNullOrEmpty(name) && name.Length <= ModRuleValueMsg.MaxName
		&& name[0] != '.' && name[name.Length - 1] != '.' && !name.Contains("..")
		&& name.All(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-' or '.');

	internal IEnumerable<IModSettingBinding> Rules =>
		_mods.Values.SelectMany(mod => mod.Entries).Where(entry => entry.Scope == ModSettingScope.Rule);

	internal void NotifyChange() => RulesChanged?.Invoke();

	internal List<ModRuleValueMsg> Snapshot() =>
		[.. Rules.Select(entry => new ModRuleValueMsg { ModId = entry.ModId, Key = entry.Key, Value = entry.Serialized })];

	// Packet validation already checked direction, sender, lengths and duplicate keys.
	// Stage every known value before changing anything. Omitted rules lose their old
	// session value, and optional mods missing on this client have no consumer.
	internal bool Apply(IReadOnlyList<ModRuleValueMsg> rules)
	{
		var pending = new List<Action>();
		foreach (var rule in rules)
		{
			if (!_mods.TryGetValue(rule.ModId, out var mod) || mod.Id != rule.ModId)
			{
				continue;
			}
			var entry = mod.Entries.FirstOrDefault(e => e.Scope == ModSettingScope.Rule && e.Key == rule.Key);
			if (entry == null)
			{
				continue;
			}
			if (entry.Stage(rule.Value) is not { } apply)
			{
				_log.LogWarning("[Rules] Rejected an invalid value for {Mod}/{Key}.", rule.ModId, rule.Key);
				return false;
			}
			pending.Add(apply);
		}
		Reset();
		foreach (var apply in pending)
		{
			apply();
		}
		return true;
	}

	internal void Reset()
	{
		foreach (var entry in Rules)
		{
			entry.Reset();
		}
	}
}
