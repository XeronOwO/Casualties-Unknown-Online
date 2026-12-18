using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The per-player death count (the user's decision 2026-11-14). Three rows: a fresh character starts at
/// zero; a death increments the count on the member and in the host's
/// answer about that member; and the count survives a save/continue, because it rides the character
/// snapshot the cut persists.
///
/// <para>
/// The deaths are driven through the game's own field (<c>Body.brainHealth</c>, the value <c>Body.alive</c>
/// reads) with the <c>body-force</c> recipe on the member's own client — the same edge a real kill produces,
/// without guessing at damage. It saves, continues and verifies the member follows, and that restore of tens of
/// seconds is the cost it declares.
/// </para>
/// </summary>
internal sealed class PlayerDeathsCase : AcceptanceCase
{
	public override string Name => "player-deaths";

	public override CaseCost Cost => CaseCost.NewWorld;

	/// <summary>Tens of seconds of save/continue; that restore is the cost it declares.</summary>

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		// The suite's own setup already created the host's session and started this run: touching
		// EnsureInWorldAsync here would leave that world and start a second run (the driver's
		// contract is "the suite starts its run once, before the first case"), and the member's
		// rejoin into the restarted world does not fit the join budget (measured 2026-11-17).
		await context.Session.EnsureMemberAsync(cancellationToken).ConfigureAwait(false);
		var memberId = await SingleMemberAsync(context, cancellationToken).ConfigureAwait(false);
		context.UseMember(memberId);

		// Row 3: the character this run spawned has not died. Both sides answer zero.
		var memberZero = await ConsoleAsync(context, context.Session.MemberUrl, "/deaths", cancellationToken).ConfigureAwait(false);
		Require(memberZero == 0, "a fresh character did not start at zero deaths: " + memberZero);
		var hostZero = await ConsoleAsync(context, context.Session.HostUrl, "/deaths", cancellationToken).ConfigureAwait(false);
		Require(hostZero == 0, "the host's fresh character did not start at zero deaths: " + hostZero);

		// Row 1, first death.
		await SetMemberAliveAsync(context, alive: false, cancellationToken).ConfigureAwait(false);
		var deadBody = await context.MemberRecipeAsync("body-read", cancellationToken).ConfigureAwait(false);
		context.Read("the member's own body after the fatal brain damage", deadBody);
		Require(!Boolean(deadBody, "alive"), "the game's own body is still alive, so no death happened to count: " + Raw(deadBody));
		var first = await ConsoleAsync(context, context.Session.MemberUrl, "/deaths", cancellationToken).ConfigureAwait(false);
		Require(first == 1, "the member's first death was not counted: " + first);

		// This game has no revive: a body killed by brain damage stays dead, so the player's
		// second death is a second character, not a second death of this one. The count is read
		// once here and then carried through the cut below.

		// Row 1's other half: the host reads the same count from the member's own report. The report is
		// throttled(1 Hz), so the host's answer is polled to the count rather than demanded instantly.
		var hostView = await HostDeathsAsync(context, memberId, 1, cancellationToken).ConfigureAwait(false);
		Require(hostView == 1, "the host did not read the member's death from its report: " + hostView);

		// Row 2: the count is a fact of the character, so a cut carries it.
		await SaveContinueCycle.SaveAsync(context, cancellationToken).ConfigureAwait(false);
		await WaitForDeathReceiptAsync(context, cancellationToken).ConfigureAwait(false);
		await SaveContinueCycle.LeaveWorldAsync(context, cancellationToken).ConfigureAwait(false);
		await SaveContinueCycle.WaitForSubscribedMemberAtMenuAsync(context, memberId, cancellationToken).ConfigureAwait(false);
		var beforeRestore = await UnregisteredDeparturesAsync(context, cancellationToken).ConfigureAwait(false);
		var restored = await SaveContinueCycle.ContinueOnlyAsync(context, cancellationToken).ConfigureAwait(false);
		context.Read("restored line", JsonSerializer.SerializeToElement(restored));

		// The existing guest follows the new world and receives the stored character. The explicit
		// reconnect is covered separately by save-continue and save-continue-reentry.
		context.Note(await context.Session.WaitForMemberToFollowContinueAsync(memberId, cancellationToken).ConfigureAwait(false));

		// The restored body receives its character record after the entry instruction. Wait for the
		// count on both sides after the member enters the world.
		var afterContinue = await MemberDeathsAsync(context, 1, cancellationToken).ConfigureAwait(false);
		Require(afterContinue == 1, "the death count did not survive the save/continue: " + afterContinue);
		var hostAfterContinue = await HostDeathsAsync(context, memberId, 1, cancellationToken).ConfigureAwait(false);
		Require(hostAfterContinue == 1, "the host read a different count after the continue: " + hostAfterContinue);
		var afterRestore = await UnregisteredDeparturesAsync(context, cancellationToken).ConfigureAwait(false);
		Require(afterRestore == beforeRestore,
			$"an unregistered item left a body during restore (host, member): {beforeRestore} -> {afterRestore}");
	}

	private static async Task<(int Host, int Member)> UnregisteredDeparturesAsync(CaseContext context, CancellationToken token)
	{
		var counts = await Task.WhenAll(ReadAsync(context.Session.HostUrl, "host"), ReadAsync(context.Session.MemberUrl, "member")).ConfigureAwait(false);
		return (counts[0], counts[1]);

		async Task<int> ReadAsync(string url, string side)
		{
			var log = await context.Session.LogTailAsync(url, "had no id when it left the inventory", 1, token).ConfigureAwait(false);
			context.Read(side + " departures without an item id", log);
			return Text(log, "ok") == "true" && int.TryParse(Text(log, "count"), out var count) && count >= 0
				? count : throw new AssertionException($"could not read the {side}'s item departure count: " + Raw(log));
		}
	}

	private static async Task WaitForDeathReceiptAsync(CaseContext context, CancellationToken cancellationToken)
	{
		using var samples = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
		var deadline = Stopwatch.StartNew();
		JsonElement? state;
		do
		{
			state = await context.MemberRecipeAsync("body-read", cancellationToken).ConfigureAwait(false);
			if (Boolean(state, "deathReceiptVisible"))
			{
				context.Read("member death receipt before the host ended the run", state);
				return;
			}
		}
		while (deadline.Elapsed < TimeSpan.FromSeconds(12) && await samples.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
		throw new AssertionException("the member's death receipt did not appear before the host ended the run: " + Raw(state));
	}

	/// <summary>The member's own answer, polled to <paramref name="deaths"/> (the restore applies a few frames after the join).</summary>
	private static async Task<int> MemberDeathsAsync(CaseContext context, int deaths, CancellationToken cancellationToken)
	{
		var last = -1;
		for (var wait = 0; wait < 40; wait++)
		{
			last = await ConsoleAsync(context, context.Session.MemberUrl, "/deaths", cancellationToken).ConfigureAwait(false);
			if (last == deaths)
			{
				return last;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		return last;
	}

	/// <summary>
	/// The host's answer about one member, polled until it names <paramref name="deaths"/>: the count reaches
	/// the host in the member's throttled character report, so the first answer can still be the older count.
	/// </summary>
	internal static async Task<int> HostDeathsAsync(CaseContext context, string memberId, int deaths, CancellationToken cancellationToken)
	{
		var last = -1;
		for (var wait = 0; wait < 40; wait++)
		{
			last = await ConsoleAsync(context, context.Session.HostUrl, "/deaths " + memberId, cancellationToken).ConfigureAwait(false);
			if (last == deaths)
			{
				return last;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		return last;
	}

	/// <summary>
	/// The host's roster names exactly one member — the member this case addresses. Read from the host's
	/// own answer rather than a log line: the roster is what the host's commands resolve a member through.
	/// </summary>
	private static async Task<string> SingleMemberAsync(CaseContext context, CancellationToken cancellationToken)
	{
		for (var wait = 0; wait < 20; wait++)
		{
			var members = await context.Session.ReadMembersAsync(cancellationToken).ConfigureAwait(false);
			if (members.Length == 1 && members[0].Length > 0)
			{
				return members[0];
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		var final = await context.Session.ReadMembersAsync(cancellationToken).ConfigureAwait(false);
		Require(false, "the host's roster did not name exactly one member: " + string.Join(", ", final));
		return string.Empty;
	}

	/// <summary>
	/// The answer carries the count as a standalone number in the reader's own language (the catalogue's
	/// death sentence for this run, whatever language it renders in), so the number is the signal and the
	/// surrounding words are not asserted.
	/// </summary>
	internal static int DeathCount(JsonElement? answer, bool own)
	{
		var index = own ? 0 : 1;
		if (answer is not { ValueKind: JsonValueKind.Object } row
			|| Text(row, "lastKey") != (own ? "console.answer.deaths.self" : "console.answer.deaths.other")
			|| !row.TryGetProperty("lastArgs", out var args) || args.ValueKind != JsonValueKind.Array || args.GetArrayLength() != index + 1
			|| args[index].ValueKind != JsonValueKind.String || !int.TryParse(args[index].GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var count))
		{
			return -1;
		}

		var line = Text(row, "lastLine") ?? string.Empty;
		return Regex.IsMatch(line, "(?<![0-9])" + count.ToString(CultureInfo.InvariantCulture) + "(?![0-9])") ? count : -1;
	}

	/// <summary>
	/// Drive the member's own body through the game's <c>Body.brainHealth</c> field — the value
	/// <c>Body.alive</c> reads (<c>reversing/release-1.0.2/Assembly-CSharp/Body.cs:207-216</c>) — and judge
	/// the derived flag from the recipe's own answer: there is no body-reading driver action, so the recipe
	/// IS the instrument (it reads the same body the counter ticks from).
	/// </summary>
	private static async Task SetMemberAliveAsync(CaseContext context, bool alive, CancellationToken cancellationToken)
	{
		JsonElement? last = null;
		for (var wait = 0; wait < 20; wait++)
		{
			last = await context.MemberRecipeAsync(
				"body-force",
				cancellationToken,
				("sleep", "-1"),
				// A fatal injury also leaves the body unconscious. Stage both inputs to the
				// camera's native fade so success does not depend on the previous time scale.
				("consciousness", alive ? "-1" : "0"),
				("energy", "-1"),
				("brainHealth", alive ? "100" : "0"),
				("badSleepAmount", "-1"),
				("idleTime", "-1"),
				("intelligence", "-1"),
				("heartRate", "-1"),
				("bloodPressure", "-1"),
				("bloodOxygen", "-1"),
				("strength", "-1")).ConfigureAwait(false);
			if (Boolean(last, "ok") && Boolean(last, "alive") == alive)
			{
				context.Read(alive ? "member alive" : "member dead", last);
				return;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		Require(false, "the member's body never read alive=" + alive.ToString(CultureInfo.InvariantCulture) + ": " + Raw(last));
	}

	private static async Task<int> ConsoleAsync(CaseContext context, string url, string text, CancellationToken cancellationToken)
	{
		var answer = await context.Session.ActionAsync(url, "console", cancellationToken, ("-Text", text)).ConfigureAwait(false);
		context.Read("console " + text, answer);
		Require(Boolean(answer, "applied"), "the console refused '" + text + "': " + Raw(answer));
		return DeathCount(answer, text == "/deaths");
	}

	private static bool Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } state
		&& state.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.True;

	private static string? Text(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } state
		&& state.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.String
			? value.GetString()
			: null;

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "<no reading>";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}
