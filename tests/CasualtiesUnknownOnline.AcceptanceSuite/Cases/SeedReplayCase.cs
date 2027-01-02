using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Compare native generation before any host item replacement on either screen.</summary>
internal sealed class SeedReplayCase : AcceptanceCase
{
	public override string Name => "seed-replay";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		Require(!string.IsNullOrEmpty(context.SaveRoot), "replay needs isolated saves");
		try
		{
			foreach (var reading in await ReadAsync("arm"))
			{
				Require(Flag(reading, "ok"), "could not arm the pre-reconciliation capture " + reading);
			}

			const string code = "CUO1-0-42";
			var original = await FreshAsync(code);
			var next = await DescendAsync(1, code);
			var replay = await FreshAsync(code);
			Compare("new run", original, replay);

			// One peer has a different draw history by the time the party descends.
			var noise = await context.MemberRecipeAsync("seed-replay", token, ("mode", "advance-live-random"));
			Require(Flag(noise, "ok"), "failed to vary guest random history");
			Compare("after descent", next, await DescendAsync(1, code));

			const string alternate = "CUO1-2-43";
			var other = await FreshAsync(alternate);
			Require(other["terrain"] != original["terrain"], "different public numbers produced identical terrain");
			await DescendAsync(2, alternate);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			await Task.WhenAll(context.RecipeAsync("seed-replay", cleanup.Token, ("mode", "stop")),
				context.MemberRecipeAsync("seed-replay", cleanup.Token, ("mode", "stop")));
		}

		async Task<JsonElement?[]> ReadAsync(string mode) =>
			await Task.WhenAll(context.RecipeAsync("seed-replay", token, ("mode", mode)),
				context.MemberRecipeAsync("seed-replay", token, ("mode", mode)));

		async Task<Dictionary<string, string>> FreshAsync(string seed)
		{
			context.Note(await context.Session.StartFreshRunAsync(token, seed: seed));
			context.UseMember(await context.Session.SingleMemberIdAsync(token) ?? throw new AssertionException("missing guest"));
			var commands = await Task.WhenAll(context.RecipeAsync("console-run", token, ("line", "/seed")),
				context.MemberRecipeAsync("console-run", token, ("line", "/seed")));
			foreach (var command in commands)
			{
				Require(Flag(command, "accepted") && command!.Value.GetProperty("last").GetString()!.Contains(seed, StringComparison.Ordinal),
					"the local readout did not identify this world " + command);
			}
			return await CaptureAsync(0, seed);
		}

		async Task<Dictionary<string, string>> DescendAsync(int depth, string seed)
		{
			var request = await context.RecipeAsync("layer-descend", token, ("twice", depth == 2 ? "1" : "0"));
			Require(Flag(request, "ok"), "descent was not dispatched " + request);
			var deadline = Stopwatch.StartNew();
			using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
			do
			{
				var layers = await Task.WhenAll(context.RecipeAsync("layer-state", token), context.MemberRecipeAsync("layer-state", token));
				if (layers.All(layer => Flag(layer, "ok") && Flag(layer, "worldExists") && !Flag(layer, "generating")
					&& !Flag(layer, "regenerating") && layer!.Value.GetProperty("biomeDepth").GetInt32() == depth))
				{
					return await CaptureAsync(depth, seed);
				}
			}
			while (deadline.Elapsed < TimeSpan.FromSeconds(45) && await tick.WaitForNextTickAsync(token));
			throw new AssertionException("both players did not reach depth " + depth);
		}

		async Task<Dictionary<string, string>> CaptureAsync(int depth, string seed)
		{
			var pair = await ReadAsync("read");
			var label = $"layer {seed} 0 {depth} 0 ";
			context.Read(label + "host", pair[0]);
			context.Read(label + "guest", pair[1]);
			foreach (var item in pair)
			{
				Require(Flag(item, "ready") && item!.Value.GetProperty("layer").GetString()!.StartsWith(label, StringComparison.Ordinal),
					"unexpected generation inputs " + item);
			}
			var host = World(pair[0]!.Value);
			var guest = World(pair[1]!.Value);
			foreach (var table in new[] { "terrain", "fluid", "item", "building" })
			{
				Require(host.ContainsKey(table) && guest.ContainsKey(table), "missing native table " + table);
			}
			try
			{
				Compare(label + "peers", host, guest);
			}
			catch (AssertionException)
			{
				foreach (var dump in await ReadAsync("dump"))
				{
					context.Read("mismatched generation tables", dump);
				}
				throw;
			}
			return host;
		}
	}

	// Personal grants and restored inventories are recorded separately in both reports.
	private static Dictionary<string, string> World(JsonElement result) =>
		result.GetProperty("fingerprints").EnumerateObject().Where(p => p.Name != "carried")
			.ToDictionary(p => p.Name, p => p.Value.GetString()!, StringComparer.Ordinal);

	private static void Compare(string label, Dictionary<string, string> first, Dictionary<string, string> second)
	{
		foreach (var key in first.Keys.Union(second.Keys))
		{
			Require(first.GetValueOrDefault(key) == second.GetValueOrDefault(key),
				$"{label} disagreed on {key}. {first.GetValueOrDefault(key)} vs {second.GetValueOrDefault(key)}");
		}
	}

	private static bool Flag(JsonElement? row, string name) =>
		row is { } value && value.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.True;

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
