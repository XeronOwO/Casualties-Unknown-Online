using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using CasualtiesUnknownOnline.AcceptanceSuite.Cases;

namespace CasualtiesUnknownOnline.AcceptanceSuite;

/// <summary>
/// The acceptance suite: one typed case per acceptance row, run against the real game. The suite
/// launches the game itself (or uses a session that is already up), drives it over the acceptance
/// channel, and judges only measured readings. Randomness is judged as a range, a visual row is not
/// automated, and a case that passes replaces the ticket it came from.
/// </summary>
internal static partial class Program
{
	private static void ReportUnhandled(string[] args, Exception exception)
	{
		try
		{
			var outputDirectory = string.Empty;
			for (var index = 0; index + 1 < args.Length; index++)
			{
				if (string.Equals(args[index], "--out", StringComparison.Ordinal))
				{
					outputDirectory = args[index + 1];
				}
			}

			var directory = string.IsNullOrWhiteSpace(outputDirectory)
				? Path.Combine(Path.GetTempPath(), "cuo-acceptance-crash")
				: Path.Combine(outputDirectory, "report");
			Directory.CreateDirectory(directory);
			var path = Path.Combine(directory, "crash-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".log");
			File.WriteAllText(path, exception.ToString());
			Console.Error.WriteLine("the suite crashed; its stack is at " + path);
			Console.Error.WriteLine(exception);
		}
		catch (Exception writeFailure) when (writeFailure is IOException or UnauthorizedAccessException)
		{
			Console.Error.WriteLine(exception);
		}
	}

	/// <summary>
	/// The entry point keeps one job: an unhandled exception is written down before it leaves. Two suites started side
	/// by side once exited with -532462766 and left nothing behind — the host tool's own stdout stayed empty because the
	/// crash happened inside this process (measured 2026-11-26 22:50, `.acceptance/par-a3`).
	/// </summary>
	private static async Task<int> Main(string[] args)
	{
		try
		{
			return await RunAsync(args).ConfigureAwait(false);
		}
		catch (Exception exception)
		{
			ReportUnhandled(args, exception);
			throw;
		}
	}

	private static async Task<int> RunAsync(string[] args)
	{
		// The manual driver lives in the suite's own action client now (the port of drive-in-process.ps1):
		// `--action`-style probes are `drive --url ... --action ...` here, and nothing about them is shell.
		if (args.Length > 0 && string.Equals(args[0], "drive", StringComparison.Ordinal))
		{
			return await DriveCommand.RunAsync(args[1..]).ConfigureAwait(false);
		}

		var options = Options.Parse(args);
		// Focused runs are the iteration loop: when the pair is already in a world, attach to it
		// instead of paying the cold setup again. The full batch stays fresh by default so one
		// case's leftovers cannot silently change the next judgement; --reuse opts the full batch
		// into the same fast path, --fresh forces a focused run back to a clean pair.
		var tryReuse = options.Reuse || (options.Suite is not ("all" or "core") && !options.Fresh);
		if (options.Problem is { } problem)
		{
			Console.Error.WriteLine(problem);
			Console.Error.WriteLine("usage: CasualtiesUnknownOnline.AcceptanceSuite [--list | --suite <names|core|all>] [--cost <InRun|NewWorld|ClientRestart>] [--reuse|--fresh] [--parallel-setup|--serial-setup] [--out <dir>] [--host <ws-url>] [--game-dir <dir>] [--member <id>] [--alt <ws-url>]");
			return 64;
		}

		if (options.List)
		{
			foreach (var acceptanceCase in CaseRegistry.All)
			{
				Console.WriteLine($"{acceptanceCase.Name}\t{acceptanceCase.Launch}\t{acceptanceCase.Cost}");
			}

			return 0;
		}

		// Acceptance is one run over every registered case, in the registry's order: a case that needs a
		// world, a restart or a first-world character declares that in Cost and the runner pays it there.
		var selected = CaseRegistry.Select(options.Suite);
		if (options.Cost is { Length: > 0 } costFilter)
		{
			var costs = costFilter.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			selected = [.. selected.Where(candidate => costs.Contains(candidate.Cost.ToString(), StringComparer.OrdinalIgnoreCase))];
		}

		if (selected.Count == 0)
		{
			Console.Error.WriteLine($"no case named '{options.Suite}'" + (options.Cost is { Length: > 0 } filter ? $" with cost '{filter}'" : string.Empty));
			return 64;
		}

		var outputDirectory = Path.GetFullPath(options.OutputDirectory ?? Path.Combine(RepositoryPaths.Root, ".acceptance", "suite"));
		Directory.CreateDirectory(outputDirectory);
		var suiteStartedUtc = DateTimeOffset.UtcNow;
		var results = new List<CaseResult>();
		var suiteClock = Stopwatch.StartNew();
		var sharedSetup = Stopwatch.StartNew();
		using var timeline = new Timeline(Path.Combine(outputDirectory, "timeline.txt"));
		timeline.Begin("suite");
		// Opened before the first case drives a client: an exit code cannot be read from a process that
		// is already gone, and the 2026-11-20 A3 member died between two socket calls (see the ledger).
		var clientExits = new ClientExitLedger(options.PidsPath);
		clientExits.Refresh();
		options = options with { ClientExits = clientExits };
		var session = new SessionDriver(options) { Timeline = timeline.Step };
		// The per-case marks cover only the case's own window. Everything the pair writes during setup,
		// a restart, the gap between cases or the teardown would otherwise be invisible: the 2026-11-15
		// member log carried 184,942 TurretScript errors after the suite had already reported 0/0. Mark
		// the whole run before the pair starts, then subtract the case windows at the end.
		var suiteLogStart = await MarkSuiteLogsAsync(session, options).ConfigureAwait(false);
		timeline.Begin("setup");
		var pairStartedUtc = DateTimeOffset.UtcNow;
		// A client that draws placeholders makes every later reading meaningless, so the run refuses to
		// start rather than spending twenty minutes proving nothing: the message names the client and the
		// label count, and the exit stays a clean refusal (measured 2026-11-22: the guest's preference
		// named a language file that was not on disk).
		string sessionNote;
		string memberNote;
		try
		{
			if (selected[0].StartsOwnWorld)
			{
				await session.EnsurePairLanguageAsync(CancellationToken.None).ConfigureAwait(false);
				sessionNote = "the first case starts its own world";
				memberNote = "the first case connects the member";
			}
			else
			{
				(sessionNote, memberNote) = tryReuse
					? await TryReusePairAsync(session).ConfigureAwait(false)
					: await session.EnsurePairAsync(CancellationToken.None).ConfigureAwait(false);
			}
		}
		catch (DriverException refusal) when (refusal.Message.Contains("draws placeholders", StringComparison.Ordinal))
		{
			Console.WriteLine($"FAIL the run cannot start: {refusal.Message}");
			return 2;
		}
		catch (Exception refusal) when (options.NoRelaunch)
		{
			Console.Error.WriteLine($"FAIL the managed pair could not start: {refusal}");
			return 2;
		}
		var pairReadyUtc = DateTimeOffset.UtcNow;
		if (session.MemberRelaunches > 0)
		{
			memberNote += $" (the member was recreated {session.MemberRelaunches} time(s) to join: a ghost world it could not leave is a finding)";
		}
		timeline.Step($"shared setup {sharedSetup.Elapsed.TotalSeconds:F1}s");
		timeline.End("setup");
		sharedSetup.Stop();
		Console.WriteLine($"session\t{sessionNote}");
		Console.WriteLine($"member\t{memberNote}");
		Console.WriteLine($"setup\t{sharedSetup.Elapsed.TotalSeconds:F1}s (shared pair)");
		WriteProgress(outputDirectory, $"suite\tstart\t{selected.Count} case(s)");
		var runChangedByTheLastRow = false;
		var leftByTheLastRow = CaseLeftovers.None;
		var previousCase = "the pair the batch started on";
		string? interruption = null;
		// The rules the batch starts with are the baseline a `Rules` rollback restores: read it before the first row can
		// write a switch. A row's own restore is skipped when it throws, so a failed row used to leave `allowPush`
		// changed for every later row and for the next batch (measured 2026-11-25, `HostRuleTogglesCase.cs:35-37`).
		var rulesBaseline = await session.ReadRuleSwitchesAsync(CancellationToken.None).ConfigureAwait(false);
		foreach (var acceptanceCase in selected)
		{
			WriteProgress(outputDirectory, $"case\tstart\t{acceptanceCase.Name}");
			results.Add(await RunAsync(acceptanceCase, options, outputDirectory, timeline, runChangedByTheLastRow, leftByTheLastRow, previousCase, rulesBaseline).ConfigureAwait(false));
			// The next row uses the recovered world and its own member id.
			runChangedByTheLastRow = acceptanceCase.LeavesTheRunChanged;
			// What the row changed without putting back travels with it into the next row's setup, which
			// undoes exactly that and proves it before the row's own body runs.
			leftByTheLastRow = acceptanceCase.Leaves;
			previousCase = acceptanceCase.Name;
			WriteProgress(outputDirectory, $"case\t{(results[^1].Passed ? "PASS" : "FAIL")}\t{acceptanceCase.Name}\t{results[^1].TotalMs / 1000:F1}s");
			interruption = results[^1].Interruption;
			if (!results[^1].Passed && interruption is null)
			{
				await TrySaveFailureLogsAsync(session, options, outputDirectory, acceptanceCase.Name).ConfigureAwait(false);
			}
			Console.WriteLine($"{acceptanceCase.Name}\t{(results[^1].Passed ? "PASS" : "FAIL")}\t{results[^1].Cost}\tsetup {results[^1].SetupMs / 1000:F1}s\tcase {results[^1].CaseMs / 1000:F1}s\ttotal {results[^1].TotalMs / 1000:F1}s\t{results[^1].Note}");
			if (interruption is not null)
			{
				WriteProgress(outputDirectory, "suite\tinterrupted\t" + interruption);
				break;
			}
			if (string.Equals(Environment.GetEnvironmentVariable("CUO_SUITE_PROBE"), "1", StringComparison.Ordinal))
			{
				await ProbeFingerprintAsync(options, acceptanceCase.Name).ConfigureAwait(false);
			}
		}

		var suiteLogs = interruption is null
			? await ReadSuiteLogsAsync(session, options, suiteLogStart, results).ConfigureAwait(false)
			: new SuiteLogs(null, null, null, null, interruption);
		suiteClock.Stop();
		var suiteFinishedUtc = DateTimeOffset.UtcNow;
		var passed = results.All(result => result.Passed) && suiteLogs.OutsideErrors == 0 && suiteLogs.Problem is null;
		timeline.End("suite", passed ? "ok" : "fail");
		var timelinePath = Path.Combine(outputDirectory, "timeline.txt");
		var reportPath = Path.Combine(outputDirectory, "report.md");
		await File.WriteAllTextAsync(reportPath, SuiteReport.Render(options, results, sharedSetup.Elapsed.TotalMilliseconds, suiteClock.Elapsed.TotalMilliseconds, suiteLogs, suiteStartedUtc, suiteFinishedUtc, pairStartedUtc, pairReadyUtc, timeline)).ConfigureAwait(false);
		await SuiteReport.WriteJsonAsync(Path.Combine(outputDirectory, "report.json"), options, results, sharedSetup.Elapsed.TotalMilliseconds, suiteClock.Elapsed.TotalMilliseconds, suiteLogs, suiteStartedUtc, suiteFinishedUtc, pairStartedUtc, pairReadyUtc, timeline, interruption,
			selected.Skip(results.Count).Select(candidate => candidate.Name)).ConfigureAwait(false);
		Console.WriteLine($"report: {reportPath}");
		Console.WriteLine($"timeline: {timelinePath}");
		if (suiteLogs.OutsideErrors > 0)
		{
			Console.WriteLine($"outside-case log errors: host {suiteLogs.HostOutside?.Errors ?? 0}, member {suiteLogs.MemberOutside?.Errors ?? 0}; see the report");
		}

		if (suiteLogs.Problem is { } logProblem)
		{
			Console.Error.WriteLine(logProblem);
		}

		return passed ? 0 : 1;
	}

	/// <summary>
	/// A run of every case takes long enough that someone has to be able to see where it is while it
	/// runs: the console is buffered whenever the harness captures it, so each case announces itself in
	/// progress.log as well. Appending and closing per line is what makes it readable from outside.
	/// </summary>
	private static void WriteProgress(string outputDirectory, string line)
	{
		try
		{
			File.AppendAllText(
				Path.Combine(outputDirectory, "progress.log"),
				string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss.fff}\t{1}{2}", DateTimeOffset.Now, line, Environment.NewLine));
		}
		catch (IOException)
		{
			// Progress is a courtesy for whoever watches the run; a locked file must not stop the suite.
		}
	}

	/// <summary>
	/// A failed row takes the host's own log with it: <c>latest.log</c> rotates on every client
	/// restart, so a reading taken after the run has lost the lines that explain the failure — the
	/// save rows failed with "the cut did not commit" and the cause was already gone when the run
	/// ended. Names are kept apart per row so a later row cannot overwrite the first failure's log.
	/// </summary>
	private static async Task SaveRowWindowAsync(
		SessionDriver session,
		Options options,
		string outputDirectory,
		string caseName,
		long mark,
		string side, CancellationToken cancellationToken)
	{
		var path = Path.Combine(outputDirectory, $"{side}-window-{caseName}.json");
		if (mark < 0)
		{
			await File.WriteAllTextAsync(path, $"the {side} log was not marked for this row, so its window is unknown").ConfigureAwait(false);
			return;
		}

		try
		{
			var url = string.Equals(side, "host", StringComparison.Ordinal) ? options.HostUrl : options.MemberUrl;
			var window = await session.LogSinceAsync(url, mark, cancellationToken).ConfigureAwait(false);
			var text = new StringBuilder();
			text.Append("errors: ").Append(window.Errors).Append('\n');
			text.Append("warnings: ").Append(window.Warnings).Append('\n');
			text.Append("first warning: ").Append(window.FirstWarning).Append('\n');
			text.Append("first error: ").Append(window.FirstError).Append('\n');
			await File.WriteAllTextAsync(path, text.ToString()).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is DriverException or IOException or InvalidOperationException or OperationCanceledException)
		{
			await File.WriteAllTextAsync(path, $"the {side} window could not be read: {exception.Message}").ConfigureAwait(false);
		}
	}

	/// <summary>
	/// The row's own log mark, kept for the failure artefact. The row writes it right after it marks
	/// both logs; a row that never marked has no entry, which the saver reports as unknown.
	/// </summary>
	private static readonly Dictionary<string, (long Host, long Member)> RowLogMarks = [with(StringComparer.Ordinal)];

	private static Task TrySaveFailureLogsAsync(
		SessionDriver session,
		Options options,
		string outputDirectory,
		string caseName) =>
		Task.WhenAll(
			TrySaveClientFailureLogAsync(session, options, outputDirectory, caseName, "host"),
			TrySaveClientFailureLogAsync(session, options, outputDirectory, caseName, "member"));

	private static async Task TrySaveClientFailureLogAsync(
		SessionDriver session,
		Options options,
		string outputDirectory,
		string caseName,
		string side)
	{
		var host = side == "host";
		var url = host ? options.HostUrl : options.MemberUrl;
		var path = Path.Combine(outputDirectory, $"{side}-log-{caseName}.json");
		using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
		if (RowLogMarks.TryGetValue(caseName, out var marks))
		{
			await SaveRowWindowAsync(session, options, outputDirectory, caseName,
				host ? marks.Host : marks.Member, side, timeout.Token).ConfigureAwait(false);
		}

		try
		{
			// The evaluator truncates large values. Keep each client's tail within its reply budget.
			var tail = await session.LogTailAsync(url, string.Empty, 12, timeout.Token).ConfigureAwait(false);
			await File.WriteAllTextAsync(path, tail?.ToString() ?? $"(the {side} answered no log lines)").ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is DriverException or IOException or InvalidOperationException or OperationCanceledException)
		{
			try
			{
				await File.WriteAllTextAsync(path, $"the {side} log could not be copied: {exception.Message}").ConfigureAwait(false);
			}
			catch (IOException)
			{
				// The case's verdict and the timeline are still available.
			}
		}
	}

	/// <summary>
	/// The focused-run fast path: attach to a pair that is already in a world instead of paying a
	/// cold world load. <c>--reuse</c> asks the full batch for the same path; <c>--fresh</c> turns it
	/// off. A pair that is not ready falls back to the normal setup and says so.
	/// </summary>
	private static async Task<(string HostNote, string MemberNote)> TryReusePairAsync(SessionDriver session)
	{
		try
		{
			return await session.ReusePairAsync(CancellationToken.None).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is DriverException or InvalidOperationException or IOException)
		{
			var pair = await session.EnsurePairAsync(CancellationToken.None).ConfigureAwait(false);
			return (pair.HostNote + $" (reuse failed: {exception.Message})", pair.MemberNote);
		}
	}

	/// <summary>
	/// Diagnostic (CUO_SUITE_PROBE=1): after each case, both clients re-capture the product's own
	/// block-table fingerprint and the two totals are printed, so the case that moves the host's
	/// table without the member's names itself.
	/// </summary>
	private static async Task ProbeFingerprintAsync(Options options, string label)
	{
		var totals = await Task.WhenAll(ReadTotalAsync(options.HostUrl), ReadTotalAsync(options.MemberUrl)).ConfigureAwait(false);
		Console.WriteLine($"probe\t{label}\thost={totals[0]}\tmember={totals[1]}");

		static async Task<string> ReadTotalAsync(string url)
		{
			await using var client = new DriverClient(url);
			await client.ConnectAsync(CancellationToken.None).ConfigureAwait(false);
			var answer = await client.RecipeAsync("world-fingerprint", null, CancellationToken.None).ConfigureAwait(false);
			return FingerprintTotal(answer);
		}
	}

	private static string FingerprintTotal(JsonElement? answer)
	{
		var line = answer is { ValueKind: JsonValueKind.Object } element
			&& element.TryGetProperty("fingerprint", out var value)
			&& value.ValueKind == JsonValueKind.String
				? value.GetString() ?? string.Empty
				: string.Empty;
		var at = line.LastIndexOf("total ", StringComparison.OrdinalIgnoreCase);
		if (at < 0)
		{
			return "-";
		}

		var start = at + "total ".Length;
		var end = start;
		while (end < line.Length && char.IsLetterOrDigit(line[end]))
		{
			end++;
		}

		return end > start ? line[start..end] : "-";
	}

	private static async Task<CaseResult> RunAsync(
		AcceptanceCase acceptanceCase,
		Options options,
		string outputDirectory,
		Timeline timeline,
		bool runChangedByTheLastRow,
		CaseLeftovers leftByTheLastRow,
		string previousCase,
		IReadOnlyDictionary<string, string> rulesBaseline)
	{
		var startedUtc = DateTimeOffset.UtcNow;
		timeline.Begin(acceptanceCase.Name);
		await using var host = new DriverClient(options.HostUrl);
		CaseContext? context = null;
		var connect = Stopwatch.StartNew();
		var run = new Stopwatch();
		var hostMark = -1L;
		var memberMark = -1L;
		string? markProblem = null;
		var caseBudget = TimeSpan.FromSeconds(240);
		using var caseDeadline = new CancellationTokenSource(caseBudget);
		var caseToken = caseDeadline.Token;
		try
		{
			await host.ConnectAsync(caseToken).ConfigureAwait(false);
			connect.Stop();
			// The row's own clock starts here, not at the case body: the setup is the largest part of a row
			// (measured 2026-11-25: a row that spans 10.1 s reported setup 3.7 s and case 0.0 s, because the
			// clock started after the guarantee, the pin and the marks, while the setup figure covered them).
			// Setup plus case must add up to the row's span, or the batch's cost reads short.
			run.Start();
			var caseSession = new SessionDriver(options) { Timeline = timeline.Step };
			context = new CaseContext(options, outputDirectory, host, caseSession, timeline);
			// The runner owns the world's lifetime: a case that verifies inside a world must find one,
			// whoever left the world last. Measured 2026-11-21: `character-solo-lock` left it as its
			// own verdict and the nine rows after it waited out their join budgets against a host that
			// was not hosting. The check is two state reads when the pair is live and pays the rebuild
			// in the case's setup when it is not.
			// The guarantee also undoes what the previous row declared it leaves, before it judges the
			// world live: a full bag fails the free-slot probe and used to pay a world rebuild
			// (measured 2026-11-25: overlay-sound cost 28.2 s of load after give-item filled all six
			// slots). A run change clears old per-world fixtures, but its final scene can still require a new world.
			var leftovers = runChangedByTheLastRow
				? leftByTheLastRow & (CaseLeftovers.RequiresNewWorld | CaseLeftovers.Rules | CaseLeftovers.Clock)
				: leftByTheLastRow;
			var runUnderTheRow = 0UL;
			if (acceptanceCase.StartsOwnWorld)
			{
				var processLeftovers = leftovers & (CaseLeftovers.Rules | CaseLeftovers.Clock);
				if (processLeftovers != CaseLeftovers.None)
				{
					context.Note(await caseSession.RollBackAsync(previousCase, processLeftovers, rulesBaseline, caseToken).ConfigureAwait(false));
				}

				timeline.Step("the case starts its own world");
			}
			else
			{
				context.Note(await caseSession.EnsureLiveWorldAsync(
					caseToken,
					leftovers,
					previousCase,
					rulesBaseline,
					acceptanceCase.NeedsDiggableGround).ConfigureAwait(false));
				await acceptanceCase.PrepareWorldAsync(context, caseToken).ConfigureAwait(false);
				var (runId, liveMember) = await caseSession.ReadCaseWorldAsync(caseToken).ConfigureAwait(false);
				if (runId == 0)
				{
					throw new InvalidOperationException("the case was given no active run");
				}

				runUnderTheRow = runId;
				if (liveMember is { Length: > 0 })
				{
					context.UseMember(liveMember);
				}
			}

			// The log mark is the case's own boundary: every warning/error after it is caused by this
			// case. A mark that cannot be read is a failed acceptance, not a zero count. The host and
			// the member are separate processes, so both marks are requested before either is awaited:
			// the two file reads must not be paid one after the other.
			var hostMarkTask = context.Session.LogOffsetAsync(options.HostUrl, caseToken);
			var memberMarkTask = context.Session.LogOffsetAsync(options.MemberUrl, caseToken);
			try
			{
				hostMark = await hostMarkTask.ConfigureAwait(false);
			}
			catch (Exception exception) when (exception is DriverException or IOException or InvalidOperationException)
			{
				markProblem = $"host log could not be marked: {exception.Message}";
			}

			try
			{
				memberMark = await memberMarkTask.ConfigureAwait(false);
			}
			catch (Exception exception) when (exception is DriverException or IOException or InvalidOperationException)
			{
				// A host-only case may legitimately have no member attached; the missing member count
				// is reported, never hidden, and the host count is still gated.
				memberMark = -1L;
				markProblem ??= $"member log could not be marked: {exception.Message}";
			}

			RowLogMarks[acceptanceCase.Name] = (hostMark, memberMark);

			await acceptanceCase.RunAsync(context, caseToken).ConfigureAwait(false);
			caseToken.ThrowIfCancellationRequested();

			if (runUnderTheRow != 0 && !acceptanceCase.LeavesTheRunChanged)
			{
				var (runAfterTheCase, _) = await caseSession.ReadCaseWorldAsync(caseToken).ConfigureAwait(false);
				if (runAfterTheCase != runUnderTheRow)
				{
					throw new InvalidOperationException($"the row started on run {runUnderTheRow} and ended on run {runAfterTheCase}");
				}
			}

			run.Stop();
			var setup = context.Session.SetupMilliseconds;
			var caseMs = Math.Max(0, run.Elapsed.TotalMilliseconds - setup);
			var (hostLogs, memberLogs, logProblem) = await ReadLogsAsync(context.Session, options, hostMark, memberMark, markProblem).ConfigureAwait(false);
			var logFailure = JudgeLogs(acceptanceCase, hostLogs, memberLogs, logProblem);
			timeline.End(acceptanceCase.Name, logFailure is null ? "ok" : "fail");
			return new CaseResult(
				acceptanceCase.Name,
				acceptanceCase.Cost,
				logFailure is null,
				logFailure ?? "ok",
				connect.Elapsed.TotalMilliseconds,
				setup,
				caseMs,
				context.Readings,
				context.Notes,
				hostLogs,
				memberLogs,
				startedUtc,
				DateTimeOffset.UtcNow);
		}
		// Each case owns its deadlines, including shorter cancellation tokens used by fixture cleanup.
		catch (Exception exception)
		{
			connect.Stop();
			run.Stop();
			var setup = context?.Session.SetupMilliseconds ?? 0;
			var caseMs = Math.Max(0, run.Elapsed.TotalMilliseconds - setup);
			timeline.Step(exception.Message);
			var unresponsive = options.NoRelaunch && (caseDeadline.IsCancellationRequested || exception is OperationCanceledException or DriverTimeoutException or TimeoutException or ClientEndedException)
				? await CheckManagedClientsAsync(context?.Session ?? new SessionDriver(options), options).ConfigureAwait(false)
				: [];
			var (hostLogs, memberLogs, logProblem) = unresponsive.Length > 0
				? (null, null, "case log counts unavailable after a client stopped responding")
				: context is null
				? (null, null, (string?)null)
				: await ReadLogsAsync(context.Session, options, hostMark, memberMark, markProblem).ConfigureAwait(false);
			var detail = caseDeadline.IsCancellationRequested
				? $"the case exceeded its {caseBudget.TotalSeconds:F0} s budget and stopped"
				: exception is OperationCanceledException
				? $"an operation within the case was cancelled before the case deadline: {exception.Message}"
				: exception is DriverException or AssertionException or TimeoutException
				? exception.Message
				: exception.GetType().Name + ": " + exception.Message;
			var note = detail + (logProblem is null ? string.Empty : $" ({logProblem})");
			timeline.End(acceptanceCase.Name, "fail");
			return new CaseResult(
				acceptanceCase.Name,
				acceptanceCase.Cost,
				false,
				note,
				connect.Elapsed.TotalMilliseconds,
				setup,
				caseMs,
				context?.Readings ?? new Dictionary<string, string>(StringComparer.Ordinal),
				context?.Notes ?? [],
				hostLogs,
				memberLogs,
				startedUtc,
				DateTimeOffset.UtcNow)
			{ UnresponsiveEndpoints = unresponsive };
		}
		finally
		{
			if (context is not null)
			{
				await context.DisposeAsync().ConfigureAwait(false);
			}
		}
	}

	private static async Task<string[]> CheckManagedClientsAsync(SessionDriver session, Options options)
	{
		using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(8));
		var unavailable = await Task.WhenAll(CheckAsync(options.HostUrl), CheckAsync(options.MemberUrl)).ConfigureAwait(false);
		return [.. unavailable.OfType<string>()];

		async Task<string?> CheckAsync(string url)
		{
			try
			{
				var state = await session.ActionAsync(url, "state", deadline.Token).ConfigureAwait(false);
				return SessionDriver.StateTrue(state, "ok") ? null : url;
			}
			catch (Exception exception) when (exception is DriverException or OperationCanceledException or IOException or InvalidOperationException)
			{
				return url;
			}
		}
	}

