using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>One manual challenge, a different menu choice, then Continue and a late join.</summary>
internal sealed class ExtraChallengesCase : AcceptanceCase
{
	public override string Name => "extra-challenges";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		context.Note(await context.Session.StartFreshRunAsync(token, "normal", "cuoconcealedtraps"));
		context.UseMember(await context.Session.SingleMemberIdAsync(token) ?? throw new AssertionException("missing member"));
		await context.WaitForCustodyAsync(token);
		await CheckPairAsync(context, "custom", "0100000", token);
		var stage = await context.RecipeAsync("challenge-cover", token, ("mode", "stage"), ("instance", "0"), ("key", ""))
			?? throw new AssertionException("could not stage a mine");
		var mine = await CoverAsync(false, stage.GetProperty("instance").GetRawText(), "");
		await CoverAsync(true, "0", mine);
		await SaveContinueCycle.SaveAsync(context, token);
		await SaveContinueCycle.LeaveWorldAsync(context, token);
		await context.Session.LeaveMemberSessionAndWorldAsync(token);
		var menus = await Task.WhenAll(MenuAsync(false), MenuAsync(true));
		foreach (var menu in menus)
		{
			Require(menu.GetProperty("labels").GetArrayLength() == 7 && menu.GetProperty("manual").GetBoolean()
				&& menu.GetProperty("masks").GetString() == "1111111,0000000,1111111,0000000,1111111,0000000,0000000,0000000,1111111",
				"native preset, tooltip or manual toggle mismatch " + menu);
		}
		context.Note(await SaveContinueCycle.ContinueOnlyAsync(context, token));
		context.Note(await context.Session.EnsureMemberAsync(token));
		await CheckPairAsync(context, "continued + rejoined", "0100000", token);
		await Task.WhenAll(CoverAsync(false, "0", mine), CoverAsync(true, "0", mine));

		async Task<string> CoverAsync(bool guest, string instance, string key)
		{
			var args = new[] { ("mode", "read"), ("instance", instance), ("key", key) };
			var watch = Stopwatch.StartNew();
			using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
			JsonElement? row;
			do
			{
				row = guest ? await context.MemberRecipeAsync("challenge-cover", token, args) : await context.RecipeAsync("challenge-cover", token, args);
				if (row is { } frame && frame.GetProperty("ok").GetBoolean())
				{
					context.Read(guest ? "member overlap" : "host overlap", frame);
					var pixels = frame.GetProperty("overlaps").GetInt32();
					Require(pixels > 0 && frame.GetProperty("concealed").GetInt32() == pixels && frame.GetProperty("exposed").GetInt32() == pixels,
						"mine and bush did not reverse visibility " + frame);
					return frame.GetProperty("key").GetString()!;
				}
			} while (watch.Elapsed < TimeSpan.FromSeconds(8) && await timer.WaitForNextTickAsync(token));
			throw new AssertionException($"mine not available (member={guest}): {row}");
		}

		async Task<JsonElement> MenuAsync(bool guest)
		{
			var watch = Stopwatch.StartNew();
			using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
			JsonElement? row;
			do
			{
				row = guest ? await context.MemberRecipeAsync("challenge-menu", token) : await context.RecipeAsync("challenge-menu", token);
				if (row is { } menu && menu.GetProperty("ok").GetBoolean())
				{
					context.Read(guest ? "member menu" : "host menu", menu);
					return menu;
				}
			} while (watch.Elapsed < TimeSpan.FromSeconds(12) && await timer.WaitForNextTickAsync(token));
			throw new AssertionException($"menu not available (member={guest}): {row}");
		}
	}

	internal static async Task CheckPairAsync(CaseContext context, string phase, string expected, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		var reads = await Task.WhenAll(context.RecipeAsync("challenge-live", token), context.MemberRecipeAsync("challenge-live", token));
		for (var side = 0; side < reads.Length; side++)
		{
			var row = reads[side] ?? throw new AssertionException("missing challenge reading");
			context.Read(phase + (side == 0 ? " host" : " member"), row);
			Require(row.GetProperty("mask").GetString() == expected, "wrong challenge values " + row);
			Require(row.GetProperty("charging").GetBoolean() && row.GetProperty("cue").GetSingle() == (expected[0] == '1' ? 0 : 5)
				&& row.GetProperty("direct").GetSingle() == 5, "wrong cannon cue " + row);
			Require(row.GetProperty("neutralized").GetSingle() == (expected[5] == '1' ? 40 : 60), "wrong injection effect " + row);
			Require(Math.Abs(row.GetProperty("progress").GetSingle() - (expected[4] == '1' ? 0.005f : 0.007f)) < 0.000001f,
				"wrong progress per saw stroke " + row);
		}
	}

	private static void Require(bool pass, string reason)
	{
		if (!pass)
		{
			throw new AssertionException(reason);
		}
	}
}
