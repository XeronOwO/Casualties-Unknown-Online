using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Read generation before simulation, then compare the settled floor and a real Continue.</summary>
internal sealed class RetailLayerCase(int depth, bool noGuarantee = false) : AcceptanceCase
{
	public override string Name => $"retail-layer-{depth + 1}" + (noGuarantee ? "-desolate" : "");
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		Require(!string.IsNullOrEmpty(context.SaveRoot), "layer checks need isolated saves");
		var differences = new List<string>();
		string? hostItem = null, memberItem = null;
		var startMark = AcceptanceLog.Mark(context.HostLogPath);
		var crystals = depth == 7 ? new RetailCrystals(context) : null;
		var spike = depth == 4 ? new RetailSpike(context) : null;
		await Task.WhenAll(DeclareAsync(context.Session.HostUrl), DeclareAsync(context.Session.MemberUrl));
		try
		{
			await ProbeAsync("arm", token);
			var desolate = depth == 4 || noGuarantee;
			context.Note(await context.Session.StartFreshRunAsync(token, desolate ? "desolate" : "paradise",
				enableSetting: depth == 8 ? "permanentaddiction" : ""));
			context.UseMember(await context.Session.SingleMemberIdAsync(token) ?? throw new AssertionException("missing member"));
			var first = await ObserveAsync("start", 0);
			Check(first.All(s => Flag(s, "fogFlag") && !Flag(s, "hidden") && Flag(s, "moreFog") == desolate
				&& (desolate || !Flag(s, "fogActive"))), "first-layer modifier exclusion");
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
			context.UseMember(await context.Session.SingleMemberIdAsync(token) ?? throw new AssertionException("missing rejoined member"));
			var restored = await ObserveAsync("restored", depth);
			await GroundCensus.CheckPairAsync(context, "restored ground", token);
			var audit = AcceptanceLog.Find(context.HostLogPath, restoreMark, "[SaveFacts] restored the live world");
			context.Note(audit ?? "no restore audit");
			Check(audit?.EndsWith(", 0 row(s) not taken, restore complete.", StringComparison.Ordinal) == true
				&& (audit.Contains("/ 0 refused world-entity row(s)", StringComparison.Ordinal)
					|| (crystals == null && spike == null && audit.Contains("not carried world-entity row(s)", StringComparison.Ordinal))), "incomplete restore audit");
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
			Check(Number(restored[0], "dormantGround") > 0 && Number(restored[0], "earlySimulation") == 0,
				"expected dormant ground items with physics off at the host's restore boundary");
			Compare(arrived[0], restored[0], "Continue");
			if (depth == 8)
			{
				await CheckLastStandAsync();
			}
			Check(AcceptanceLog.Find(context.HostLogPath, startMark, "references unknown player", "[PlayerLimbKernel] rejected") is null,
				"player projection rejected during entry or restore");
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

		async Task<JsonElement> HealthAsync(bool guest, string mode)
		{
			var args = new[] { ("mode", mode), ("member", context.MemberId) };
			var row = guest ? await context.MemberRecipeAsync("retail-challenge", token, args) : await context.RecipeAsync("retail-challenge", token, args);
			Require(Flag(row, "ok"), $"challenge {mode} failed {row}");
			return row!.Value;
		}

		async Task CheckLastStandAsync()
		{
			var edges = await Task.WhenAll(HealthAsync(false, "edge"), HealthAsync(true, "edge"));
			context.Read("host map edge", edges[0]);
			context.Read("guest map edge", edges[1]);
			Check(edges.All(row => Flag(row, "edge") && Flag(row, "grounded") && Flag(row, "rock")), "native map edge");
			var local = await HealthAsync(true, "roll");
			context.Read("guest native last stand", local);
			if (noGuarantee)
			{
				Check(Flag(local, "attempted") && !Flag(local, "rolled") && Number(local, "time") <= 0
					&& Flag(local, "permanent"), "zero probability still revived the owner");
				return;
			}
			Check(Flag(local, "rolled") && Number(local, "time") == 300 && Number(local, "amount") == 40
				&& Number(local, "reception") == 0 && Number(local, "actual") == 0, "last stand on owner");
			var watch = Stopwatch.StartNew();
			using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
			JsonElement host;
			do
			{
				host = await HealthAsync(false, "saved");
				if (Flag(host, "memberRolled") && Number(host, "memberTime") > 0 && Flag(host, "memberResult"))
				{
					break;
				}
			} while (watch.Elapsed < TimeSpan.FromSeconds(12) && await timer.WaitForNextTickAsync(token));
			context.Read("host after guest roll", host);
			Check(!Flag(host, "rolled") && Flag(host, "memberRolled") && Number(host, "memberTime") > 0
				&& Number(host, "memberAmount") is > 35 and <= 40 && Flag(host, "memberResult") && !Flag(host, "hostResult"), "owner result on host");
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
			if (depth == 8)
			{
				var health = await Task.WhenAll(HealthAsync(false, "read"), HealthAsync(true, "read"));
				context.Read("host challenge " + step, health[0]);
				context.Read("guest challenge " + step, health[1]);
				hostItem ??= health[0].GetProperty("held").GetString();
				memberItem ??= health[1].GetProperty("held").GetString();
				Check(!string.IsNullOrEmpty(hostItem) && !string.IsNullOrEmpty(memberItem) && hostItem != memberItem
					&& health[0].GetProperty("held").GetString() == hostItem && health[1].GetProperty("held").GetString() == memberItem
					&& health.All(row => Number(row, "carried") == 2 && row.GetProperty("hostItem").GetString() == hostItem
						&& row.GetProperty("memberItem").GetString() == memberItem), step + " challenge item identity or count");
				Check(health.All(row => Flag(row, "hostKnown") && Flag(row, "memberKnown")), step + " player roster");
				Check(health.All(row => Flag(row, "noGuarantee") == noGuarantee && Flag(row, "enabled") && Flag(row, "permanent") && Number(row, "components") == 1
					&& Number(row, "tolerance") >= 40 && !Flag(row, "rolled")), step + " permanent addiction");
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
