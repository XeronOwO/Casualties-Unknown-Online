using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Read generation before simulation, then compare the settled floor and a real Continue.</summary>
internal sealed class RetailLayerCase(int depth) : AcceptanceCase
{
	public override string Name => $"retail-layer-{depth + 1}";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		Require(!string.IsNullOrEmpty(context.SaveRoot), "layer checks need isolated saves");
		var differences = new List<string>();
		var crystals = depth == 7 ? new RetailCrystals(context) : null;
		var spike = depth == 4 ? new RetailSpike(context) : null;
		await Task.WhenAll(DeclareAsync(context.Session.HostUrl), DeclareAsync(context.Session.MemberUrl));
		try
		{
			await ProbeAsync("arm", token);
			context.Note(await context.Session.StartFreshRunAsync(token, depth == 4 ? "desolate" : "paradise"));
			context.UseMember(await context.Session.SingleMemberIdAsync(token) ?? throw new AssertionException("missing member"));
			var first = await ObserveAsync("start", 0);
			Check(first.All(s => Flag(s, "fogExcluded") && !Flag(s, "hidden")), "first-layer modifier exclusion");
			if (depth == 4)
			{
				await DescendAsync(2);
				await ObserveAsync("ordinary stalactites", 2);
			}
			await DescendAsync(depth);
			var arrived = await ObserveAsync("arrival", depth);
			await GroundCensus.CheckPairAsync(context, "arrival ground", token);
			if (spike != null)
			{
				await spike.TriggerAndRemoveAsync(token);
			}
			if (crystals != null)
			{
				await crystals.BreakPairAsync(token);
			}
			await ProbeAsync("arm", token);
			var restoreMark = AcceptanceLog.Mark(context.HostLogPath);
			context.Note(await SaveContinueCycle.ContinueWithMemberAtMenuAsync(context, token));
			context.Note(await context.Session.EnsureMemberAsync(token));
			var restored = await ObserveAsync("restored", depth);
			await GroundCensus.CheckPairAsync(context, "restored ground", token);
			var audit = AcceptanceLog.Find(context.HostLogPath, restoreMark, "[SaveFacts] restored the live world");
			context.Note(audit ?? "no restore audit");
			Check(audit?.Contains("/ 0 refused world-entity row(s)", StringComparison.Ordinal) == true
				&& audit.Contains("0 row(s) not taken", StringComparison.Ordinal), "incomplete restore audit");
			if (spike != null)
			{
				await spike.CheckRestoredAsync(token);
			}
			if (crystals != null)
			{
				await crystals.CheckRestoredAsync(token);
			}
			var saved = restored[0].GetProperty("savedItems").GetString();
			Check(!string.IsNullOrEmpty(saved) && !saved.StartsWith("0/", StringComparison.Ordinal)
				&& saved == restored[0].GetProperty("restoredItems").GetString(), "ground identities changed during Continue");
			Compare(arrived[0], restored[0], "Continue");
			Require(differences.Count == 0, string.Join(", ", differences));
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
			await ProbeAsync("stop", cleanup.Token);
			if (spike != null)
			{
				await spike.StopAsync(cleanup.Token);
			}
			if (crystals != null)
			{
				await crystals.StopAsync(cleanup.Token);
			}
		}

		async Task DeclareAsync(string url)
		{
			var reply = await context.Session.ActionAsync(url, "declare", token, ("-Declare", "retail-layer"));
			Require(Flag(reply, "declared"), "cannot install layer observations " + reply);
		}

		async Task DescendAsync(int target)
		{
			await Task.WhenAll(context.Session.CloseWindowAsync(context.Session.HostUrl, token), context.Session.CloseWindowAsync(context.Session.MemberUrl, token));
			await ProbeAsync("arm", token);
			var start = await context.RecipeAsync("stage-layer-descent", token, ("depth", (target - 1).ToString(CultureInfo.InvariantCulture)));
			Require(Flag(start, "ok"), "could not start descent " + start);
		}

		async Task<JsonElement[]> ProbeAsync(string mode, CancellationToken ct)
		{
			var pair = await Task.WhenAll(context.RecipeAsync("retail-layer", ct, ("mode", mode)), context.MemberRecipeAsync("retail-layer", ct, ("mode", mode)));
			Require(pair.All(s => Flag(s, "ok")), $"probe {mode} failed {pair[0]} {pair[1]}");
			return [pair[0]!.Value, pair[1]!.Value];
		}

		async Task<JsonElement[]> ObserveAsync(string step, int target)
		{
			var watch = Stopwatch.StartNew();
			using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(350));
			JsonElement[] pair;
			do
			{
				pair = await ProbeAsync("read", token);
				if (pair.All(s => Number(s, "finishes") > 0 && Number(s, "after") >= 5))
				{
					break;
				}
			} while (watch.Elapsed < TimeSpan.FromSeconds(65) && await timer.WaitForNextTickAsync(token));
			context.Read("host " + step, pair[0]);
			context.Read("guest " + step, pair[1]);
			Require(pair.All(s => Number(s, "finishes") == 1 && Number(s, "depth") == target && Number(s, "after") >= 5), $"{step} did not finish once {pair[0]} {pair[1]}");
			Check(pair.All(s => Number(s, "start") == 0 && Number(s, "before") is > 0 and < 5
				&& Math.Abs(Number(s, "earlyArmor") - Number(s, "lateArmor") - 10) < 0.001), step + " local armor window");
			Check(pair.All(s => s.GetProperty("placement").GetString()?.Length == 32), step + " placement stream missing");
			if (target is 2 or 5)
			{
				Check(pair.All(s => Number(s, "stalactites") > 0 && Number(s, "unsafeCeilings") == 0 && Number(s, "spawnY") > -10000), step + " ceiling clearance");
			}
			if (target == 4)
			{
				Check(pair.All(s => Number(s, "elders") == Number(s, "expected") && Number(s, "expected") == 4), step + " Desolate elder population");
				Check(pair.All(s => Number(s, "retained") == 4 && Number(s, "elderStarts") == 4), step + " original elder instances");
				Check(Number(pair[0], "dynamicBodies") == 4 && Number(pair[1], "dynamicBodies") == 0, step + " elder simulation ownership");
				Check(pair.All(s => Number(s, "generationDamage") == 0), step + " damage before generation completed");
			}
			if (target == 7)
			{
				Check(pair.All(s => Number(s, "crystals") > 0 && Number(s, "effects") > 0), step + " crystal population");
			}
			Compare(pair[0], pair[1], step);
			return pair;
		}

		void Check(bool success, string reason)
		{
			if (!success)
			{
				differences.Add(reason);
			}
		}

		void Compare(JsonElement a, JsonElement b, string step)
		{
			foreach (var key in new[] { "placedTerrain", "terrain", "placement", "fixtures", "modifier", "elders", "stalactites", "crystals", "effects" })
			{
				Check(a.GetProperty(key).ToString() == b.GetProperty(key).ToString(), step + " differs on " + key);
			}
		}
	}

	private static double Number(JsonElement row, string key) => row.GetProperty(key).GetDouble();
	private static bool Flag(JsonElement? row, string key) => row is { ValueKind: JsonValueKind.Object } s && s.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.True;
	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
