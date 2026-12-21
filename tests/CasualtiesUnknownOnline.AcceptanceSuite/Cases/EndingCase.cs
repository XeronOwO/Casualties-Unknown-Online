using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Exercises both native surface branches with no scarf and a guest carrying the only scarf.</summary>
internal sealed class EndingCase : AcceptanceCase
{
	public override string Name => "ending";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await MercenaryRouteCase.StartAndActivateAsync(context, cancellationToken, compete: true).ConfigureAwait(false);
		await CheckBranchAsync(context, guestScarf: false, guestFirst: false, cancellationToken).ConfigureAwait(false);
		await FollowBreachToLabAsync(context, cancellationToken).ConfigureAwait(false);
		await CheckLocalLabOutcomeAsync(context, cancellationToken).ConfigureAwait(false);
		context.Note(await context.Session.RestartRunAsync(cancellationToken).ConfigureAwait(false));
		await StartingSuppliesCase.CheckMemberKitAsync(context, cancellationToken).ConfigureAwait(false);
		await CheckBranchAsync(context, guestScarf: true, guestFirst: true, cancellationToken).ConfigureAwait(false);
		await Task.WhenAll(FinishMercAsync(context, false, cancellationToken), FinishMercAsync(context, true, cancellationToken)).ConfigureAwait(false);
		await context.Session.ActionAsync(context.Session.HostUrl, "leave-world", cancellationToken).ConfigureAwait(false);
		var exits = await Task.WhenAll(
			context.Session.WaitWorldExitAsync(context.Session.HostUrl, cancellationToken),
			context.Session.WaitWorldExitAsync(context.Session.MemberUrl, cancellationToken)).ConfigureAwait(false);
		Require(exits.All(exited => exited), "the finished Merc run did not return both clients to the menu");
	}

	private static async Task CheckBranchAsync(CaseContext context, bool guestScarf, bool guestFirst, CancellationToken cancellationToken)
	{
		var expected = guestScarf ? "Merc" : "SurfaceBreach";
		await WaitForPlayablePairAsync(context, cancellationToken).ConfigureAwait(false);
		// Stage shared ingredients on the starting floor. The surface entrance separates bodies and loose items.
		var spent = guestScarf ? null : await CheckMercenaryCraftFailureAsync(context, cancellationToken).ConfigureAwait(false);
		var descent = await context.RecipeAsync("stage-layer-descent", cancellationToken, ("depth", "9")).ConfigureAwait(false);
		Require(Flag(descent, "ok"), "native descent to the surface did not start: " + descent);
		foreach (var member in new[] { false, true })
		{
			var ready = await WaitAsync(() => Recipe(context, member, "layer-state", cancellationToken),
				state => Number(state, "biomeDepth") == 10 && LayerSettled(state),
				TimeSpan.FromSeconds(60), cancellationToken).ConfigureAwait(false);
			Require(Number(ready, "biomeDepth") == 10 && LayerSettled(ready), (member ? "guest" : "host") + " surface never settled: " + ready);
		}
		await WaitForPlayablePairAsync(context, cancellationToken).ConfigureAwait(false);

		if (guestScarf)
		{
			var scarf = await Recipe(context, true, "item-provide", cancellationToken,
				("type", "mercscarf"), ("mode", "create")).ConfigureAwait(false);
			context.Read(expected + " guest scarf grant", scarf);
			Require(Flag(scarf, "onBody"), "the guest could not pick up the scarf: " + scarf);
		}
		else if (spent is not null)
		{
			foreach (var guest in new[] { false, true })
			{
				var check = await Recipe(context, guest, "mercenary-craft-failure", cancellationToken, ("mode", "after"), ("ids", spent)).ConfigureAwait(false);
				context.Read((guest ? "guest" : "host") + " surface after failed craft", check);
				Require(Flag(check, "ok") && Number(check, "remaining") == 0 && Number(check, "scarves") == 0,
					"spent ingredients or a scarf appeared on the surface: " + check);
			}
		}
		var hostBefore = await WaitAsync(() => Read(context, false, cancellationToken),
			state => Flag(state, "ok") && Flag(state, "remoteScarf") == guestScarf,
			TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);
		var guestBefore = await Read(context, member: true, cancellationToken).ConfigureAwait(false);
		context.Read(expected + " host before", hostBefore);
		context.Read(expected + " guest before", guestBefore);
		Require(!Flag(hostBefore, "scarf") && Flag(guestBefore, "scarf") == guestScarf && Flag(hostBefore, "remoteScarf") == guestScarf
			&& !Flag(hostBefore, "aboveExit") && !Flag(guestBefore, "aboveExit"), "the party inventory was not settled below the exit");

		if (guestFirst)
		{
			var arrival = await Reach(context, member: true, cancellationToken).ConfigureAwait(false);
			context.Read("guest reached the exit", arrival);
			var early = await WaitAsync(() => Read(context, member: true, cancellationToken),
				state => Number(state, "frame") > Number(arrival, "arrivalFrame"), TimeSpan.FromSeconds(5), cancellationToken).ConfigureAwait(false);
			context.Read("guest before host choice", early);
			Require(Number(early, "frame") > Number(arrival, "arrivalFrame") && Text(early, "ending") == "None" && !Flag(early, "active"),
				"the guest started its own ending before the host choice: " + early);
		}

		var mark = AcceptanceLog.Mark(context.HostLogPath);
		var match = "[RunEnding] starting native " + expected;
		var urls = new[] { context.Session.HostUrl, context.Session.MemberUrl };
		var priorStarts = await Task.WhenAll(urls.Select(url => context.Session.LogTailAsync(url, match, 1, cancellationToken))).ConfigureAwait(false);
		Require(priorStarts.All(reading => Number(reading, "count") is >= 0), "the native ending start counter was unavailable");
		var reached = await Reach(context, member: false, cancellationToken).ConfigureAwait(false);
		context.Read("host reached the exit", reached);
		foreach (var member in new[] { false, true })
		{
			var active = await WaitAsync(() => Read(context, member, cancellationToken),
				state => Flag(state, "active") && Flag(state, "textVisible"), TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);
			context.Read(expected + (member ? " guest" : " host"), active);
			Require(Flag(active, "active") && Flag(active, "textVisible") && Text(active, "ending") == expected,
				"the native cutscene did not show the host's branch: " + active);
			if (member && !guestFirst)
			{
				Require(!Flag(active, "aboveExit"), "the host-first guest had already reached the exit");
			}
		}

		var cut = await AcceptanceLog.WaitAsync(context.HostLogPath, mark, "Cut Ending committed", TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);
		Require(cut is not null, "the ending cut never committed");
		var starts = await Task.WhenAll(urls.Select(url => context.Session.LogTailAsync(url, match, 1, cancellationToken))).ConfigureAwait(false);
		for (var index = 0; index < urls.Length; index++)
		{
			context.Read(expected + (index == 0 ? " host starts" : " guest starts"), starts[index]);
			Require(Number(starts[index], "count") == Number(priorStarts[index], "count") + 1
				&& Text(starts[index], "line0").Contains(" at depth 10.", StringComparison.Ordinal),
				"expected one new native cutscene start at the surface: " + starts[index]);
		}

		var start = cut!.LastIndexOf("backup ", StringComparison.Ordinal);
		Require(start >= 0, "ending cut did not name a backup");
		var end = cut.IndexOf(';', start);
		Require(end > start, "ending cut did not terminate the backup path");
		var path = context.ResolveHostSavePath(cut[(start + "backup ".Length)..end]);
		using var archive = ZipFile.OpenRead(path);
		using var stream = archive.GetEntry("run.json")!.Open();
		using var run = JsonDocument.Parse(stream);
		var row = run.RootElement.EnumerateArray().Single(entry => Text(entry, "kind") == "run").GetProperty("run");
		Require(Number(row, "biomeDepth") == 10 && Number(row, "ending") == (guestScarf ? 2 : 1), "saved ending did not match the party inventory");
		context.Read(expected + " archived run", row);
	}

	private static async Task FollowBreachToLabAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var guestBefore = await Read(context, true, cancellationToken).ConfigureAwait(false);
		Require(Flag(guestBefore, "active") && Flag(guestBefore, "textVisible"), "the guest was not reading when the host advanced");
		// Leave the guest reading the first text. The host closes its own text and presses
		// the game's attack bind at the artwork, then the native coroutine owns the descent.
		try
		{
			var waiting = await AdvanceEndingAsync(context, false, state => Flag(state, "waiting") && Number(state, "depth") == 10,
				"the host did not stop for the guest's surface text", cancellationToken).ConfigureAwait(false);
			var guestReading = await Read(context, true, cancellationToken).ConfigureAwait(false);
			Require(Flag(waiting, "frozen") && Flag(guestReading, "frozen") && Flag(guestReading, "textVisible"),
				$"the surface must keep both bodies still and the guest's text open: host={waiting}, guest={guestReading}");
			await AdvanceEndingAsync(context, true, state => Flag(state, "waiting") || Number(state, "depth") == 11,
				"the guest could not finish reading the surface breach", cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			await Recipe(context, false, "surface-ending", cancellationToken, ("mode", "release")).ConfigureAwait(false);
			await Recipe(context, true, "surface-ending", cancellationToken, ("mode", "release")).ConfigureAwait(false);
		}

		foreach (var member in new[] { false, true })
		{
			var lab = await WaitAsync(() => Recipe(context, member, "last-layer-read", cancellationToken),
				state => Number(state, "layer") == 11 && Flag(state, "endLab") && !Flag(state, "generating"),
				TimeSpan.FromSeconds(50), cancellationToken).ConfigureAwait(false);
			context.Read((member ? "guest" : "host") + " after the breach", lab);
			Require(Number(lab, "layer") == 11 && Flag(lab, "endLab") && !Flag(lab, "generating"), "the breach did not take both clients to the lab");
			var scene = await Read(context, member, cancellationToken).ConfigureAwait(false);
			context.Read((member ? "guest" : "host") + " lab cutscene state", scene);
			Require(Flag(scene, "ok") && !Flag(scene, "active") && !Flag(scene, "textVisible") && !Flag(scene, "artworkVisible"),
				"the surface cutscene stayed open in the lab: " + scene);
			if (member)
			{
				Require(Number(scene, "bodyInstance") == Number(guestBefore, "bodyInstance"), "the guest came back through a new body instead of following the descent in-world");
			}
		}
		await WaitForPlayablePairAsync(context, cancellationToken).ConfigureAwait(false);
	}

	private static async Task FinishMercAsync(CaseContext context, bool member, CancellationToken cancellationToken)
	{
		try
		{
			var final = await AdvanceEndingAsync(context, member, state => Flag(state, "endScreenActive"),
				"the Merc ending did not show the native end screen", cancellationToken).ConfigureAwait(false);
			context.Read(member ? "guest Merc end screen" : "host Merc end screen", final);
		}
		finally
		{
			await Recipe(context, member, "surface-ending", cancellationToken, ("mode", "release")).ConfigureAwait(false);
		}
	}

	private static async Task<string> CheckMercenaryCraftFailureAsync(CaseContext context, CancellationToken cancellationToken)
	{
		Task<JsonElement?> Probe(bool guest, string mode, string ids = "") =>
			Recipe(context, guest, "mercenary-craft-failure", cancellationToken, ("mode", mode), ("ids", ids));

		var staged = await Probe(false, "stage").ConfigureAwait(false);
		context.Read("mercenary recipe materials staged", staged);
		Require(Flag(staged, "ok") && Number(staged, "recipeInt") == 18 && Number(staged, "ingredientCount") == 8
			&& Number(staged, "spawned") == 8,
			"the live mercenary recipe did not stage its eight native ingredients: " + staged);

		var hostReady = await WaitAsync(() => Probe(false, "inspect"), state => Flag(state, "ready"),
			TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);
		context.Read("host sees the complete native recipe", hostReady);
		var ids = Text(hostReady, "ids");
		Require(Flag(hostReady, "ok") && Flag(hostReady, "ready") && ids.Split(',').Distinct().Count() == 8,
			"the host could not identify eight distinct world items: " + hostReady);

		var visibleToGuest = await WaitAsync(() => Probe(true, "inspect", ids), state => Flag(state, "ready"),
			TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);
		context.Read("guest sees the complete native recipe", visibleToGuest);
		Require(Flag(visibleToGuest, "ok") && Number(visibleToGuest, "recipeInt") == 18
			&& Number(visibleToGuest, "ingredientCount") == 8 && Flag(visibleToGuest, "ready"),
			"the guest could not craft from the host's synchronized ingredients: " + visibleToGuest);

		var mark = AcceptanceLog.Mark(context.HostLogPath);
		var craft = await Probe(true, "fail", ids).ConfigureAwait(false);
		context.Read("guest native INT-16 craft", craft);
		Require(Flag(craft, "ok") && Number(craft, "crafterInt") == 16 && Number(craft, "recipeInt") == 18
			&& Value(craft, "roll") is { ValueKind: JsonValueKind.Number } roll && roll.GetDouble() is >= 0 and < 0.5
			&& !Flag(craft, "scarf")
			&& Number(craft, "scarfCountBefore") == 0 && Number(craft, "scarfCountAfter") == 0,
			"the native low-INT attempt did not take its no-product failure branch: " + craft);

		static bool Consumed(JsonElement? state) => Flag(state, "ok") && !Flag(state, "materialsAvailable")
			&& Number(state, "remaining") == 0 && Number(state, "terminal") == 8 && Number(state, "scarves") == 0;
		var after = await Task.WhenAll(new[] { false, true }.Select(guest => WaitAsync(() => Probe(guest, "after", ids),
			Consumed, TimeSpan.FromSeconds(15), cancellationToken))).ConfigureAwait(false);
		context.Read("host materials after guest craft report", after[0]);
		context.Read("guest materials after failed craft", after[1]);
		Require(after.All(Consumed), $"expected eight terminal items and no scarf on both clients: host={after[0]}, guest={after[1]}");
		var applied = await AcceptanceLog.WaitAsync(context.HostLogPath, mark, "8 entries, 0 product roots received.",
			TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);
		Require(applied != null, "host did not log the failed craft report");
		var rejected = AcceptanceLog.Find(context.HostLogPath, mark, "Item kernel authority destroy rejected");
		Require(rejected == null, "host rejected a material destruction during the failed craft: " + rejected);
		return ids;
	}

	private static async Task CheckLocalLabOutcomeAsync(CaseContext context, CancellationToken token)
	{
		Task<JsonElement?> Probe(bool member, string mode) => Recipe(context, member, "lab-biopod", token, ("mode", mode));
		var hostBefore = await Probe(false, "read").ConfigureAwait(false);
		var started = await Probe(true, "critical").ConfigureAwait(false);
		context.Read("guest critical lab patient", started);
		Require(Flag(started, "localPatient") && Flag(started, "cutscene") && Flag(started, "textVisible"),
			"the native lab did not start its Biopod alternative for the guest: " + started);

		var result = await WaitAsync(() => Probe(true, "dismiss"), state => Flag(state, "resultVisible"),
			TimeSpan.FromSeconds(10), token).ConfigureAwait(false);
		context.Read("guest Biopod end screen", result);
		Require(Flag(result, "resultVisible") && Number(result, "body") == Number(started, "body"),
			"the guest did not reach the native ending screen on its own body: " + result);

		var hostAfter = await Probe(false, "read").ConfigureAwait(false);
		context.Read("host while guest ends", hostAfter);
		Require(Flag(hostAfter, "ok") && !Flag(hostAfter, "cutscene") && !Flag(hostAfter, "resultVisible")
			&& Number(hostAfter, "body") == Number(hostBefore, "body"), "the guest's outcome affected the host's lab: " + hostAfter);
		await WaitForPlayableAsync(context, member: false, token).ConfigureAwait(false);
	}

	private static async Task<JsonElement?> AdvanceEndingAsync(CaseContext context, bool member, Func<JsonElement?, bool> ready,
		string error, CancellationToken cancellationToken)
	{
		var state = await WaitAsync(() => Recipe(context, member, "surface-ending", cancellationToken, ("mode", "advance")),
			ready, TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
		Require(ready(state), error + ": " + state);
		return state;
	}

	private static Task<JsonElement?> Recipe(CaseContext context, bool member, string name, CancellationToken token,
		params (string Key, string Value)[] args) => member ? context.MemberRecipeAsync(name, token, args) : context.RecipeAsync(name, token, args);

	private static Task<JsonElement?> Read(CaseContext context, bool member, CancellationToken token) =>
		Recipe(context, member, "surface-ending", token, ("mode", "read"));

	private static async Task<JsonElement?> Reach(CaseContext context, bool member, CancellationToken token)
	{
		var staged = await Recipe(context, member, "surface-ending", token, ("mode", "reach")).ConfigureAwait(false);
		var requestedFrame = Number(staged, "frame");
		Require(Flag(staged, "ok") && requestedFrame >= 0, "could not stage a surface arrival: " + staged);
		var applied = await WaitAsync(() => Read(context, member, token),
			state => Number(state, "arrivalFrame") >= requestedFrame, TimeSpan.FromSeconds(5), token).ConfigureAwait(false);
		Require(Number(applied, "arrivalFrame") >= requestedFrame, "the native frame did not receive the surface arrival: " + applied);
		return applied;
	}

	private static Task WaitForPlayablePairAsync(CaseContext context, CancellationToken cancellationToken) =>
		Task.WhenAll(WaitForPlayableAsync(context, false, cancellationToken), WaitForPlayableAsync(context, true, cancellationToken));

	private static async Task WaitForPlayableAsync(CaseContext context, bool member, CancellationToken cancellationToken)
	{
		var label = member ? "guest" : "host";
		var state = await context.Session.WaitUntilAsync(member ? context.Session.MemberUrl : context.Session.HostUrl,
			candidate => Flag(candidate, "sessionInWorld") && !Flag(candidate, "gateWaiting"),
			TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
		Require(Flag(state, "sessionInWorld") && !Flag(state, "gateWaiting"), label + " did not reach play: " + state);
		var layer = await WaitAsync(() => Recipe(context, member, "layer-state", cancellationToken), LayerSettled,
			TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
		Require(LayerSettled(layer), label + " did not finish generating: " + layer);
	}

	private static bool LayerSettled(JsonElement? state) => Flag(state, "worldExists") && !Flag(state, "generating") && !Flag(state, "regenerating");

	private static async Task<JsonElement?> WaitAsync(Func<Task<JsonElement?>> read, Func<JsonElement?, bool> ready,
		TimeSpan budget, CancellationToken cancellationToken)
	{
		var deadline = Stopwatch.StartNew();
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
		JsonElement? current;
		do
		{
			current = await read().ConfigureAwait(false);
			if (ready(current))
			{
				return current;
			}
		} while (deadline.Elapsed < budget && await tick.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));

		return current;
	}

	private static bool Flag(JsonElement? state, string field) => Value(state, field).ValueKind == JsonValueKind.True;

	private static string Text(JsonElement? state, string field) => Value(state, field).ToString();

	private static int Number(JsonElement? state, string field) => int.TryParse(Text(state, field), out var value) ? value : -1;

	private static JsonElement Value(JsonElement? state, string field) =>
		state is { ValueKind: JsonValueKind.Object } row && row.TryGetProperty(field, out var value) ? value : default;

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