	private static async Task<(LogCounts? Host, LogCounts? Member, string? Problem)> ReadLogsAsync(
		SessionDriver session,
		Options options,
		long hostMark,
		long memberMark,
		string? existingProblem)
	{
		LogCounts? hostLogs = null;
		LogCounts? memberLogs = null;
		var problem = existingProblem;
		// The two counts are independent reads in two processes: ask both before awaiting either.
		var hostLogsTask = hostMark >= 0 ? session.LogSinceAsync(options.HostUrl, hostMark, CancellationToken.None) : null;
		var memberLogsTask = memberMark >= 0 ? session.LogSinceAsync(options.MemberUrl, memberMark, CancellationToken.None) : null;
		if (hostLogsTask is not null)
		{
			try
			{
				hostLogs = await hostLogsTask.ConfigureAwait(false);
			}
			catch (Exception exception) when (exception is DriverException or IOException or InvalidOperationException)
			{
				problem ??= $"host log count failed: {exception.Message}";
			}
		}

		if (memberLogsTask is not null)
		{
			try
			{
				memberLogs = await memberLogsTask.ConfigureAwait(false);
			}
			catch (Exception exception) when (exception is DriverException or IOException or InvalidOperationException)
			{
				problem ??= $"member log count failed: {exception.Message}";
			}
		}

		return (hostLogs, memberLogs, problem);
	}

