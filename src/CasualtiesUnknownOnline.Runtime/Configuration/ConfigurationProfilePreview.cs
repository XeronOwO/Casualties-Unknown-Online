using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.Mods;

namespace CasualtiesUnknownOnline.Runtime.Configuration;

/// <summary>One reviewed set, including the original mod values used to show each change.</summary>
public sealed class ConfigurationProfilePreview
{
	internal Dictionary<HostRuleId, string> BuiltIn { get; } = [];
	internal Dictionary<IModSettingBinding, (string Old, string New)> Mods { get; } = [];

	public string this[HostRuleId id] => BuiltIn[id];

	internal IEnumerable<(IModSettingBinding Entry, string Old, string New)> ModChanges =>
		Mods.Where(pair => pair.Value.Old != pair.Value.New).Select(pair => (pair.Key, pair.Value.Old, pair.Value.New));

	internal bool MatchesMods(ConfigurationProfilePreview reviewed) =>
		Mods.Count == reviewed.Mods.Count && Mods.All(pair =>
			reviewed.Mods.TryGetValue(pair.Key, out var expected) && expected == pair.Value);
}
