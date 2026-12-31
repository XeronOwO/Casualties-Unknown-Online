using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Records just the disposable pair and the loose items inside the central test area.</summary>
internal sealed record DenseMovementBaseline(string Host, string Guest, Dictionary<string, string> Items)
{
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

	internal static bool SeedReady(JsonElement reading, IReadOnlyCollection<string> kinds)
	{
		var items = LooseItems(reading);
		return Number(reading, "unbound") == 0 && kinds.Count >= 50
			&& new HashSet<string>(items.Values, StringComparer.Ordinal).IsSupersetOf(kinds);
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
		Require(Items.Count >= 50, "incomplete saved pile");
		// A nearby loose item may drift into the area. Only the saved items are mandatory.
		foreach (var (id, kind) in Items)
		{
			Require(current.Items.TryGetValue(id, out var restored), $"missing saved item {id}");
			Require(restored == kind, $"saved item {id} changed from {kind} to {restored}");
		}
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
		string[] phases = ["idle", "approach", "pass", "return", "away", "repeat"];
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
			if (guest && name is "pass" or "return")
			{
				Require(Number(phase, "shown") > 0, $"guest did not see the pile on {name}");
			}
			// The recorder emits every interval >= 40 ms. Retain consecutive gaps separately.
			var events = phase.GetProperty("events").EnumerateArray().Select(row => row[1].GetInt32()).ToArray();
			Require(events.Length > 0 && events.Max() == phase.GetProperty("max").GetInt32(), $"missing peak for {name}");
			stalls += events.Count(gap => gap >= 100_000);
		}
		return stalls;
	}
}
