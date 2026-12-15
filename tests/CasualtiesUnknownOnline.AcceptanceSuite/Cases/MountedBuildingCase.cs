using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Use the same generated fixtures on both peers and after regeneration.</summary>
internal sealed class MountedBuildingCase : AcceptanceCase
{
	public override string Name => "mounted-building";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		context.Note(await context.Session.StartFreshRunAsync(token, "paradise"));
		await ExpectGuestAsync();
		var vents = await Task.WhenAll(context.RecipeAsync("geyser-edge", token), context.MemberRecipeAsync("geyser-edge", token));
		context.Read("host vent", vents[0]);
		context.Read("member vent", vents[1]);
		if (Valid(vents[0]).GetProperty("writes").GetInt32() is <= 0 or >= 100 || Valid(vents[1]).GetProperty("writes").GetInt32() != 0)
		{
			throw new AssertionException("invalid boundary writes on the host or member");
		}

		var listing = await Task.WhenAll(ProbeAsync(false, "list"), ProbeAsync(true, "list"));
		var mount = Shared("mounts") ?? throw new AssertionException("no common ground-dependent building");
		var instant = Shared("instant");
		var chest = instant ?? Shared("locked") ?? throw new AssertionException("no shared openable with guaranteed drops");
		context.Note($"mount {mount}, chest {chest}, native instant={instant != null}");
		var hidden = await ProbeAsync(false, "hide", mount);
		if (hidden.GetProperty("active").GetBoolean())
		{
			throw new AssertionException("the host mount is still active");
		}
		var hit = await ProbeAsync(true, "damage", mount);
		var health = hit.GetProperty("before").GetSingle() - 1f;
		var opened = await ProbeAsync(true, "open", chest);
		context.Read("native roll", opened);
		var drops = Strings(opened, "drops");
		if (drops.Length == 0 || drops.Contains("0") || drops.Distinct().Count() != drops.Length)
		{
			throw new AssertionException("unidentified or missing native rolls " + opened);
		}
		await VerifyAsync("live");
		context.Note(await SaveContinueCycle.ContinueWithMemberAtMenuAsync(context, token));
		context.Note(await context.Session.EnsureMemberAsync(token));
		await ExpectGuestAsync();
		await VerifyAsync("continued");

		async Task ExpectGuestAsync()
		{
			context.UseMember(await context.Session.SingleMemberIdAsync(token) ?? throw new AssertionException("missing guest"));
			await context.WaitForCustodyAsync(token);
		}

		string? Shared(string group) => Strings(listing[0], group).Intersect(Strings(listing[1], group)).FirstOrDefault();

		async Task<JsonElement> ProbeAsync(bool guest, string mode, string key = "", string ids = "")
		{
			var args = new[] { ("mode", mode), ("key", key), ("ids", ids) };
			return Valid(guest ? await context.MemberRecipeAsync("mounted-building", token, args)
				: await context.RecipeAsync("mounted-building", token, args));
		}

		async Task VerifyAsync(string step)
		{
			var watch = Stopwatch.StartNew();
			using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(400));
			var ids = string.Join(',', drops);
			JsonElement[] pair;
			do
			{
				pair = await Task.WhenAll(ProbeAsync(false, "read", mount), ProbeAsync(true, "read", mount),
					ProbeAsync(false, "read", chest, ids), ProbeAsync(true, "read", chest, ids));
				if (pair.Take(2).All(row => row.GetProperty("health").GetSingle() == health && row.GetProperty("recorded").GetSingle() == health)
					&& pair.Skip(2).All(row => row.GetProperty("opens").GetInt32() == 1 && row.GetProperty("health").GetSingle() < 0.5f
						&& row.GetProperty("found").GetInt32() == drops.Length))
				{
					context.Note(step + " " + JsonSerializer.Serialize(pair));
					await GroundCensus.CheckPairAsync(context, step, token);
					return;
				}
			} while (watch.Elapsed < TimeSpan.FromSeconds(15) && await timer.WaitForNextTickAsync(token));
			throw new AssertionException($"{step} did not settle at {health} with {ids} " + JsonSerializer.Serialize(pair));
		}
	}

	private static JsonElement Valid(JsonElement? row) => row is { ValueKind: JsonValueKind.Object } state && state.TryGetProperty("ok", out var ok) && ok.GetBoolean()
		? state : throw new AssertionException("failed to measure the generated building " + row);

	private static string[] Strings(JsonElement row, string group) => [.. row.GetProperty(group).EnumerateArray().Select(text => text.GetString()!)];
}