	private static async Task<(long Host, long Member, string? Problem)> MarkSuiteLogsAsync(SessionDriver session, Options options)
	{
		long hostMark = -1;
		long memberMark = -1;
		string? problem = null;
		var hostMarkTask = session.LogOffsetAsync(options.HostUrl, CancellationToken.None);
		var memberMarkTask = session.LogOffsetAsync(options.MemberUrl, CancellationToken.None);
		try
		{
			hostMark = await hostMarkTask.ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is DriverException or IOException or InvalidOperationException)
		{
			problem = $"the suite could not mark the host log: {exception.Message}";
		}

		try
		{
			memberMark = await memberMarkTask.ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is DriverException or IOException or InvalidOperationException)
		{
			problem ??= $"the suite could not mark the member log: {exception.Message}";
		}

		return (hostMark, memberMark, problem);
	}

	private static async Task<SuiteLogs> ReadSuiteLogsAsync(
		SessionDriver session,
		Options options,
		(long Host, long Member, string? Problem) start,
		IReadOnlyList<CaseResult> results)
	{
		var problem = start.Problem;
		LogCounts? hostTotal = null;
		LogCounts? memberTotal = null;
		var hostTotalTask = start.Host >= 0 ? session.LogSinceAsync(options.HostUrl, start.Host, CancellationToken.None) : null;
		var memberTotalTask = start.Member >= 0 ? session.LogSinceAsync(options.MemberUrl, start.Member, CancellationToken.None) : null;
		if (hostTotalTask is not null)
		{
			try
			{
				hostTotal = await hostTotalTask.ConfigureAwait(false);
			}
			catch (Exception exception) when (exception is DriverException or IOException or InvalidOperationException)
			{
				problem ??= $"the suite's host log count failed: {exception.Message}";
			}
		}

		if (memberTotalTask is not null)
		{
			try
			{
				memberTotal = await memberTotalTask.ConfigureAwait(false);
			}
			catch (Exception exception) when (exception is DriverException or IOException or InvalidOperationException)
			{
				problem ??= $"the suite's member log count failed: {exception.Message}";
			}
		}

		if (start.Host < 0 || start.Member < 0)
		{
			problem ??= "the suite could not mark both logs; setup and between-case errors cannot be proven absent";
		}

		var caseHostWarnings = results.Sum(result => result.HostLogs?.Warnings ?? 0);
		var caseHostErrors = results.Sum(result => result.HostLogs?.Errors ?? 0);
		var caseMemberWarnings = results.Sum(result => result.MemberLogs?.Warnings ?? 0);
		var caseMemberErrors = results.Sum(result => result.MemberLogs?.Errors ?? 0);
		var hostOutside = hostTotal is null
			? null
			: new LogCounts(
				Math.Max(0, hostTotal.Warnings - caseHostWarnings),
				Math.Max(0, hostTotal.Errors - caseHostErrors),
				hostTotal.FirstWarning,
				hostTotal.FirstError);
		var memberOutside = memberTotal is null
			? null
			: new LogCounts(
				Math.Max(0, memberTotal.Warnings - caseMemberWarnings),
				Math.Max(0, memberTotal.Errors - caseMemberErrors),
				memberTotal.FirstWarning,
				memberTotal.FirstError);
		return new SuiteLogs(hostTotal, memberTotal, hostOutside, memberOutside, problem);
	}

