using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Native effect on two generated crystals. Remember their neighbours and the actual drops across Continue.</summary>
internal sealed class RetailCrystals(CaseContext context)
{
	private readonly List<(string Key, string Neighbours, string Ids)> _samples = [];
	private bool _declared;

	internal async Task BreakPairAsync(CancellationToken token)
	{
		await Task.WhenAll(DeclareAsync(context.Session.HostUrl), DeclareAsync(context.Session.MemberUrl));
		_declared = true;
		foreach (var source in new[] { 0, 1 })
		{
			var label = source == 0 ? "host crystal" : "guest crystal";
			var choice = await ReadAsync(0, "choose", _samples.Count == 0 ? "" : _samples[0].Key, "", token);
			context.Read(label + " site", choice);
			var key = Text(choice, "target");
			var before = await BothAsync("arm", key, "", token);
			var neighbours = Text(before[0], "neighbours");
			var minimum = Number(before[source], "guaranteed");
			Require(Text(before[0], "at") != Text(before[1], "at"), $"{label} needs distinct live positions");
			Require(before.All(row => Number(row, "live") == 1 && row.GetProperty("fragile").GetBoolean() && Number(row, "consumed") == 0
				&& Text(row, "prefab") == Text(before[0], "prefab") && Text(row, "neighbours") == neighbours
				&& Number(row, "shatter") == 0 && Number(row, "glass") == 0), $"{label} before {before[0]} {before[1]}");
			await ReadAsync(source, "touch", key, "", token);
			var watch = Stopwatch.StartNew();
			using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(300));
			var ids = "";
			JsonElement[] pair;
			bool settled;
			do
			{
				pair = await BothAsync("read", key, ids, token);
				ids = Text(pair[source], "ids");
				var count = Number(pair[source], "spawned");
				settled = count >= minimum && CountIds(ids) == count && pair.All(row => Number(row, "live") == 0
					&& Number(row, "exact") == 1 && Number(row, "matched") == count);
			} while (!settled && watch.Elapsed < TimeSpan.FromSeconds(12) && await timer.WaitForNextTickAsync(token));
			Log(label, pair);
			Require(settled && pair.All(row => Text(row, "neighbours") == neighbours && Number(row, "glass") == 1
				&& Number(row, "shatter") == 1), $"{label} did not converge {pair[0]} {pair[1]}");
			_samples.Add((key, neighbours, ids));
		}
		await GroundCensus.CheckPairAsync(context, "crystal drops", token);
		await BothAsync("arm", _samples[0].Key, "", token);

		async Task DeclareAsync(string url)
		{
			var reply = await context.Session.ActionAsync(url, "declare", token, ("-Declare", "retail-crystals"));
			Require(reply is { } value && value.GetProperty("declared").GetBoolean(), "cannot install crystal observations " + reply);
		}
	}

	internal async Task CheckRestoredAsync(CancellationToken token)
	{
		foreach (var (key, neighbours, ids) in _samples)
		{
			var rows = await BothAsync("restore", key, ids, token);
			Log("restored crystal " + key, rows);
			Require(rows.All(row => Number(row, "live") == 0 && Number(row, "exact") == 1 && Number(row, "matched") == CountIds(ids)
				&& Text(row, "neighbours") == neighbours && Number(row, "glass") == 0 && Number(row, "shatter") == 0),
				$"crystal restore {rows[0]} {rows[1]}");
		}
	}

	internal async Task StopAsync(CancellationToken token)
	{
		if (_declared)
		{
			await BothAsync("stop", "", "", token);
		}
	}

	private Task<JsonElement[]> BothAsync(string mode, string key, string ids, CancellationToken token) =>
		Task.WhenAll(ReadAsync(0, mode, key, ids, token), ReadAsync(1, mode, key, ids, token));

	private async Task<JsonElement> ReadAsync(int side, string mode, string key, string ids, CancellationToken token)
	{
		var wanted = mode == "arm" ? side == 0 ? "left" : "right" : ids;
		(string, string)[] args = [("mode", mode), ("key", key), ("wanted", wanted)];
		var row = side == 0 ? await context.RecipeAsync("retail-crystals", token, args) : await context.MemberRecipeAsync("retail-crystals", token, args);
		Require(row is { } value && value.TryGetProperty("ok", out var ok) && ok.GetBoolean(), $"crystal {side} {mode} {row}");
		return row!.Value;
	}

	private void Log(string label, JsonElement[] pair)
	{
		context.Read("host " + label, pair[0]);
		context.Read("guest " + label, pair[1]);
	}

	private static int CountIds(string ids) => ids.Split('|', StringSplitOptions.RemoveEmptyEntries).Length;
	private static string Text(JsonElement row, string name) => row.GetProperty(name).GetString() ?? "";
	private static int Number(JsonElement row, string name) => row.GetProperty(name).GetInt32();
	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
