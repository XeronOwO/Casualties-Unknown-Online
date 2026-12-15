using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceHost;

internal sealed record PairCasePlan(string[] A, string[] B, string[] Deferred, double? EstimatedCaseMsA, double? EstimatedCaseMsB)
{
	// CharacterChoice establishes the unchipped world and CharacterSoloLock ends it.
	// Keeping the intervening cases together also keeps the final lab out of later fixtures.
	private static readonly HashSet<string> UnchippedWorld =
	[
		with(StringComparer.Ordinal),
		"character-choice", "character-continue", "late-layer-switches", "pod-team-wait", "last-layer-gate", "character-solo-lock",
	];

	internal static PairCasePlan Balance(string report, string[] eligible, string[] deferred)
	{
		using var document = JsonDocument.Parse(File.ReadAllText(report));
		if (document.RootElement.ValueKind != JsonValueKind.Object
			|| !document.RootElement.TryGetProperty("cases", out var cases) || cases.ValueKind != JsonValueKind.Array)
		{
			throw new CommandFailure(64, "The timing report needs a cases array.");
		}

		var needed = eligible.ToHashSet(StringComparer.Ordinal);
		var weights = new Dictionary<string, double>(StringComparer.Ordinal);
		foreach (var row in cases.EnumerateArray())
		{
			if (row.ValueKind != JsonValueKind.Object || !row.TryGetProperty("name", out var caseName)
				|| caseName.ValueKind != JsonValueKind.String || caseName.GetString() is not { } name || !needed.Contains(name))
			{
				continue;
			}

			if (!row.TryGetProperty("totalMs", out var duration) || duration.ValueKind != JsonValueKind.Number
				|| !duration.TryGetDouble(out var milliseconds) || !double.IsFinite(milliseconds) || milliseconds < 0
				|| !weights.TryAdd(name, Math.Max(1, milliseconds)))
			{
				throw new CommandFailure(64, $"The timing report needs one valid totalMs for '{name}'.");
			}
		}

		var missing = eligible.Where(name => !weights.ContainsKey(name)).ToArray();
		if (missing.Length > 0)
		{
			throw new CommandFailure(64, $"The timing report is missing cases: {string.Join(", ", missing)}.");
		}

		var a = new HashSet<string>(StringComparer.Ordinal);
		double totalA = 0, totalB = 0;
		var groups = eligible.GroupBy(name => UnchippedWorld.Contains(name) ? "character-choice" : name, StringComparer.Ordinal)
			.Select(names => (Names: names, Time: names.Sum(name => weights[name])))
			.OrderByDescending(group => group.Time);
		foreach (var (names, time) in groups)
		{
			if (totalA <= totalB)
			{
				a.UnionWith(names);
				totalA += time;
			}
			else
			{
				totalB += time;
			}
		}

		return new PairCasePlan([.. eligible.Where(a.Contains)], [.. eligible.Where(name => !a.Contains(name))], deferred, totalA, totalB);
	}
}