	private static string? JudgeLogs(AcceptanceCase acceptanceCase, LogCounts? hostLogs, LogCounts? memberLogs, string? problem)
	{
		if (problem is not null)
		{
			return problem;
		}

		if (hostLogs is null)
		{
			return "the host log count is unavailable; the case cannot prove it wrote no errors";
		}

		var errors = hostLogs.Errors + (memberLogs?.Errors ?? 0);
		var warnings = hostLogs.Warnings + (memberLogs?.Warnings ?? 0);
		if (errors > acceptanceCase.AllowedErrors)
		{
			return $"log errors: {errors} (allowed {acceptanceCase.AllowedErrors}); host: {hostLogs.FirstError}; member: {memberLogs?.FirstError}";
		}

		if (acceptanceCase.AllowedWarnings >= 0 && warnings > acceptanceCase.AllowedWarnings)
		{
			return $"log warnings: {warnings} (allowed {acceptanceCase.AllowedWarnings}); host: {hostLogs.FirstWarning}; member: {memberLogs?.FirstWarning}";
		}

		return null;
	}
}

internal sealed class CaseContext(Options options, string outputDirectory, DriverClient host, SessionDriver session, Timeline timeline) : IAsyncDisposable
{
	private readonly Options _options = options;
	private readonly Timeline _timeline = timeline;
	private readonly Dictionary<string, string> _readings = [with(StringComparer.Ordinal)];
	private readonly List<string> _notes = [];
	private DriverClient? _member;
	private string? _memberId = options.MemberId;

	public DriverClient Host { get; } = host;
	public SessionDriver Session { get; } = session;

	public string OutputDirectory { get; } = outputDirectory;

	public string? SaveRoot => _options.HostSaveRoot ?? _options.SaveRoot;

	public string ResolveHostSavePath(string path) => RebaseSavePath(path, _options.SaveRoot, SaveRoot);

	public string ReportedHostSavePath(string path) => RebaseSavePath(path, SaveRoot, _options.SaveRoot);

	private static string RebaseSavePath(string path, string? source, string? destination)
	{
		if (source is null || destination is null)
		{
			throw new InvalidOperationException("Save paths require a scratch save root.");
		}

		var relative = Path.GetRelativePath(source, path);
		if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
		{
			throw new InvalidOperationException("The host named a save path outside the run's scratch saves: " + path);
		}

		return Path.Combine(Path.GetFullPath(destination), relative);
	}

	public string? PidsPath => _options.PidsPath;

	public IReadOnlyList<string> Notes => _notes;

	public IReadOnlyDictionary<string, string> Readings => _readings;

	public string MemberId =>
		_memberId ?? throw new InvalidOperationException("the case needs --member (the id the host shows for the member)");

	/// <summary>Takes the member the host currently reports (a restart gives it a new session id).</summary>
	public void UseMember(string memberId) => _memberId = memberId;

	// Zero drains queued reliable messages in order. Clear the fixture only after the peers have converged.
	public async Task SetHostDelayAsync(string? delay, CancellationToken token)
	{
		var result = await RecipeAsync("net-conditions", token, ("mode", delay == null ? "clear" : "set"),
			("latencyMs", delay ?? "0"), ("jitterMs", "0"), ("lossPercent", "0"));
		Read("host delay " + (delay ?? "off"), result);
		if (result is not { } state || !state.GetProperty("ok").GetBoolean() || state.GetProperty("enabled").GetBoolean() != (delay != null)
			|| state.GetProperty("latencyMs").ToString() != (delay ?? "0"))
		{
			throw new AssertionException("cannot configure host latency: " + result);
		}
	}

	public async Task RejoinMemberAsync(CancellationToken token)
	{
		var before = await Session.ReadCaseWorldAsync(token).ConfigureAwait(false);
		if (before.RunId == 0 || before.MemberId != MemberId)
		{
			throw new AssertionException("the original pair left the run");
		}

		await Session.LeaveMemberSessionAndWorldAsync(token).ConfigureAwait(false);
		var remaining = await Session.WaitForMemberRemovedAsync(MemberId, token).ConfigureAwait(false);
		if (remaining is not { Length: 0 })
		{
			throw new AssertionException("the host did not see the member leave");
		}

		Note(await Session.EnsureMemberAsync(token).ConfigureAwait(false));
		await WaitForMemberBodyAsync(token).ConfigureAwait(false);
		var after = await Session.ReadCaseWorldAsync(token).ConfigureAwait(false);
		if (before.RunId != after.RunId)
		{
			throw new AssertionException("the host changed runs during rejoin");
		}

		UseMember(after.MemberId ?? throw new AssertionException("missing guest after rejoin"));
		Note($"run {after.RunId} rejoined by {MemberId}");
	}

	public async Task<DriverClient> MemberAsync(CancellationToken cancellationToken)
	{
		if (_member is null)
		{
			_member = new DriverClient(_options.MemberUrl);
			await _member.ConnectAsync(cancellationToken).ConfigureAwait(false);
		}

		return _member;
	}

	public async Task<JsonElement?> MemberLogTailAsync(string match, int count, CancellationToken cancellationToken) => await Session.LogTailAsync(Session.MemberUrl, match, count, cancellationToken).ConfigureAwait(false);

	public async Task<JsonElement?> MemberRecipeAsync(string name, CancellationToken cancellationToken, params (string Key, string Value)[] args)
	{
		var member = await MemberAsync(cancellationToken).ConfigureAwait(false);
		var dictionary = args.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
		return await member.RecipeAsync(name, dictionary, cancellationToken).ConfigureAwait(false);
	}

	public string HostLogPath =>
		(_options.HostRoot ?? _options.GameDir) is { } gameDir
			? Path.Combine(gameDir, "BepInEx", "LogOutput.log")
			: throw new InvalidOperationException("the case needs --game-dir (the release install) to read the host log");

	/// <summary>
	/// The host's dated log (<c>latest.log</c>), which — unlike <see cref="HostLogPath"/> — carries a
	/// <c>[yyyy-MM-dd HH:mm:ss.fff]</c> stamp on every line. A row that has to prove a line was written
	/// after its own gesture needs that stamp, because the undated file cannot tell a fresh line from one a
	/// previous run left behind (measured 2026-11-25: the refusal was on disk and the row could not date it).
	/// </summary>
	public string HostDatedLogPath =>
		(_options.HostRoot ?? _options.GameDir) is { } datedGameDir
			? Path.Combine(datedGameDir, "BepInEx", "logs", "latest.log")
			: throw new InvalidOperationException("the case needs --game-dir (the release install) to read the host log");

	public async Task<string[]> ActivePageLabelsAsync(CancellationToken cancellationToken)
	{
		var reading = await RecipeAsync("online-window-review", cancellationToken, ("language", "read")).ConfigureAwait(false);
		if (reading is not { ValueKind: JsonValueKind.Object } page || !page.TryGetProperty("page", out var labels))
		{
			throw new AssertionException("could not read the active window content: " + reading);
		}

		return [.. labels.EnumerateArray().Select(label => label.GetString() ?? "")];
	}

	public Task<JsonElement?> RecipeAsync(string name, CancellationToken cancellationToken, params (string Key, string Value)[] args)
	{
		var dictionary = args.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
		return Host.RecipeAsync(name, dictionary, cancellationToken);
	}

	/// <summary>
	/// The host's own body is the anchor every placement reads. The run's start answers before the
	/// body exists, and a case that read a zero position would place the member at the world origin.
	/// </summary>
	public async Task<JsonElement?> WaitForHostBodyAsync(CancellationToken cancellationToken)
	{
		var deadline = Stopwatch.StartNew();
		while (deadline.Elapsed < TimeSpan.FromSeconds(30))
		{
			var body = await RecipeAsync("body-read", cancellationToken).ConfigureAwait(false);
			if (body is { ValueKind: JsonValueKind.Object } element
				&& element.TryGetProperty("localBody", out var local)
				&& local.ValueKind == JsonValueKind.Object
				&& local.TryGetProperty("positionX", out var px) && px.TryGetDouble(out var x)
				&& local.TryGetProperty("positionY", out var py) && py.TryGetDouble(out var y)
				&& (x != 0 || y > 0))
			{
				return body;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken).ConfigureAwait(false);
		}

		return null;
	}

