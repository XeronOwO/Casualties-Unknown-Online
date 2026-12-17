using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.World;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>The operator's saw, the patient and the host's receipt check use the same run rule.</summary>
internal readonly record struct AmputationRules(bool Challenging)
{
	internal const string Key = "cuohardamputation";
	internal float Progress => Challenging ? 0.00005f : 0.00007f;
	internal float Pain => Challenging ? 0.5f : 0.4f;
	internal float Bleed => Challenging ? 0.5f : 0.3f;
	internal float TraumaRelief => Challenging ? 20f : 30f;

	internal static AmputationRules From(RunState? run) => new(run?.RunSettings?.Any(setting =>
		setting is { Key: Key, Kind: RunSettingKind.Bool, BoolValue: true }) == true);
}
