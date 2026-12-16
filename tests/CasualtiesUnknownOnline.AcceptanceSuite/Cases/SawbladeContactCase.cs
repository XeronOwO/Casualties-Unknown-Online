using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class SawbladeContactCase : AcceptanceCase
{
	public override string Name => "sawblade-contact";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		context.Note(await context.Session.StartFreshRunAsync(token, "desolate"));
		context.UseMember(await context.Session.SingleMemberIdAsync(token) ?? throw new AssertionException("missing member"));
		await context.WaitForCustodyAsync(token);
		await Task.WhenAll(DeclareAsync(context.Session.HostUrl), DeclareAsync(context.Session.MemberUrl));
		try
		{
			var site = await ProbeAsync(false, "choose", token);
			var x = site.GetProperty("x").ToString();
			var y = site.GetProperty("y").ToString();
			await Task.WhenAll(ProbeAsync(false, "arm", token, x, y), ProbeAsync(true, "arm", token, x, y));
			await ProbeAsync(false, "stage", token);
			var before = await ReadAsync("staged", p => p.All(r => Endurance(r) > 0 && Health(r) == 120f
				&& r.GetProperty("bladeKey").GetString() != null && r.GetProperty("rosterId").GetString() != null));
			foreach (var key in new[] { "bladeKey", "animalKey", "rosterId" })
			{
				Require(before[0].GetProperty(key).GetString() == before[1].GetProperty(key).GetString(), "different creations " + key);
			}
			var expected = Endurance(before[0]);
			await ProbeAsync(true, "offset-hit", token);
			var displaced = await ReadAsync("displaced target", p => p.All(r => Health(r) == 113f));
			Require(displaced.All(r => Count(r, "decreases") == 1 && Endurance(r) == expected
				&& r.GetProperty("rosterId").GetString() == before[0].GetProperty("rosterId").GetString()), "wrong target at the reported point");
			await ProbeAsync(true, "hold", token);
			var local = await ReadAsync("guest overlap", p => Count(p[1], "contacts") > 0 && Count(p[1], "stays") > 0);
			Require(local.All(r => Count(r, "entries") + Count(r, "ticks") + Count(r, "sounds") == 0
				&& Count(r, "decreases") == 1 && Health(r) == 113f && Endurance(r) == expected), "guest ran world contact " + local[1]);
			for (var hit = 1; hit <= 2; hit++)
			{
				expected = (expected - 5f) * 0.66f;
				await ProbeAsync(false, "touch", token);
				var after = await ReadAsync("host hit " + hit, p => p.All(r => Math.Abs(Endurance(r) - expected) < 0.01f && Health(r) == (hit == 1 ? 33f : -1f) && Count(r, "sounds") >= hit));
				Require(Count(after[0], "entries") == hit && Count(after[0], "decreases") == hit + 1 && Count(after[0], "deaths") == hit - 1, "host damage " + after[0]);
				Require(Count(after[1], "entries") == 0 && Count(after[1], "ticks") == 0 && Count(after[1], "decreases") <= hit + 1 && Count(after[1], "deaths") <= hit - 1, "guest damage " + after[1]);
				Require(after.All(r => Count(r, "sounds") == hit), "duplicate sound");
			}
			await GroundCensus.CheckPairAsync(context, "wildlife drops", token);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
			await Task.WhenAll(ProbeAsync(false, "stop", cleanup.Token), ProbeAsync(true, "stop", cleanup.Token));
		}

		async Task DeclareAsync(string url)
		{
			var reply = await context.Session.ActionAsync(url, "declare", token, ("-Declare", Name));
			Require(reply.TryGetProperty("declared", out var flag) && flag.GetBoolean(), "cannot install saw observations " + reply);
		}

		async Task<JsonElement> ProbeAsync(bool guest, string mode, CancellationToken ct, string x = "0", string y = "0")
		{
			(string, string)[] args = [("mode", mode), ("x", x), ("y", y)];
			var row = guest ? await context.MemberRecipeAsync(Name, ct, args) : await context.RecipeAsync(Name, ct, args);
			Require(row?.GetProperty("ok").GetBoolean() == true, $"{mode} (member={guest}) {row}");
			return row!.Value;
		}

		async Task<JsonElement[]> ReadAsync(string step, Func<JsonElement[], bool> done)
		{
			var watch = Stopwatch.StartNew();
			using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
			JsonElement[] pair;
			do
			{
				pair = await Task.WhenAll(ProbeAsync(false, "read", token), ProbeAsync(true, "read", token));
				if (done(pair))
				{
					break;
				}
			} while (watch.Elapsed < TimeSpan.FromSeconds(12) && await timer.WaitForNextTickAsync(token));
			context.Read("host " + step, pair[0]);
			context.Read("guest " + step, pair[1]);
			Require(done(pair), $"{step} did not settle {pair[0]} {pair[1]}");
			return pair;
		}
	}

	private static float Endurance(JsonElement row) => row.GetProperty("wear").GetSingle();
	private static float Health(JsonElement row) => row.GetProperty("health").GetSingle();
	private static int Count(JsonElement row, string key) => row.GetProperty(key).GetInt32();
	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
