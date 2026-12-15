using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The save/continue act shared by the rows that cut the world and restore it. The cut is the host's
/// own <c>/save</c> command and Continue is the host's own menu action; the log lines are the product's
/// account of both. A row that changes the archive between the two steps (an interrupted write, a
/// crashed host, a second entry) calls the halves itself. Cases that verify a rejoin after
/// Continue put the member at the menu before the restore begins.
///
/// Every wait starts at the log mark taken before its action. The host log is appended across runs,
/// so a bare last-match search can read the PREVIOUS save or continue and let the row pass on a line
/// it did not cause (2026-11-20: the interrupted-write row needed the leave's own cut named, which a
/// whole-file search cannot tell from the earlier one).
/// </summary>
internal static class SaveContinueCycle
{
	public static async Task SaveAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var committed = await SaveAndNameAsync(context, cancellationToken).ConfigureAwait(false);
		Require(committed.Length > 0, "the save cut did not commit");
	}

	/// <summary>
	/// The same save, but the caller gets the cut's own committed line: a row that later has to say
	/// WHICH archive came back needs the line the cut wrote, not the newest file on disk.
	/// </summary>
	public static async Task<string> SaveAndNameAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var mark = AcceptanceLog.Mark(context.HostLogPath);
		var save = await context.Session.ActionAsync(context.Session.HostUrl, "console", cancellationToken, ("-Text", "/save")).ConfigureAwait(false);
		context.Read("save", save);
		return await AcceptanceLog.WaitAsync(context.HostLogPath, mark, "Cut Command committed", TimeSpan.FromSeconds(25), cancellationToken).ConfigureAwait(false) ?? string.Empty;
	}

	/// <summary>
	/// Leaves the world and waits for the MenuReturn cut it takes. The cut is not incidental: leaving
	/// rewrites <c>live.cuoz</c>, so a row that stages a damaged archive must do it after this line,
	/// and a row that reads the leave's backup needs the line that names it.
	/// </summary>
	public static async Task<string> LeaveWorldAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var mark = AcceptanceLog.Mark(context.HostLogPath);
		await context.Session.ActionAsync(context.Session.HostUrl, "leave-world", cancellationToken).ConfigureAwait(false);
		var state = await context.Session.WaitUntilAsync(context.Session.HostUrl, reading => !IsTrue(reading, "inWorld"), TimeSpan.FromSeconds(10), cancellationToken).ConfigureAwait(false);
		Require(!IsTrue(state, "inWorld"), "the host did not leave the world: " + state.GetRawText());
		var cut = await AcceptanceLog.WaitAsync(context.HostLogPath, mark, "Cut MenuReturn committed", TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false) ?? string.Empty;
		Require(cut.Length > 0, "the leave did not commit its menu cut");
		return cut;
	}

	public static async Task<string> ContinueWithMemberAtMenuAsync(CaseContext context, CancellationToken cancellationToken)
	{
		// The menu cut still owns the member's character. Detaching comes after
		// that cut and before Continue can send a new world to the old session.
		await LeaveWorldAsync(context, cancellationToken).ConfigureAwait(false);
		await context.Session.LeaveMemberSessionAndWorldAsync(cancellationToken).ConfigureAwait(false);
		return await ContinueOnlyAsync(context, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>Waits for the host's leave to bring the original guest back to its menu with the session intact.</summary>
	public static async Task WaitForSubscribedMemberAtMenuAsync(CaseContext context, string memberId, CancellationToken cancellationToken)
	{
		var atMenu = await context.Session.WaitUntilAsync(context.Session.MemberUrl,
			AtMenuWithSession, TimeSpan.FromSeconds(10), cancellationToken).ConfigureAwait(false);
		Require(AtMenuWithSession(atMenu), "the original guest did not reach the menu with its session: " + atMenu.GetRawText());

		bool AtMenuWithSession(JsonElement state) => IsTrue(state, "ok") && !IsTrue(state, "inWorld") && IsTrue(state, "active")
			&& state.TryGetProperty("role", out var role) && role.GetString() == "Guest"
			&& state.TryGetProperty("steamId", out var id) && id.GetString() == memberId;
	}

	/// <summary>
	/// Clicks Continue from the menu and waits for the restored world to enter live gameplay.
	/// </summary>
	public static async Task<string> ContinueOnlyAsync(CaseContext context, CancellationToken cancellationToken, bool checkCharacterLock = false)
	{
		var mark = AcceptanceLog.Mark(context.HostLogPath);
		var continued = await context.Session.ActionAsync(context.Session.HostUrl, "continue-run", cancellationToken,
			("-Argument", checkCharacterLock ? "check-character-lock" : "")).ConfigureAwait(false);
		context.Read("continue", continued);
		Require(IsTrue(continued, "ok"), "the Continue button refused the action: " + continued.GetRawText());
		var restored = await AcceptanceLog.WaitAsync(context.HostLogPath, mark, "Continue restored world", TimeSpan.FromSeconds(40), cancellationToken).ConfigureAwait(false) ?? string.Empty;
		Require(restored.Length > 0, "the continue never restored the world");
		// A busy layer can spend over 40 s in native generation with both pairs running.
		// Its scene reports inWorld before the session can accept a returning member.
		var state = await context.Session.WaitUntilAsync(
			context.Session.HostUrl,
			reading => IsTrue(reading, "sessionInWorld"),
			TimeSpan.FromSeconds(75),
			cancellationToken).ConfigureAwait(false);
		Require(IsTrue(state, "sessionInWorld"), "the host did not enter the restored world: " + state.GetRawText());
		return restored;
	}

	/// <summary>
	/// Reads the host's ARCHIVE character for the member, retrying until the cut has written it. The
	/// cut log line is committed before the character file lands; the in-memory
	/// <c>CharacterDataStore</c> is the live 1 Hz report and is cleared by the cut, so the read comes
	/// from <c>characters/steam-&lt;id&gt;.json</c> in the newest world of the save root.
	/// </summary>
	public static async Task<JsonElement> ReadStoredAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(20);
		JsonElement? last = null;
		while (DateTime.UtcNow < deadline)
		{
			last = await context.RecipeAsync("saved-character-file", cancellationToken, ("guest", context.MemberId)).ConfigureAwait(false);
			if (last is { ValueKind: JsonValueKind.Object } element
				&& element.TryGetProperty("found", out var found)
				&& found.ValueKind == JsonValueKind.True)
			{
				return element;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		throw new InvalidOperationException("the stored character was not written within 20 s: " + (last?.GetRawText() ?? "no reading"));
	}

	/// <summary>A geyser row as the probe reports it: position plus the type the restore had to keep.</summary>
	internal readonly record struct GeyserRow(double X, double Y, int Type);

	/// <summary>
	/// The probe's rows as positions and types. Positions are compared with a tolerance, never by exact key:
	/// a regenerated layer can place the same geyser a hair off (measured 2026-11-18: 263.601 against 263.6),
	/// and the row's claim is that each geyser kept its type, not that the float survived the round trip.
	/// </summary>
	internal static List<GeyserRow> GeyserRows(JsonElement? reading)
	{
		var rows = new List<GeyserRow>();
		if (reading is not { ValueKind: JsonValueKind.Object } element
			|| !element.TryGetProperty("rows", out var array)
			|| array.ValueKind != JsonValueKind.Array)
		{
			return rows;
		}

		foreach (var row in array.EnumerateArray())
		{
			if (row.ValueKind != JsonValueKind.Object)
			{
				continue;
			}

			rows.Add(new GeyserRow(row.GetProperty("x").GetDouble(), row.GetProperty("y").GetDouble(), row.GetProperty("type").GetInt32()));
		}

		return rows;
	}

	/// <summary>
	/// One-to-one within the restore's own six metres: every row the cut carried is matched by an unused live
	/// geyser of the same type nearby. A swap between two geysers, a lost row and a changed type all fail.
	/// </summary>
	internal static bool SameGeyserTypes(List<GeyserRow> left, List<GeyserRow> right)
	{
		if (left.Count != right.Count)
		{
			return false;
		}

		var used = new bool[right.Count];
		foreach (var row in left)
		{
			var best = 6.0 * 6.0;
			var match = -1;
			for (var index = 0; index < right.Count; index++)
			{
				if (used[index] || right[index].Type != row.Type)
				{
					continue;
				}

				var dx = right[index].X - row.X;
				var dy = right[index].Y - row.Y;
				var distance = (dx * dx) + (dy * dy);
				if (distance < best)
				{
					best = distance;
					match = index;
				}
			}

			if (match < 0)
			{
				return false;
			}

			used[match] = true;
		}

		return true;
	}

	private static bool IsTrue(JsonElement state, string property) =>
		state.ValueKind == JsonValueKind.Object
		&& state.TryGetProperty(property, out var value)
		&& value.ValueKind is JsonValueKind.True;

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}
