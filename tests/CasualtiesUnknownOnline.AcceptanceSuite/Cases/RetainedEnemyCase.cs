using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>An enemy can reach zero before the native object actually leaves the roster.</summary>
internal sealed class RetainedEnemyCase : AcceptanceCase
{
	public override string Name => "enemy-retained";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var stage = await SampleAsync(context, false, "stage", "select", cancellationToken).ConfigureAwait(false);
		context.Read("protected first damage", stage);
		var id = stage.GetProperty("id").GetString()!;
		Require(id != "select" && stage.GetProperty("native").GetSingle() == -12f, "no retained native animal");
		var before = await PairAsync(context, id, -12f, cancellationToken).ConfigureAwait(false);
		await SampleAsync(context, false, "damage", id, cancellationToken).ConfigureAwait(false);
		var again = await PairAsync(context, id, -42f, cancellationToken).ConfigureAwait(false);
		Require(before.SequenceEqual(again), "a repeated sample replaced a present body");

		var member = context.MemberId;
		var cut = await SaveContinueCycle.LeaveWorldAsync(context, cancellationToken).ConfigureAwait(false);
		CheckCut(context, cut, id, removed: false);
		await SaveContinueCycle.WaitForSubscribedMemberAtMenuAsync(context, member, cancellationToken).ConfigureAwait(false);
		await SaveContinueCycle.ContinueOnlyAsync(context, cancellationToken).ConfigureAwait(false);
		context.Note(await context.Session.WaitForMemberToFollowContinueAsync(member, cancellationToken).ConfigureAwait(false));
		await PairAsync(context, id, 0f, cancellationToken).ConfigureAwait(false);

		await SampleAsync(context, false, "break", id, cancellationToken).ConfigureAwait(false);
		await PairAsync(context, id, null, cancellationToken).ConfigureAwait(false);
		var final = await SaveContinueCycle.LeaveWorldAsync(context, cancellationToken).ConfigureAwait(false);
		CheckCut(context, final, id, removed: true);
	}

	private static void CheckCut(CaseContext context, string cut, string id, bool removed)
	{
		var backup = cut.LastIndexOf("backup ", StringComparison.Ordinal);
		Require(backup >= 0, "the committed menu cut did not name its backup");
		var end = cut.IndexOf(';', backup);
		Require(end > backup, "the committed menu cut did not delimit its backup");
		using var archive = ZipFile.OpenRead(context.ResolveHostSavePath(cut[(backup + "backup ".Length)..end]));
		using var stream = archive.GetEntry("enemies.json")!.Open();
		using var table = JsonDocument.Parse(stream);
		var rows = table.RootElement.EnumerateArray().ToArray();
		var present = rows.Where(row => row.GetProperty("kind").GetString() == "enemy")
			.Select(row => row.GetProperty("enemy"))
			.Where(row => SavedEnemyRoster.IdOf(row.GetProperty("entityId")) == id).ToArray();
		var tombstones = rows.Count(row => row.GetProperty("kind").GetString() == "removed"
			&& SavedEnemyRoster.IdOf(row.GetProperty("removed")) == id);
		context.Note($"menu cut {id} has {present.Length} bodies and {tombstones} removals");
		Require(removed
			? present.Length == 0 && tombstones == 1
			: present.Length == 1 && present[0].GetProperty("health").GetSingle() == 0f && tombstones == 0,
			"the archived row did not distinguish a retained body from a real removal");
	}

	private static Task<int[]> PairAsync(CaseContext context, string id, float? hostHealth, CancellationToken token) =>
		Task.WhenAll(CheckAsync(context, false, id, hostHealth, token), CheckAsync(context, true, id, hostHealth, token));

	private static async Task<int> CheckAsync(CaseContext context, bool guest, string id, float? hostHealth, CancellationToken token)
	{
		var time = Stopwatch.StartNew();
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(180));
		var name = guest ? "guest" : "host";
		JsonElement sample;
		do
		{
			sample = await SampleAsync(context, guest, "read", id, token).ConfigureAwait(false);
			var retained = hostHealth.HasValue;
			if (sample.GetProperty("count").GetInt32() > 0 && sample.GetProperty("bound").GetBoolean() == retained
				&& sample.GetProperty("published").GetBoolean() == retained && (!retained
					|| (sample.GetProperty("health").GetSingle() == 0f
						&& sample.GetProperty("native").GetSingle() == (guest ? 0f : hostHealth))))
			{
				context.Read(name + (retained ? " retained" : " real removal"), sample);
				return sample.GetProperty("instance").GetInt32();
			}
		} while (time.Elapsed < TimeSpan.FromSeconds(12) && await tick.WaitForNextTickAsync(token).ConfigureAwait(false));

		throw new AssertionException(name + " binding or health disagreed with roster: " + sample);
	}

	private static async Task<JsonElement> SampleAsync(CaseContext context, bool guest, string mode, string id, CancellationToken token)
	{
		var args = new[] { ("mode", mode), ("id", id) };
		var result = guest
			? await context.MemberRecipeAsync("enemy-retained", token, args).ConfigureAwait(false)
			: await context.RecipeAsync("enemy-retained", token, args).ConfigureAwait(false);
		if (result is not { ValueKind: JsonValueKind.Object } row || !row.TryGetProperty("ok", out var ok) || !ok.GetBoolean())
		{
			throw new AssertionException("missing enemy sample: " + result);
		}
		return row;
	}

	private static void Require(bool condition, string error)
	{
		if (!condition)
		{
			throw new AssertionException(error);
		}
	}
}
