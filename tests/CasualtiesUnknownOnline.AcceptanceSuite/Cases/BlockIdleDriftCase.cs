using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The block tables of the two clients agree, and stay agreed while both bodies stand still: the case
/// reads the same band on both clients, waits with neither body moving, and reads it again. The band is
/// one row at a time so a failure names the row and the client, and the two readings answer the first
/// question of the divergence investigation — does the table drift on its own (the game's simulation on
/// one client), or only when a body moves (a writer that follows the local player)?
/// </summary>
internal sealed class BlockIdleDriftCase : AcceptanceCase
{
	private const int BandStart = 900;
	private const int BandEnd = 1024;
	private const int BandWidth = 1024;
	// 5 s is 300 frames — enough to catch a per-frame writer — and deliberately shorter than
	// the host's 60 s reconcile step, so a difference seen here is drift, not the reconciler.
	// The old 45 s window measured the same zero changes and cost 35 s per batch (2026-11-15).
	private static readonly TimeSpan Idle = TimeSpan.FromSeconds(5);

	public override string Name => "block-idle-drift";

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var first = await ReadBandAsync(context, cancellationToken).ConfigureAwait(false);
		Require(first.Host.Length == first.Member.Length, "the two digests answer different row counts");
		Require(first.Host.Length == BandEnd - BandStart, $"the digest answered {first.Host.Length} rows for a {BandEnd - BandStart}-row band");
		context.Note($"the band read {first.Host.Length} rows on both clients");

		// Agreeing on a band of pure air would prove nothing, so the row first shows the band carries real
		// ground on both clients: three spot cells through the game's own table, one of which must be solid.
		var solid = 0;
		foreach (var sample in new[] { 950, 980, 1000 })
		{
			var hostCell = await context.RecipeAsync("block-read-at", cancellationToken, ("x", "0"), ("y", sample.ToString(CultureInfo.InvariantCulture))).ConfigureAwait(false);
			var memberCell = await context.MemberRecipeAsync("block-read-at", cancellationToken, ("x", "0"), ("y", sample.ToString(CultureInfo.InvariantCulture))).ConfigureAwait(false);
			var hostBlock = Block(hostCell);
			var memberBlock = Block(memberCell);
			Require(hostBlock == memberBlock,
				"the spot cell (0," + sample + ") already differs before the wait: host block " + hostBlock + ", member block " + memberBlock);
			if (hostBlock > 0)
			{
				solid++;
			}
		}

		Require(solid > 0, "the band's spot cells are all air on both clients, so agreeing over them proves nothing");

		var atEntryHost = first.Host;
		var atEntryMember = first.Member;

		await Task.Delay(Idle, cancellationToken).ConfigureAwait(false);

		var second = await ReadBandAsync(context, cancellationToken).ConfigureAwait(false);
		context.Read("host-band-idle", JsonDocument.Parse("\"" + string.Join(",", second.Host) + "\"").RootElement.Clone());
		context.Read("member-band-idle", JsonDocument.Parse("\"" + string.Join(",", second.Member) + "\"").RootElement.Clone());

		var hostChanged = CountChanges(atEntryHost, second.Host);
		var memberChanged = CountChanges(atEntryMember, second.Member);
		context.Note($"over {Idle.TotalSeconds:0}s idle: host changed {hostChanged} row(s), member changed {memberChanged} row(s)");

		Require(hostChanged == 0 && memberChanged == 0,
			$"a block row changed while neither body moved: host {hostChanged}, member {memberChanged} (rows {FirstChanged(atEntryHost, second.Host, BandStart)}, "
			+ $"{FirstChanged(atEntryMember, second.Member, BandStart)})");

		var differences = Differences(atEntryHost, atEntryMember);
		context.Note($"the two clients differ on {differences} row(s) of the band");

		// The host reconciles a drifted table on its 60 s step (a difference, never a blind resend).
		// A member that entered before that write heals on the first step; the case waits for it
		// rather than asserting instant agreement, and records how long the heal took.
		// The window is one step plus a margin, not the 150 s the row used to carry: a 2026-11-29 reading still had the
		// band apart at the 150 s ceiling (166.9 s for the row, a FAIL), and no reconcile line appeared at all between
		// 09:58:41 and 10:01:23 — so the extra two periods only bought wall, never a heal.
		var waited = TimeSpan.Zero;
		while (differences > 0 && waited < TimeSpan.FromSeconds(70))
		{
			await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken).ConfigureAwait(false);
			waited += TimeSpan.FromSeconds(5);
			var polled = await ReadBandAsync(context, cancellationToken).ConfigureAwait(false);
			differences = Differences(polled.Host, polled.Member);
			context.Note($"after {waited.TotalSeconds:0}s the two clients differ on {differences} row(s)");
		}

		context.Note($"the reconcile healed the band in {waited.TotalSeconds:0}s");
		Require(differences == 0, $"the two clients' tables differ on {differences} row(s) after {waited.TotalSeconds:0}s; first at row {FirstChanged(atEntryHost, atEntryMember, BandStart)}");
	}

	private static async Task<(string[] Host, string[] Member)> ReadBandAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var host = await context.RecipeAsync("block-band-digest", cancellationToken, ("y0", BandStart.ToString()), ("y1", BandEnd.ToString()), ("width", BandWidth.ToString())).ConfigureAwait(false);
		context.Read("host-band", host);
		var member = await context.MemberRecipeAsync("block-band-digest", cancellationToken, ("y0", BandStart.ToString()), ("y1", BandEnd.ToString()), ("width", BandWidth.ToString())).ConfigureAwait(false);
		context.Read("member-band", member);

		return (Rows(host, "host"), Rows(member, "member"));
	}

	private static string[] Rows(JsonElement? answer, string side)
	{
		if (answer is not { ValueKind: JsonValueKind.Object } element
			|| !element.TryGetProperty("rows", out var rows)
			|| rows.ValueKind != JsonValueKind.Array)
		{
			throw new AssertionException($"the {side} digest answered no rows: {answer?.GetRawText() ?? "null"}");
		}

		var values = new string[rows.GetArrayLength()];
		var index = 0;
		foreach (var row in rows.EnumerateArray())
		{
			values[index++] = row.ValueKind == JsonValueKind.String ? row.GetString() ?? string.Empty : row.GetRawText();
		}

		return values;
	}

	private static int CountChanges(string[] before, string[] after)
	{
		var changed = 0;
		for (var i = 0; i < Math.Min(before.Length, after.Length); i++)
		{
			if (!string.Equals(before[i], after[i], StringComparison.Ordinal))
			{
				changed++;
			}
		}

		return changed;
	}

	private static int Differences(string[] host, string[] member)
	{
		var differing = 0;
		for (var i = 0; i < Math.Min(host.Length, member.Length); i++)
		{
			if (!string.Equals(host[i], member[i], StringComparison.Ordinal))
			{
				differing++;
			}
		}

		return differing;
	}

	private static int FirstChanged(string[] first, string[] second, int firstRow)
	{
		for (var i = 0; i < Math.Min(first.Length, second.Length); i++)
		{
			if (!string.Equals(first[i], second[i], StringComparison.Ordinal))
			{
				return firstRow + i;
			}
		}

		return firstRow;
	}

	private static int Block(JsonElement? reading) =>
		reading is { ValueKind: JsonValueKind.Object } element && element.TryGetProperty("block", out var value) && value.ValueKind == JsonValueKind.Number
			? value.GetInt32()
			: throw new AssertionException($"the reading has no block number: {reading?.GetRawText()}");

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