	/// <summary>
	/// A scene that has just loaded projects the item rows before the objects exist; a give or a dose
	/// sent during that window answers ok and never reaches the body (measured: the custody line read
	/// `objects=0 mismatches=407`, then `objects=407 mismatches=0` seconds later). The case waits for
	/// the host's own custody line to report convergence AFTER the case started reading the log.
	/// </summary>
	/// <summary>Waits until the member's own client reports a spawned body (the seeded limbs live on it).</summary>
	public async Task WaitForMemberBodyAsync(CancellationToken cancellationToken)
	{
		for (var attempt = 0; attempt < 30; attempt++)
		{
			var state = await MemberRecipeAsync("body-read", cancellationToken).ConfigureAwait(false);
			if (state is { ValueKind: JsonValueKind.Object } body
				&& body.TryGetProperty("localBody", out var local)
				&& local.ValueKind == JsonValueKind.Object
				&& local.TryGetProperty("positionY", out var y)
				&& y.ValueKind == JsonValueKind.Number
				&& y.GetDouble() != 0)
			{
				return;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		throw new InvalidOperationException("the member's own body did not spawn");
	}

	/// <summary>
	/// Gives the member a whole body by starting a fresh run, then re-reads who the member is and waits
	/// for the new body. A severed limb never heals back, so a row that needs one the batch has already
	/// taken cannot be repaired on the maimed body: it asks for a new character instead of failing
	/// (measured 2026-11-22, `every-16`: `medical-tourniquet` spent 57.1 s on fallbacks and then failed
	/// with "no limb of the member's body has a lower-limb chain and can take a tourniquet").
	/// </summary>
	public async Task StartFreshBodyAsync(CancellationToken cancellationToken)
	{
		Note("starting a fresh run so the member has a whole body");
		await Session.StartFreshRunAsync(cancellationToken).ConfigureAwait(false);
		if (await Session.SingleMemberIdAsync(cancellationToken).ConfigureAwait(false) is { Length: > 0 } member)
		{
			UseMember(member);
		}

		await WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);
	}
	public async Task WaitForCustodyAsync(CancellationToken cancellationToken)
	{
		var path = HostLogPath;
		if (!File.Exists(path))
		{
			return;
		}

		// The projection logs a clean line only on the transition to clean. A case that starts in an
		// already-converged world must read that line instead of waiting for a second one that will
		// never be written: the old wait cost 25 s per custody case. Only the LAST custody line of
		// this world decides — a mismatch after the clean line means the world moved again.
		var length = new FileInfo(path).Length;
		var from = Math.Max(Session.WorldStartLogOffset, length - 65536);
		var lastCustody = LastCustodyLine(ReadFrom(path, from));
		if (lastCustody is not null && lastCustody.Contains("mismatches=0", StringComparison.Ordinal))
		{
			return;
		}

		var offset = lastCustody is null ? Math.Max(Session.WorldStartLogOffset, length) : length;
		var deadline = Stopwatch.StartNew();
		while (deadline.Elapsed < TimeSpan.FromSeconds(1))
		{
			if (File.Exists(path) && new FileInfo(path).Length > offset)
			{
				var tail = LastCustodyLine(ReadFrom(path, offset));
				if (tail is not null)
				{
					if (tail.Contains("mismatches=0", StringComparison.Ordinal))
					{
						return;
					}

					offset = new FileInfo(path).Length;
				}
			}

			await Task.Delay(TimeSpan.FromMilliseconds(400), cancellationToken).ConfigureAwait(false);
		}

		Note("the custody projection reported a mismatch and no clean transition within 1 s; continuing with the case's own assertions");
	}

	private static string? LastCustodyLine(string text)
	{
		var lines = text.Split('\n');
		for (var i = lines.Length - 1; i >= 0; i--)
		{
			if (lines[i].Contains("[ItemCustody]", StringComparison.Ordinal))
			{
				return lines[i];
			}
		}

		return null;
	}

	private static string ReadFrom(string path, long offset)
	{
		using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
		stream.Seek(offset, SeekOrigin.Begin);
		using var reader = new StreamReader(stream);
		return reader.ReadToEnd();
	}

	public void Read(string key, JsonElement? reading)
	{
		var text = reading?.GetRawText() ?? "null";
		// Host and member probes finish concurrently. Keep each result and its timeline entry together.
		lock (_readings)
		{
			_readings[key] = text;
			AppendNote($"{key} = {text}");
		}
	}

	public void Note(string text)
	{
		lock (_readings)
		{
			AppendNote(text);
		}
	}

	private void AppendNote(string text)
	{
		_notes.Add(text);
		_timeline.Step(text);
	}

	/// <summary>
	/// Empties the player's body slots through the game's own drop entry, so a case that needs a
	/// fresh item has somewhere to put it. Every case that provides an item owns its own room.
	/// </summary>
	/// <summary>
	/// The nearest cell around the given point that the game's own damage path can change: block 0 is air and
	/// block 14 is the life pod's shell, whose BlockInfo row does not exist, so a damage call on it throws.
	/// The band reaches above the body as well — a host that spawned inside the pod's cave sees air below it
	/// and the shell on every side (measured 2026-11-13).
	/// </summary>
	public async Task<(int X, int Y, int Block)?> FindBreakableCellAsync(int startX, int startY, CancellationToken cancellationToken,
		int minOffset = 1, int radius = 16)
	{
		var read = await RecipeAsync("block-find-breakable", cancellationToken, ("count", "1"),
			("minOffset", minOffset.ToString(CultureInfo.InvariantCulture)),
			("radius", radius.ToString(CultureInfo.InvariantCulture))).ConfigureAwait(false);
		if (read is not { ValueKind: JsonValueKind.Object } root
			|| !root.TryGetProperty("cells", out var cells)
			|| cells.ValueKind != JsonValueKind.Array
			|| cells.GetArrayLength() == 0)
		{
			Read("scan " + startX + "," + startY, read);
			return null;
		}

		var cell = cells[0];
		if (!cell.TryGetProperty("x", out var xValue) || xValue.ValueKind != JsonValueKind.Number
			|| !cell.TryGetProperty("y", out var yValue) || yValue.ValueKind != JsonValueKind.Number
			|| !cell.TryGetProperty("block", out var blockValue) || blockValue.ValueKind != JsonValueKind.Number)
		{
			Read("scan " + startX + "," + startY, read);
			return null;
		}

		var x = (int)xValue.GetDouble();
		var y = (int)yValue.GetDouble();
		var block = (int)blockValue.GetDouble();
		Read("scan " + x + "," + y, read);
		return (x, y, block);
	}

	public async Task ClearBodyAsync(CancellationToken cancellationToken)
	{
		var bag = await RecipeAsync("body-items", cancellationToken).ConfigureAwait(false);
		Read("body-items", bag); if (bag is not { ValueKind: JsonValueKind.Object } element
			|| !element.TryGetProperty("ids", out var ids)
			|| ids.ValueKind != JsonValueKind.String)
		{
			return;
		}

		foreach (var entry in (ids.GetString() ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries))
		{
			var slot = entry.Split(':', 2)[0];
			if (!int.TryParse(slot, out _))
			{
				continue;
			}

			await RecipeAsync("item-drop-hand", cancellationToken, ("slot", slot)).ConfigureAwait(false);
			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// The member's own bag, emptied through its client's drop entry: a member that survived an
	/// earlier case carries whatever it picked up, and a full bag refuses the next pickup.
	/// </summary>
	public async Task ClearMemberBodyAsync(CancellationToken cancellationToken)
	{
		var bag = await MemberRecipeAsync("body-items", cancellationToken).ConfigureAwait(false);
		Read("member-body-items", bag);
		if (bag is not { ValueKind: JsonValueKind.Object } element
			|| !element.TryGetProperty("ids", out var ids)
			|| ids.ValueKind != JsonValueKind.String)
		{
			return;
		}

		foreach (var entry in (ids.GetString() ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries))
		{
			var slot = entry.Split(':', 2)[0];
			if (!int.TryParse(slot, out _))
			{
				continue;
			}

			await MemberRecipeAsync("item-drop-hand", cancellationToken, ("slot", slot)).ConfigureAwait(false);
			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}
	}

	public async ValueTask DisposeAsync()
	{
		if (_member is not null)
		{
			await _member.DisposeAsync().ConfigureAwait(false);
		}
	}
}

internal abstract class AcceptanceCase
{
	public abstract string Name { get; }

	public virtual LaunchKind Launch => LaunchKind.Warm;

	/// <summary>The case arranges its own world and can start with both clients at the menu.</summary>
	public virtual bool StartsOwnWorld => false;

	/// <summary>Finish any scene-specific setup before the suite records the run and member that must survive the case.</summary>
	public virtual Task PrepareWorldAsync(CaseContext context, CancellationToken cancellationToken) => Task.CompletedTask;

	/// <summary>
	/// True when the row leaves the run itself changed — it continued a save, restarted the host, ended
	/// the run or descended a layer. The next row uses the world recovered by the fixture.
	/// </summary>
	public virtual bool LeavesTheRunChanged => RunChangingRows.Contains(Name);

	/// <summary>
	/// The rows that continue a save, restart the host, end the run or descend a layer. Kept by name in
	/// one place so the list is auditable; a row overrides <see cref="LeavesTheRunChanged"/> when it
	/// changes the run for a different reason.
	/// </summary>
	private static readonly HashSet<string> RunChangingRows =
	[
		with(StringComparer.Ordinal),
		"flare-continue",
		"save-continue",
		"save-write-interrupted",
		"save-continue-reentry",
		"player-deaths",
		"host-after-continue",
		"host-crash-restart",
		"two-member-continue",
		"run-end",
		"character-choice",
		"character-solo-lock",
		"role-clearing",
		"last-layer-gate",
		"layer-panel",
	];

	/// <summary>
	/// What the case costs the suite. <see cref="CaseCost.InRun"/> cases verify inside one world and
	/// restore their own mutation; <see cref="CaseCost.NewWorld"/> cases need a fresh run or end the
	/// world; <see cref="CaseCost.ClientRestart"/> cases recreate a game process.
	/// The report groups by this value so a fast regression run can select only the cheap group.
	/// </summary>
	public virtual CaseCost Cost => CaseCost.InRun;

	/// <summary>
	/// What this case leaves for the next row (see <see cref="CaseLeftovers"/>). Declare a fact when the row changes it
	/// and does not put it back on every path — including the failure paths, where a row's own restore is skipped.
	/// Over-declaring costs one game verb and one probe in the next row's setup; under-declaring hands the next row a
	/// world the row before it made, which is how rows that pass alone failed in the batch (measured 2026-11-25).
	/// </summary>
	public virtual CaseLeftovers Leaves => CaseLeftovers.None;

	/// <summary>
	/// Whether the row's own reading needs a cell of diggable ground under the pair (the block family: it breaks,
	/// places or swings at a block). Only those rows pay the guarantee's ground probe and, when the world has none
	/// within reach, the host's move to a cell it can dig; every other row was paying that repair for a precondition
	/// it never reads (measured 2026-11-26: twelve repairs in a twenty-row slice, and one row failed its setup inside
	/// a repair it did not need).
	/// </summary>
	public virtual bool NeedsDiggableGround => false;


	// (No "runs in the batch" switch: acceptance is one run over every registered case — a case that
	// costs a world restart says so in Cost, and the runner pays it there instead of hiding the case.)

	/// <summary>
	/// The error lines this case is allowed to cause. Zero is the default: an error is a finding,
	/// and the case must fail even when its behavioural readings happened to pass.
	/// </summary>
	public virtual int AllowedErrors => 0;

	/// <summary>
	/// The warning lines this case is allowed to cause. A negative value means "report only": the
	/// count is visible in the report but not gated. A case with a known recurring warning must
	/// declare a finite budget and name the warning rather than filter it out.
	/// </summary>
	public virtual int AllowedWarnings => -1;

	public abstract Task RunAsync(CaseContext context, CancellationToken cancellationToken);
}

internal enum LaunchKind
{
	Warm,
	Fresh,
	Restart,
}

internal enum CaseCost
{
	InRun,
	NewWorld,
	ClientRestart,
}

/// <summary>
/// What a case leaves behind in the shared run, one flag per fact the next row would otherwise start inside.
/// </summary>
/// <remarks>
/// The batch runs every row in one world (<c>docs/acceptance/AGENTS.md</c> rule 10): a fresh run is paid only when
/// the previous case left or changed the run. Every other fact a row changes has to be undone between rows, and the
/// row that changed it is the only one that knows what it changed — hence a declaration, not a sweep the runner
/// guesses at. The runner undoes a declared fact through the game's own entry point (the <c>/heal</c> verb,
/// <c>Body.DropItem</c>, <c>/gamerule</c>, <c>Time.timeScale</c>, <c>PauseHandler.isPaused</c>, the body's own
/// transform) and then proves with a probe that the undo took, before the next row's own body runs.
/// Panels are not declared: the runner closes our window for every row
/// (<c>SessionDriver.EnsureLiveWorldAsync</c>), because the window holds the game's own pointer and keys.
/// </remarks>
[Flags]
internal enum CaseLeftovers
{
	/// <summary>The row hands the next one the world as it found it.</summary>
	None = 0,

	/// <summary>Injury, bleeding, a seeded wound, pain or a missing limb on either body.</summary>
	Body = 1,

	/// <summary>Items in either body's carried set (the bag).</summary>
	Bag = 2,

	/// <summary>An item left in either body's hand.</summary>
	Hands = 4,

	/// <summary>A body left away from the host's side, so a gesture that needs the pair together reads nothing.</summary>
	Position = 8,

	/// <summary>A <c>/gamerule</c> switch the run did not start with.</summary>
	Rules = 16,

	/// <summary>A time scale or a pause the row set, which every later wait then measures against.</summary>
	Clock = 32,

	/// <summary>The remaining world cannot support ordinary play, even when the room is connected.</summary>
	RequiresNewWorld = 64,
}

internal sealed record CaseResult(
	string Name,
	CaseCost Cost,
	bool Passed,
	string Note,
	double ConnectMs,
	double SetupMs,
	double CaseMs,
	IReadOnlyDictionary<string, string> Readings,
	IReadOnlyList<string> Notes,
	LogCounts? HostLogs,
	LogCounts? MemberLogs,
	DateTimeOffset StartedUtc,
	DateTimeOffset FinishedUtc)
{
	public double TotalMs => ConnectMs + SetupMs + CaseMs;
	public string[] UnresponsiveEndpoints { get; init; } = [];
	public string? Interruption => UnresponsiveEndpoints.Length == 0 ? null
		: $"Managed group stopped after its case failed. No response to a state probe from {string.Join(", ", UnresponsiveEndpoints)}.";
}

/// <summary>
/// The whole-run log count. The case rows cover only the case's own window; this row covers the
/// pair's setup, restarts, gaps, and teardown, where a stale object can throw without any case
/// owning it. <see cref="HostOutside"/> and <see cref="MemberOutside"/> are the totals minus the
/// windows the case rows counted; a non-zero outside error fails the suite.
/// </summary>
internal sealed record SuiteLogs(
	LogCounts? HostTotal,
	LogCounts? MemberTotal,
	LogCounts? HostOutside,
	LogCounts? MemberOutside,
	string? Problem)
{
	public int OutsideErrors => (HostOutside?.Errors ?? 0) + (MemberOutside?.Errors ?? 0);

	public int OutsideWarnings => (HostOutside?.Warnings ?? 0) + (MemberOutside?.Warnings ?? 0);
}

internal static class SuiteReport
{
	public static string Render(Options options, IReadOnlyList<CaseResult> results, double sharedSetupMs, double totalMs, SuiteLogs suiteLogs, DateTimeOffset startedUtc, DateTimeOffset finishedUtc, DateTimeOffset pairStartedUtc, DateTimeOffset pairReadyUtc, Timeline timeline)
	{
		var builder = new StringBuilder();
		builder.AppendLine("# Acceptance suite report");
		builder.AppendLine();
		builder.AppendLine($"- Host: `{options.HostUrl}`");
		builder.AppendLine($"- Start (UTC): `{Timestamp(startedUtc)}`");
		builder.AppendLine($"- Pair start (UTC): `{Timestamp(pairStartedUtc)}`");
		builder.AppendLine($"- Pair ready (UTC): `{Timestamp(pairReadyUtc)}`");
		builder.AppendLine($"- Finish (UTC): `{Timestamp(finishedUtc)}`");
		builder.AppendLine($"- Wall time: {Seconds(totalMs)} s (shared pair setup {Seconds(sharedSetupMs)} s)");
		var metadata = BuildMetadata.Read(options.GameDir);
		builder.AppendLine($"- Build: game `{metadata.GameBuild ?? "unknown"}`, mod `{metadata.ModBuild ?? "unknown"}`, artifact `{metadata.Artifact ?? "unknown"}`");
		var notRun = CaseRegistry.All
			.Where(candidate => !results.Any(result => string.Equals(result.Name, candidate.Name, StringComparison.Ordinal)))
			.Select(candidate => candidate.Name)
			.ToList();
		builder.AppendLine(notRun.Count == 0
			? "- Cases: every registered case ran."
			: $"- Cases NOT run by this selection: {string.Join(", ", notRun)}.");
		builder.AppendLine();
		builder.Append(timeline.Render());
		builder.AppendLine($"- Logs outside cases: host {Counts(suiteLogs.HostOutside)}, member {Counts(suiteLogs.MemberOutside)} — {(suiteLogs.OutsideErrors == 0 && suiteLogs.Problem is null ? "PASS" : "FAIL")}");
		builder.AppendLine();
		builder.AppendLine("| Case | Cost | Start (UTC) | End (UTC) | Connect | Setup | Case | Total | Host W/E | Member W/E | Verdict | Note |");
		builder.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
		foreach (var result in results)
		{
			builder.AppendLine($"| {result.Name} | {result.Cost} | {Timestamp(result.StartedUtc)} | {Timestamp(result.FinishedUtc)} | {Seconds(result.ConnectMs)} | {Seconds(result.SetupMs)} | {Seconds(result.CaseMs)} | {Seconds(result.TotalMs)} | {Counts(result.HostLogs)} | {Counts(result.MemberLogs)} | {(result.Passed ? "PASS" : "FAIL")} | {Escape(result.Note)} |");
		}

		builder.AppendLine();
		builder.AppendLine($"**{results.Count(result => result.Passed)} passed, {results.Count(result => !result.Passed)} failed.**");
		builder.AppendLine();
		builder.AppendLine("## Logs outside cases");
		builder.AppendLine();
		builder.AppendLine($"- Whole run: host {Counts(suiteLogs.HostTotal)}, member {Counts(suiteLogs.MemberTotal)}");
		builder.AppendLine($"- Outside the case windows: host {Counts(suiteLogs.HostOutside)}, member {Counts(suiteLogs.MemberOutside)}; warnings {suiteLogs.OutsideWarnings}, errors {suiteLogs.OutsideErrors}");
		if (suiteLogs.Problem is { } suiteProblem)
		{
			builder.AppendLine($"- Log capture problem: {Escape(suiteProblem)}");
		}

		if (!string.IsNullOrEmpty(suiteLogs.HostOutside?.FirstError))
		{
			builder.AppendLine($"- Host first error (whole run): `{Escape(suiteLogs.HostOutside!.FirstError)}`");
		}

		if (!string.IsNullOrEmpty(suiteLogs.MemberOutside?.FirstError))
		{
			builder.AppendLine($"- Member first error (whole run): `{Escape(suiteLogs.MemberOutside!.FirstError)}`");
		}

		builder.AppendLine();
		builder.AppendLine("## Cost groups");
		builder.AppendLine();
		builder.AppendLine("| Cost | Cases | Passed | Connect | Setup | Case | Total |");
		builder.AppendLine("|---|---|---|---|---|---|---|");
		foreach (var group in results.GroupBy(result => result.Cost).OrderBy(group => group.Key))
		{
			builder.AppendLine($"| {group.Key} | {group.Count()} | {group.Count(result => result.Passed)} | {Seconds(group.Sum(result => result.ConnectMs))} | {Seconds(group.Sum(result => result.SetupMs))} | {Seconds(group.Sum(result => result.CaseMs))} | {Seconds(group.Sum(result => result.TotalMs))} |");
		}

		var slowest = results.OrderByDescending(result => result.TotalMs).Take(5).ToArray();
		if (slowest.Length > 0)
		{
			builder.AppendLine();
			builder.AppendLine("## Slowest cases");
			builder.AppendLine();
			foreach (var result in slowest)
			{
				builder.AppendLine($"- `{result.Name}` — total {Seconds(result.TotalMs)} s (connect {Seconds(result.ConnectMs)} s, setup {Seconds(result.SetupMs)} s, case {Seconds(result.CaseMs)} s)");
			}
		}

		foreach (var result in results)
		{
			builder.AppendLine();
			builder.AppendLine($"## {result.Name} — {(result.Passed ? "PASS" : "FAIL")}");
			builder.AppendLine($"- start `{Timestamp(result.StartedUtc)}`, end `{Timestamp(result.FinishedUtc)}`");
			builder.AppendLine($"- cost: `{result.Cost}`; connect `{Seconds(result.ConnectMs)}` s; setup `{Seconds(result.SetupMs)}` s; case `{Seconds(result.CaseMs)}` s; total `{Seconds(result.TotalMs)}` s");
			builder.AppendLine($"- logs: host {Counts(result.HostLogs)}; member {Counts(result.MemberLogs)}");
			if (!string.IsNullOrEmpty(result.HostLogs?.FirstError))
			{
				builder.AppendLine($"- host first error: `{Escape(result.HostLogs!.FirstError)}`");
			}

			if (!string.IsNullOrEmpty(result.MemberLogs?.FirstError))
			{
				builder.AppendLine($"- member first error: `{Escape(result.MemberLogs!.FirstError)}`");
			}

			foreach (var (key, value) in result.Readings)
			{
				builder.AppendLine($"- `{key}`: `{value}`");
			}

			foreach (var note in result.Notes)
			{
				builder.AppendLine($"- {note}");
			}
		}

		return builder.ToString();
	}

	public static async Task WriteJsonAsync(string path, Options options, IReadOnlyList<CaseResult> results, double sharedSetupMs, double totalMs, SuiteLogs suiteLogs, DateTimeOffset startedUtc, DateTimeOffset finishedUtc, DateTimeOffset pairStartedUtc, DateTimeOffset pairReadyUtc, Timeline timeline, string? interruption, IEnumerable<string> notRun)
	{
		var metadata = BuildMetadata.Read(options.GameDir);
		var payload = new
		{
			suite = options.Suite,
			host = options.HostUrl,
			build = new
			{
				game = metadata.GameBuild,
				mod = metadata.ModBuild,
				artifact = metadata.Artifact,
			},
			startedAtUtc = Timestamp(startedUtc),
			pairStartedAtUtc = Timestamp(pairStartedUtc),
			pairReadyAtUtc = Timestamp(pairReadyUtc),
			finishedAtUtc = Timestamp(finishedUtc),
			totalMs,
			interruption,
			unresponsiveEndpoints = results.LastOrDefault()?.UnresponsiveEndpoints ?? [],
			notRun,
			timeline = timeline.Lines,
			sharedSetupMs,
			logsOutsideCases = new
			{
				hostTotal = suiteLogs.HostTotal,
				memberTotal = suiteLogs.MemberTotal,
				hostOutside = suiteLogs.HostOutside,
				memberOutside = suiteLogs.MemberOutside,
				outsideErrors = suiteLogs.OutsideErrors,
				outsideWarnings = suiteLogs.OutsideWarnings,
				problem = suiteLogs.Problem,
			},
			cases = results.Select(result => new
			{
				name = result.Name,
				cost = result.Cost.ToString(),
				verdict = result.Passed ? "PASS" : "FAIL",
				note = result.Note,
				startedAtUtc = Timestamp(result.StartedUtc),
				finishedAtUtc = Timestamp(result.FinishedUtc),
				connectMs = result.ConnectMs,
				setupMs = result.SetupMs,
				caseMs = result.CaseMs,
				totalMs = result.TotalMs,
				hostWarnings = result.HostLogs?.Warnings,
				hostErrors = result.HostLogs?.Errors,
				memberWarnings = result.MemberLogs?.Warnings,
				memberErrors = result.MemberLogs?.Errors,
				hostFirstError = result.HostLogs?.FirstError,
				memberFirstError = result.MemberLogs?.FirstError,
			}),
		};
		await File.WriteAllTextAsync(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true })).ConfigureAwait(false);
	}

	private static string Counts(LogCounts? counts) => counts is null ? "-" : $"{counts.Warnings}/{counts.Errors}";

	private static string Seconds(double milliseconds) => (milliseconds / 1000).ToString("F1", CultureInfo.InvariantCulture);

	private static string Timestamp(DateTimeOffset value) => value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

	private static string Escape(string text) => text.Replace("|", "\\|", StringComparison.Ordinal).ReplaceLineEndings(" ");
}

internal sealed record Options
{
	public bool List { get; init; }

