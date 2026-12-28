using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

/// <summary>The loader owns startup choices. Reading a row never creates the mod or opens its settings.</summary>
internal sealed class ModStartup
{
	private readonly Dictionary<string, ConfigEntry<bool>> _choices = new(StringComparer.Ordinal);
	private readonly Dictionary<string, DiscoveredMod> _installed = new(StringComparer.Ordinal);
	private readonly HashSet<string> _disabled = new(StringComparer.Ordinal);
	private ConfigFile? _file;

	internal void Configure(ConfigFile file) => _file = file;
	internal IEnumerable<DiscoveredMod> Installed => _installed.Values;

	internal List<DiscoveredMod> Select(List<DiscoveredMod> candidates)
	{
		_installed.Clear();
		_choices.Clear();
		_disabled.Clear();
		foreach (var candidate in candidates)
		{
			var id = candidate.Manifest.Id;
			if (!_installed.TryAdd(id, candidate) || _file == null)
			{
				continue;
			}
			var choice = _file.Bind("Mod startup", Uri.EscapeDataString(id), true,
				"Load this mod when the game starts. Changes take effect after restarting the game.");
			_choices.Add(id, choice);
			if (!choice.Value)
			{
				_disabled.Add(id);
			}
		}
		return candidates.Where(d => EnabledAtLaunch(d.Manifest.Id)).ToList();
	}

	// The dependency solver can select a later declaration of the same id.
	internal void SelectProvider(DiscoveredMod mod) => _installed[mod.Manifest.Id] = mod;

	internal bool EnabledAtLaunch(string id) => !_disabled.Contains(id);
	internal bool Requested(string id) => !_choices.TryGetValue(id, out var entry) || entry.Value;

	internal void Change(string id, bool enabled)
	{
		if (!_choices.TryGetValue(id, out var choice) || choice.Value == enabled)
		{
			return;
		}
		choice.Value = enabled;
	}
}
