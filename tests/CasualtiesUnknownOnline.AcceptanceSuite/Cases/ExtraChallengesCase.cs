using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>One manual challenge, a different menu choice, then Continue and a late join.</summary>
internal sealed class ExtraChallengesCase : AcceptanceCase
{
	private const int MinimumOverlap = 64;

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
		var differences = new List<string>();
		var first = await CoverAsync(false, "");
		var pad = first.GetProperty("key").GetString()!;
		CheckCover(first, await CoverAsync(true, pad));
		await SaveContinueCycle.SaveAsync(context, token);
		await SaveContinueCycle.LeaveWorldAsync(context, token);
		await context.Session.LeaveMemberSessionAndWorldAsync(token);
		var menus = await Task.WhenAll(MenuAsync(false), MenuAsync(true));
		foreach (var menu in menus)
		{
			if (menu.GetProperty("labels").GetArrayLength() != 7 || !menu.GetProperty("manual").GetBoolean()
				|| menu.GetProperty("masks").GetString() != "1111111,0000000,1111111,0000000,1111111,0000000,0000000,0000000,1111111")
			{
				differences.Add("native preset, tooltip or manual toggle mismatch " + menu);
			}
		}
		context.Note(await SaveContinueCycle.ContinueOnlyAsync(context, token));
		context.Note(await context.Session.EnsureMemberAsync(token));
		await CheckPairAsync(context, "continued + rejoined", "0100000", token);
		CheckCover(await Task.WhenAll(CoverAsync(false, pad), CoverAsync(true, pad)));
		Require(differences.Count == 0, string.Join("; ", differences));

		void CheckCover(params JsonElement[] frames)
		{
			foreach (var frame in frames)
			{
				var pixels = frame.GetProperty("overlaps").GetInt32();
				var cover = frame.GetProperty("cover").GetInt32();
				// Edge pixels can blend. Require the exact order change and the expected foreground
				// on at least 95% of the independently sampled overlap in each rendering.
				if (frame.GetProperty("order").GetInt32() >= cover || frame.GetProperty("stock").GetInt32() <= cover
					|| frame.GetProperty("concealed").GetInt32() * 100 < pixels * 95 || frame.GetProperty("exposed").GetInt32() * 100 < pixels * 95)
				{
					differences.Add("jump pad and bush did not reverse visibility " + frame);
				}
			}
		}

		async Task<JsonElement> CoverAsync(bool guest, string key)
		{
			var args = new[] { ("key", key) };
			var watch = Stopwatch.StartNew();
			using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
			JsonElement? row;
			do
			{
				row = guest ? await context.MemberRecipeAsync("challenge-cover", token, args) : await context.RecipeAsync("challenge-cover", token, args);
				if (row is { } frame && frame.GetProperty("ok").GetBoolean() && frame.GetProperty("overlaps").GetInt32() >= MinimumOverlap)
				{
					context.Read(guest ? "member overlap" : "host overlap", frame);
					return frame;
				}
			} while (watch.Elapsed < TimeSpan.FromSeconds(8) && await timer.WaitForNextTickAsync(token));
			throw new AssertionException($"no measurable jump pad overlap (member={guest}): {row}");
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
			var visible = expected[0] == '0';
			Require(row.GetProperty("charging").GetBoolean() && (row.GetProperty("cue").GetSingle() > 0) == visible
				&& (row.GetProperty("direct").GetSingle() > 0) == visible, "wrong cannon cue " + row);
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