	public string Suite { get; init; } = "all";

	public string? Cost { get; init; }

	public bool Reuse { get; init; }

	public bool Fresh { get; init; }

	/// <summary>
	/// Join the member while the host generates its world, so the two loads overlap. On 2026-11-15 this also
	/// removed the visible lobby wait: the member used to sit in the lobby for the host's whole generation
	/// (23 s) before its own load began. Parallel pairing measured 40.9 s from endpoints to a ready pair,
	/// serial 47.8 s. `--serial-setup` restores the serial order for a case that needs it.
	/// </summary>
	public bool ParallelSetup { get; init; } = true;

	public string HostUrl { get; init; } = "ws://127.0.0.1:18590";

	public string MemberUrl { get; init; } = "ws://127.0.0.1:18591";

	/// <summary>
	/// The third client (Steam2). Only up when the launch asked for it (`launch --all`); a row that needs
	/// two members reports this endpoint as missing rather than skipping itself.
	/// </summary>
	public string AltUrl { get; init; } = "ws://127.0.0.1:18592";

	public string? OutputDirectory { get; init; }

	public string? GameDir { get; init; }

	public string? HostRoot { get; init; }

	public string IpPort { get; init; } = "7777";

	public string? LaunchProfile { get; init; }

	public bool NoRelaunch { get; init; }

