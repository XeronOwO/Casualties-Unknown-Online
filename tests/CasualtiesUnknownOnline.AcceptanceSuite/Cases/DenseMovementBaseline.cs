using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Records just the disposable pair and the loose items inside the central test area.</summary>
internal sealed record DenseMovementBaseline(string Host, string Guest, Dictionary<string, string> Items, string[] Spawned)
{
	internal const int SeedCopiesPerKind = 3;

	internal static Dictionary<string, string> LooseItems(JsonElement reading)
	{
		var items = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (var row in reading.GetProperty("rows").EnumerateArray())
		{
			var id = Text(row, "id");
			var kind = Text(row, "kind");
			Require(ulong.TryParse(id, out var number) && number != 0 && !string.IsNullOrWhiteSpace(kind),
				"unidentified loose item");
			Require(items.TryAdd(id, kind), $"duplicate loose item {id}");
		}
		return items;
	}

	internal static bool SeedReady(IReadOnlyDictionary<string, string> items, IReadOnlyCollection<string> kinds)
	{
		if (kinds.Count < 50 || items.Count != SeedCopiesPerKind * kinds.Count)
		{
			return false;
		}

		var copies = items.Values.GroupBy(kind => kind, StringComparer.Ordinal)
			.ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
		return copies.Count == kinds.Count && kinds.All(kind => copies.GetValueOrDefault(kind) == SeedCopiesPerKind);
	}

	internal static bool SeedGroupsReady(JsonElement reading)
	{
		var count = Number(reading, "count");
		if (count < 50)
		{
			return false;
		}

		var groups = reading.GetProperty("groups").EnumerateArray().ToArray();
		return groups.Length == SeedCopiesPerKind
			&& groups.All(group => Number(group, "created") == count);
	}

	internal static bool MatchesPile(JsonElement reading, IReadOnlyDictionary<string, string> expected, bool allowExtra)
	{
		var items = LooseItems(reading);
		return Number(reading, "unbound") == 0 && (allowExtra || items.Count == expected.Count)
			&& expected.All(item => items.TryGetValue(item.Key, out var kind) && kind == item.Value);
	}

	internal void CheckRestored(DenseMovementBaseline current)
	{
		Require(Host == current.Host && Guest == current.Guest, "the original pair did not return");
		Require(Spawned.Distinct().Count() >= SeedCopiesPerKind * 50 && Spawned.All(Items.ContainsKey), "incomplete saved pile");
		// A nearby loose item may drift into the area. Only the saved items are mandatory.
		foreach (var (id, kind) in Items)
		{
			Require(current.Items.TryGetValue(id, out var restored), $"missing saved item {id}");
			Require(restored == kind, $"saved item {id} changed from {kind} to {restored}");
		}
	}

	internal string? ReachableDrop(JsonElement reading) =>
		reading.GetProperty("targets").EnumerateArray().Select(row => row.GetString()!).FirstOrDefault(Spawned.Contains);

	internal int CheckInitialCollisions(JsonElement reading, bool restored)
	{
		var drops = reading.GetProperty("rows").EnumerateArray().Where(row => Spawned.Contains(Text(row, "id"))).ToArray();
		Require(drops.Length == Spawned.Length, "missing collision readings for spawned items");
		// New drops can already be falling by the first observation. Continue reconstructs them at rest.
		var stationary = drops.Count(row => row.GetProperty("stationary").GetBoolean());
		Require(!restored || stationary >= SeedCopiesPerKind * 50, "too few stationary drops for a collision check");
		var mismatches = drops.Count(row => Number(row, "authored") < 0 || Number(row, "actual") != Number(row, "authored"));
		Require(mismatches == 0, $"{mismatches} of {drops.Length} drops differ from their prefab collision mode");
		return stationary;
	}

	internal bool InGuestHands(JsonElement host, string id) =>
		!LooseItems(host).ContainsKey(id) && host.GetProperty("carried").EnumerateArray()
			.Any(row => Text(row, "id") == id && Text(row, "owner") == Guest);

	internal bool Released(JsonElement reading, string id) =>
		LooseItems(reading).TryGetValue(id, out var kind) && kind == Items[id]
		&& !reading.GetProperty("carried").EnumerateArray().Any(row => Text(row, "id") == id);

	internal static void CheckChunk(JsonElement chunk)
	{
		Require(Number(chunk, "cells") > 0 && Number(chunk, "attempts") > 0 && Number(chunk, "elapsedMs") > 0,
			"missing chunk refresh measurement");
		Require(Number(chunk, "errors") == 0, "tilemap differs from the block table");
		Require(Number(chunk, "wrongOrder") == 0, "chunk listener observed stale tiles");
		Require(Number(chunk, "callbacks") == Number(chunk, "attempts") + 1, "expected one notification per refresh including warm-up");
	}

	// A strict radius of six at an integer cell center cuts 109 of the 169 cells.
	internal static bool MatchesCavity(JsonElement reading, bool cleared) =>
		Number(reading, "solid") == (cleared ? 0 : 109) && Number(reading, "ring") == 60;

	internal static int CheckSample(JsonElement reading, bool guest)
	{
		string[] phases = ["idle", "approach", "pass", "return", "control", "away", "repeat"];
		var results = reading.GetProperty("result");
		Require(reading.GetProperty("finished").GetBoolean() && results.GetArrayLength() == phases.Length,
			"incomplete movement sample");
		var stalls = 0;
		for (var i = 0; i < phases.Length; i++)
		{
			var phase = results[i];
			var name = phases[i];
			Require(Text(phase, "phase") == name && Number(phase, "frames") > 0, $"no frames for {name}");
			Require(Number(phase, "carves") == (guest && name == "away" ? 1 : 0),
				$"unexpected number of probe cavities on {name}");
			if (!guest && name == "pass")
			{
				Require(Number(phase, "high") >= SeedCopiesPerKind * 50, "guest approach did not wake the pile on the host");
			}
			if (guest && name is "pass" or "return")
			{
				Require(Number(phase, "shown") >= SeedCopiesPerKind * 50, $"guest missed the dense pile on {name}");
			}
			// The recorder emits every interval >= 40 ms. Retain consecutive gaps separately.
			var events = phase.GetProperty("events").EnumerateArray().Select(row => row[1].GetInt32()).ToArray();
			Require(events.Length > 0 && events.Max() == phase.GetProperty("max").GetInt32(), $"missing peak for {name}");
			stalls += events.Count(gap => gap >= 100_000);
		}
		return stalls;
	}
}