	/// <summary>The scratch save root the launcher gave the clients; a case may corrupt only this archive.</summary>
	public string? SaveRoot { get; init; }

	public string? HostSaveRoot { get; init; }

	/// <summary>The launcher's pids snapshot; a case that kills the host reads its pid from here.</summary>
	public string? PidsPath { get; init; }

	/// <summary>
	/// The clients' exit codes, held from the moment the suite starts driving them. Set once by the
	/// run, after the launcher has written its snapshot; a refused socket is reported with the code.
	/// </summary>
	public ClientExitLedger? ClientExits { get; init; }

	/// <summary>
	/// The eval's own timeout inside the action budget. The driver's eval must finish before the action's
	/// cancellation fires, or a slow snippet reports as a missing answer; the one-off drive command
	/// therefore passes a value derived from its budget.
	/// </summary>
	public int DriverEvalTimeoutMs { get; init; } = 60_000;

	public string? MemberId { get; init; }

	public string? Problem { get; init; }

	public static Options Parse(string[] args)
	{
		var options = new Options();
		for (var index = 0; index < args.Length; index++)
		{
			switch (args[index])
			{
				case "--list":
					options = options with { List = true };
					break;
				case "--suite" when index + 1 < args.Length:
					options = options with { Suite = args[++index] };
					break;
				case "--cost" when index + 1 < args.Length:
					options = options with { Cost = args[++index] };
					break;
				case "--reuse":
					options = options with { Reuse = true };
					break;
				case "--fresh":
					options = options with { Fresh = true };
					break;
				case "--parallel-setup":
					options = options with { ParallelSetup = true };
					break;
				case "--serial-setup":
					options = options with { ParallelSetup = false };
					break;
				case "--out" when index + 1 < args.Length:
					options = options with { OutputDirectory = args[++index] };
					break;
				case "--host" when index + 1 < args.Length:
					options = options with { HostUrl = args[++index] };
					break;
				case "--member-host" when index + 1 < args.Length:
					options = options with { MemberUrl = args[++index] };
					break;
				case "--game-dir" when index + 1 < args.Length:
					options = options with { GameDir = args[++index] };
					break;
				case "--host-root" when index + 1 < args.Length:
					options = options with { HostRoot = args[++index] };
					break;
				case "--ip-port" when index + 1 < args.Length:
					options = options with { IpPort = args[++index] };
					break;
				case "--launch-profile" when index + 1 < args.Length:
					options = options with { LaunchProfile = args[++index] };
					break;
				case "--no-relaunch":
					options = options with { NoRelaunch = true };
					break;
				case "--save-root" when index + 1 < args.Length:
					options = options with { SaveRoot = args[++index] };
					break;
				case "--host-save-root" when index + 1 < args.Length:
					options = options with { HostSaveRoot = args[++index] };
					break;
				case "--pids" when index + 1 < args.Length:
					options = options with { PidsPath = args[++index] };
					break;
				case "--member" when index + 1 < args.Length:
					options = options with { MemberId = args[++index] };
					break;
				case "--alt" when index + 1 < args.Length:
					options = options with { AltUrl = args[++index] };
					break;
				default:
					return new Options { Problem = $"unknown argument '{args[index]}'" };
			}
		}

		return options;
	}
}

internal static class CaseRegistry
{
	private static readonly string[] CoreNames =
	[
		"starting-supplies",
		"crafting",
		"give-item",
		"medical-bandage",
		"block-sync",
		"block-reconcile",
		"save-continue",
		"player-deaths",
		"late-join",
	];

	internal static IReadOnlyList<AcceptanceCase> Select(string suite)
	{
		if (suite == "all")
		{
			return All;
		}

		var names = suite == "core"
			? CoreNames
			: suite.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		return [.. All.Where(candidate => names.Contains(candidate.Name, StringComparer.Ordinal))];
	}

	public static IReadOnlyList<AcceptanceCase> All { get; } =
	[
		// Verify the shared native terrain before another case changes it.
		new WorldFingerprintCase(),
		// Un-parked 2026-11-18: the case restarts the run itself, so the first world entry grants the kit
		// (the 2026-11-12 park needed a first-entry character that the shared run could not give it).
		new StartingSuppliesCase(),
		// The three rows that read state the rest of the run consumes: the character's unspent starting
		// materials, a lock the run has not picked yet, and the boot log's own capability account. They
		// sit right after the restart so a single pass still finds that state.
		new CraftingCase(),
		new CraftingVesselCase(),
		new LockpickCase(),
		// `capability-report` is not a row: the adapter's report is a boot log, and its text, verdict and refusal
		// rule are covered by `AdapterCapabilityReportTests` in the unit suite. A case that reads our own log with no
		// player action proves nothing a gate does not (ticket: 1.0-rebuild-each-acceptance-row-from-the-game).
		new MedicalChartCase(),
		// Re-registered 2026-11-18 for the ticket's next step: the row now records `minigame-live` at the
		// first press, so its failure names the minigame's own state (holding, handStarted, angle, fill) at
		// the moment the staged press lands. The item's minigame advances over frames, so the row takes
		// as long as the game needs and declares no restore of its own.
		new MedicalBandageCase(),
		new BleedingWrapCase(),
		new TeammateWrapCase(),
		new ItemRestingsCase(),
		new ItemCustomizationCase(),
		new FlareCase(),
		new CrystalShatterCase(),
		new GiveItemCase(),
		new DirectGestureCase(),
		new LocationPingCase(),
		new DirectCadenceCase(),
		new WorldCommandsCase(),
		new PlaceStructureCase(),
		new SpawnEntitiesCase(),
		new ChipCommandCase(),
		new ChipCommandCase(subjects: true),
		new RetiredCommandCase(),
		new ToolSoundsCase(),
		new DenseMovementCase(),
		new Mp3PlayerCase(),
		new OverlaySoundCase(),
		new SettingsPageCase(),
		new WorldPaletteCase(),
		new OnlineWindowReviewCase(),
		new ConnectionLayoutCase(),
		new PlayerColorPickerCase(),
		new ConsoleCompletionCase(), // the console offers only the commands the player can run
		new WorldClockCase(), // the run's clock is the host's: a requested speed reaches the member
		new WorldSpeedPermissionCase(), // native speed keys obey disabled/host_only/anyone on both peers
		new PauseClockCase(), // a pause is the client's own: the host's clock stops, the member's keeps running
		new CloneProbeCase(),
		new SpectatorPresentationCase(), // the watcher's screen/HUD/audio are the watched body's, not the local one
		new SpectatorRulesCase(),
		new SpectatorOptionsCase(),
		new ModJoinRuleCase(),
		new ContextualHelpCase(),
		new TraderCase(),
		new TraderBackpackCase(),
		new RemoteTradeCase(),
		new DrinkCase(), // native consumption, retained cells and stale guest reports
		// (a row the sweep lists under the unhooked item families).
		new LayerPanelCase(),
		new LoadingPartyCase(),
		new LayerArrivalCase(),
		new WorldBackdropCase(),
		new LayerArrivalCharacterClearanceCase(),
		new LayerArrivalCharacterClearanceCase(replay: true),
		new LayerArrivalPositionlessContinueCase(),
		new RetailLayerCase(4),
		new RetailLayerCase(5),
		new RetailLayerCase(7),
		new RetailLayerCase(8),
		new RetailLayerCase(8, noGuarantee: true),
		new WorldCensusCase(),
		// Un-parked 2026-11-18: the 2026-11-13 park was the recipe's own product sprite throwing inside
		// RefreshRecipeList (the crafting-screen ticket, fixed 2026-11-14 with a placeholder prefab).
		new CraftPanelCase(),
		new CraftFramesCase(),
		new NoticeVisibilityCase(),
		new ProstheticCase(),
		new RunSettingsCase(),
		new NativeChallengesCase("native-challenges"),
		new NativeChallengesCase("native-pursuit"),
		new NativeChallengesCase("native-challenge-return"),
		new DesolateHoverCase(),
		new ExtraChallengesCase(),
		new TopicalDoseCase(),
		// The world-entry fingerprint and the post-mutation one are both registered above; the notes
		// that used to sit here (2026-11-12) were the parked readings of rows now carried by
		// block-sync, block-reconcile and the two fingerprint variants.
		new ConsoleHealCase(), // un-parked 2026-11-13 01:50 with the member's own trace beside the reading; re-parked 2026-11-13 01:30: the full-suite run read skinHealth 0.334, pain 83.36,
		// dislocated true after the host's /heal @a answered applied:true — the reset lands and the seeded wound's own
		// tick re-damages before the read. The earlier 17/17 pass was a single race, not a fix. Reading on the suite ticket.
		// un-parked 2026-11-13: the suite owns the member now (the stale-session
		// reading of 2026-11-12 judged a member the host's world never adopted); the row's judge is
		// the member's own limb after the host's `/heal @a`.
		// own limb stays partial in an aged session; the reading is on the suite ticket.
		new FinalUseCase(),
		new EatSoundCase(), // a host's own eat plays on the member's machine
		new FlareCase(restore: true),
		// The save/continue row takes its cut after a real trap blast (the blast is staged inside the
		// case): the 2026-11-15 merged run showed that a world damaged before the save is where the
		// restore's world-entity rows go missing, so the reading belongs to the row that saves.
		new SaveContinueCase(),
		// The worlds page lists archive rows; it needs a run that has actually produced a cut, so it
		// follows save-continue instead of reading an empty fresh save root.
		new WorldsPageCase(),
		new BlockSyncCase(), // a break the host applies reaches the member's own block table, and the reverse
		new WorldFingerprintCase("world-fingerprint-after-mutation"), // probe another native cell after both directions of block sync
		new BlockIdleDriftCase(), // the two tables agree and stay agreed while neither body moves (the divergence probe)
		new BlockReconcileCase(), // a host write whose live message was lost reaches the member on the 60 s reconcile
		new MineBlastCase(), // host and member contact against the same runtime creations
		new SawbladeContactCase(),
		new SpentHazardCase(),
		// save-continue leaves the world and restores it: it goes after every case that only needs
		// the world the suite already owns.
		new EnemyPairingCase(), // parked 2026-11-12: the member adopted the host's 47 rows with 22
		// unresolved and aligned=False — review/1.0-enemy-roster-adopts-unresolved-rows.md. // parked 2026-11-12: the member scene holds 791 animals where the host
		// holds 39 — the block-table divergence on a second surface (review/1.0-block-table-diverges-between-clients.md).
		new EnemyOpeningCase(),
		new RetainedEnemyCase(),
		new EnemyKillCase(), // a host's kill cuts the member's own animal count (judged as a fall, not arithmetic)
		new RadiationLineCase(),
		new RoleClearingCase(), // the host ends its run: the member drops its role and rejoins a new session without a restart
		// Continue first, then host: the session must open over the running world. It gives up the session
		// and restores a world, and that restore is the cost it declares.
		new HostAfterContinueCase(),
		new RemoteRemovalCase(), // the member leaves last; the host's displayed body goes and its own log says so
		new RunEndCase(), // the host leaves the world: the member leaves it too (run-end broadcast)
		// The session picker unlocks all three portraits; the host starts this shared world with the
		// game's own unchipped preset and leaves it running for the late-layer rows below.
		new CharacterChoiceCase(),
		new NewMemberContinueCase(),
		new CharacterContinueCase(),
		new NativeSlotCase(),
		new MountedBuildingCase(),
		new LateLayerSwitchesCase(), // both clients derive the host's switches in the shared world
		// The drill pod is the native two-layer trigger: it waits for every living member to stand at
		// the pod before the host's descent, and refuses (with the missing names) when one is away.
		new PodTeamWaitCase(),
		// The per-player death count (the user's decision 2026-11-14) runs before the last-layer gate: that gate leaves
		// the run on a layer that generates nothing, and a body the game no longer steps never dies (measured
		// 2026-11-27 00:00: the death row wrote brainHealth 0 and the member still read consciousness 100).
		new PlayerDeathsCase(),
		// The last layer's own gate: both clients generate layer 10 of an unchipped run,
		// the cutscene clears each client's local blockItemUsage, and each client's own
		// staged attack moves its own native attack state.
		new LabPartyCase(LabPartyCase.Roster.ChippedHost),
		new LabPartyCase(LabPartyCase.Roster.ChippedGuest),
		new LabPartyCase(LabPartyCase.Roster.BothChipped),
		new LabPartyCase(LabPartyCase.Roster.BothUnchipped),
		new LastLayerGateCase(),
		// Last row in the shared world: the Merc ending must not write either solo unlock key, and
		// the host's native solo picker must come back after the session is left.
		new CharacterSoloLockCase(),
		// The per-player death count now runs above the last-layer gate; see the note there for why.
		// The body-action switches (the user's 2026-11-14 decision): a refused push named on the pusher's
		// own client with the target unmoved, and a carry the game's rule refuses let through by the host's
		// allowAlwaysCarry. It writes host rules, so it is registered with the pair-shaping rows at the
		// end of the list, and it restores them before it ends.
		// Batch 1's tourniquet row: the game's own lower-limb chain stops bleeding and nothing else
		// does. It starts its own world to have a body worth treating.
		new MedicalTourniquetCase(),
		// Batch 1's splint row: a splint on a fractured limb sets the game's own splinted flag and is
		// consumed, and the wound view's special action takes it off and hands the item back.
		new MedicalSplintCase(),
		// Batch 1's injection row: the doctor's own release starts a medical operation, the syringe's
		// increments commit, and the member's own client runs the game's native Inject (fentanyl's
		// Painkillers effect is the readable value).
		new MedicalInjectionCase(),
		new MedicalPeoCase(),
		new MedicalBloodDrawCase(),
			// The CPR controls read at the end: the operator's panel, both channels over a real
			// operation, and the patient's own restart and oxygen. A run of presses costs a few seconds
			// of real time, which is the cost it declares.
			new MedicalCprCase(),
			// The shrapnel session: the operator's special starts the host-authoritative operation and
			// the patient's own limb loses the piece. The row read its limb with the game's CLEARING call
			// (seed-shrapnel count 0) until 2026-11-18, so its "remaining" was its own erase; it now reads
			// through limb-read and the piece count is a fact.
			new MedicalShrapnelCase(),
			new GroundGlassCase(),
			new CoilContactCase(),
			new TrapContactCase("cactus", "CactusHit"),
			new MedicalStationCase(),
			new TrapContactCase("barbedwirefence", "BarbedFenceHit"),
			new TrapContactCase("jumppad", "JumpPadLaunched"),
			new TrapContactCase("jumppad", "JumpPadLaunched", looseObject: true),
			new TrapContactCase("crystalsmall", "CrystalElectricShocked"),
			// The block-placement sound: the host places metal scrap through the game's own use path and the
			// member's recorder must carry the scrapmetal clip. The audible half of the 2026-09-06 report had
			// no device until 2026-11-19, so this is the row that reads it.
			new BlockPlaceSoundCase(),
			// The block-break sound: the host rolls the game's own damage until a block is gone and the
			// member's recorder must carry that block kind's own hit clip. The audible half of the 2026-09-21
			// report had no device until 2026-11-19.
			new BlockBreakSoundCase(),
			// The give's container half: an item given into the member's own trash bag must play the
			// game's backpack clip on the client whose container the item enters. A body-slot give is
			// silent natively, so this row stages the container case only; its ticket is
			// `1.0-give-container-sound-unread`.
			new GiveContainerSoundCase(),
			// The crafting outcome: a real craft through the game's own `TryMake` entry consumes the material
			// and lands the product in the crafter's bag, and the host's view of that player renders it. The
			// panel row only opens the panel; this is the row that reads the outcome.
			new CraftingOutcomeCase(),
			// Peers sharing a display name keep separate characters through their signing keys.
			new TwoMemberContinueCase(),
			new TwoMemberPrivateChatCase(),
			new TwoMemberSpectatorCase(),
			new TwoMemberSeasonalGiftsCase(),
			new TwoMemberContainerTransferCase(),
			new TwoMemberDepartureCase(),
			// The real drag: a bandage picked up by the game's own drag gesture and released onto the wound
			// view's limb rect starts the game's bandage minigame — the hand path, not the direct use call.
			new RealDragCase(),
		// The mid-run late join (2026-11-19): a host already in a running world, a member joining after.
		new LateJoinCase(),
		// The sample mod's content inside a session (2026-11-19): its item, registry entry and limb action.
		new SampleModCase(),
		// The failure-path rows (2026-11-20, the acceptance-expansion ticket): these stage failure states.
		new DropMidTransferCase(),
		new SaveWriteInterruptedCase(),
		new SaveContinueReentryCase(),
		new RemoteBackpackRefreshCase(),
		new RemoteBackpackNestedCase(),
		new RemoteLiquidCase(),
		new RetailFoodCase(),
		new RetailInventoryCase(),
		new RemoteItemPairCase(),
		new RemoteContainerTransferCase(),
		new CargoPodCase(),
		new BatteryChargerCase(),
		new BatteryChargerGiftCase(),
		new ScrapEaterCase(),
		new MachineContinueCase(),
		new MercenaryRouteCase(),
		new EndingCase(),
		new EndingIdentityCase(),
		new MercenaryLifecycleCase(),
		new EndlessHeartCase(),
		// Pair-shaping checks are last: network conditions and rule settings affect later reads, and the crash row kills the host.
		new NetConditionsCase(),
		new RuleTemplateCase(),
		new HostRuleTogglesCase(),
		new PlayerRecoveryAndWakeCase(),
		new RidingHudCase(),
		new LifepodShowerOwnershipCase(),
		new HeldItemPoseCase(),
		new CartonPickupCase(),
		new DirectBodyCarryCase(),
		new RiderSleepCase(),
		new BodyPoseOwnershipCase(),
		// Keep the shared starting platform dry until movement and posture checks finish.
		new DirectBodyLiquidCase(),
		new ModStartupCase(),
		new HostCrashRestartCase(),
	];
}

internal sealed class AssertionException(string message) : Exception(message);













