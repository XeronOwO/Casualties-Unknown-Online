using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Exercises personal surface routes and one shared transition with every host/guest scarf combination.</summary>
internal sealed class EndingCase : AcceptanceCase
{
	public override string Name => "ending";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await MercenaryRouteCase.StartAndActivateAsync(context, cancellationToken, compete: true).ConfigureAwait(false);
		await CheckBranchAsync(context, hostScarf: false, guestScarf: false, guestFirst: false, cancellationToken).ConfigureAwait(false);
		await FollowBreachToLabAsync(context, cancellationToken).ConfigureAwait(false);
		await CheckLocalLabOutcomeAsync(context, member: true, cancellationToken).ConfigureAwait(false);
		context.Note(await context.Session.RestartRunAsync(cancellationToken).ConfigureAwait(false));
		await StartingSuppliesCase.CheckMemberKitAsync(context, cancellationToken).ConfigureAwait(false);
		await CheckBranchAsync(context, hostScarf: false, guestScarf: true, guestFirst: true, cancellationToken).ConfigureAwait(false);
		await FinishPersonalRoutesAsync(context, hostMerc: false, guestMerc: true, cancellationToken).ConfigureAwait(false);
		await VerifyLabArrivalAsync(context, hostMerc: false, guestMerc: true, cancellationToken).ConfigureAwait(false);
		await CheckLocalLabOutcomeAsync(context, member: false, cancellationToken).ConfigureAwait(false);
		await context.Session.ActionAsync(context.Session.HostUrl, "leave-world-intent", cancellationToken).ConfigureAwait(false);
		var exits = await Task.WhenAll(
			context.Session.WaitWorldExitAsync(context.Session.HostUrl, cancellationToken),
			context.Session.WaitWorldExitAsync(context.Session.MemberUrl, cancellationToken)).ConfigureAwait(false);
		Require(exits.All(exited => exited), "the finished Merc run did not return both clients to the menu");
	}

	internal static async Task CheckBranchAsync(CaseContext context, bool hostScarf, bool guestScarf, bool guestFirst,
		CancellationToken cancellationToken, bool transferAndRace = false)
	{
		var hostRoute = hostScarf ? "Merc" : "SurfaceBreach";
		var guestRoute = guestScarf ? "Merc" : "SurfaceBreach";
		var aggregate = hostScarf || guestScarf ? "Merc" : "SurfaceBreach";
		await WaitForPlayablePairAsync(context, cancellationToken).ConfigureAwait(false);
		// Stage shared ingredients on the starting floor. The surface entrance separates bodies and loose items.
		var spent = hostScarf || guestScarf ? null : await CheckMercenaryCraftFailureAsync(context, cancellationToken).ConfigureAwait(false);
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

		if (hostScarf)
		{
			var scarf = await Recipe(context, false, "item-provide", cancellationToken,
				("type", "mercscarf"), ("mode", "create")).ConfigureAwait(false);
			context.Read("host scarf grant", scarf);
			Require(Flag(scarf, "onBody"), "the host could not pick up its scarf: " + scarf);
		}
		if (transferAndRace)
		{
			await MercenaryLifecycleCase.PassScarfAsync(context, cancellationToken).ConfigureAwait(false);
		}
		else if (guestScarf)
		{
			var scarf = await Recipe(context, true, "item-provide", cancellationToken,
				("type", "mercscarf"), ("mode", "create")).ConfigureAwait(false);
			context.Read("guest scarf grant", scarf);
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
			state => Flag(state, "ok") && Flag(state, "scarf") == hostScarf && Flag(state, "remoteScarf") == guestScarf,
			TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);
		var guestBefore = await Read(context, member: true, cancellationToken).ConfigureAwait(false);
		context.Read(aggregate + " host before", hostBefore);
		context.Read(aggregate + " guest before", guestBefore);
		Require(Flag(hostBefore, "scarf") == hostScarf && Flag(guestBefore, "scarf") == guestScarf
			&& Flag(hostBefore, "remoteScarf") == guestScarf && Flag(guestBefore, "remoteScarf") == hostScarf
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
		var hostMatch = "[RunEnding] starting native " + hostRoute;
		var guestMatch = "[RunEnding] starting native " + guestRoute;
		var priorStarts = await Task.WhenAll(
			context.Session.LogTailAsync(context.Session.HostUrl, hostMatch, 1, cancellationToken),
			context.Session.LogTailAsync(context.Session.MemberUrl, guestMatch, 1, cancellationToken)).ConfigureAwait(false);
		Require(priorStarts.All(reading => Number(reading, "count") is >= 0), "the native ending start counter was unavailable");
		if (transferAndRace)
		{
			var arrivals = await Task.WhenAll(
				Reach(context, member: true, cancellationToken),
				Reach(context, member: false, cancellationToken)).ConfigureAwait(false);
			context.Read("concurrent guest arrival", arrivals[0]);
			context.Read("concurrent host arrival", arrivals[1]);
		}
		else
		{
			var reached = await Reach(context, member: false, cancellationToken).ConfigureAwait(false);
			context.Read("host reached the exit", reached);
		}
		foreach (var member in new[] { false, true })
		{
			var route = member ? guestRoute : hostRoute;
			var active = await WaitAsync(() => Read(context, member, cancellationToken),
				state => Flag(state, "active") && Flag(state, "textVisible") && Text(state, "route") == route,
				TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);
			context.Read(route + (member ? " guest" : " host"), active);
			Require(Flag(active, "active") && Flag(active, "textVisible") && Text(active, "route") == route
				&& Text(active, "ending") == aggregate,
				"a client did not show its committed personal route: " + active);
			if (member && !guestFirst && !transferAndRace)
			{
				Require(!Flag(active, "aboveExit"), "the host-first guest had already reached the exit");
			}
		}

		var cut = await AcceptanceLog.WaitAsync(context.HostLogPath, mark, "Cut Ending committed", TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);
		Require(cut is not null, "the ending cut never committed");
		var starts = await Task.WhenAll(
			context.Session.LogTailAsync(context.Session.HostUrl, hostMatch, 1, cancellationToken),
			context.Session.LogTailAsync(context.Session.MemberUrl, guestMatch, 1, cancellationToken)).ConfigureAwait(false);
		context.Read(hostRoute + " host starts", starts[0]);
		context.Read(guestRoute + " guest starts", starts[1]);
		for (var index = 0; index < starts.Length; index++)
		{
			Require(Number(starts[index], "count") == Number(priorStarts[index], "count") + 1
				&& Text(starts[index], "line0").Contains(" at depth 10.", StringComparison.Ordinal),
				"expected one local native route start at the surface: " + starts[index]);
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
		Require(Number(row, "biomeDepth") == 10 && Number(row, "ending") == (hostScarf || guestScarf ? 2 : 1),
			"saved aggregate ending did not match the party route set");
		var expectedMercIds = new[]
			{ hostScarf ? Unsigned(hostBefore, "localSteamId") : 0UL, guestScarf ? Unsigned(guestBefore, "localSteamId") : 0UL }
			.Where(id => id != 0).Order().ToArray();
		var archivedMercIds = row.GetProperty("mercenaryEndingPlayers").EnumerateArray().Select(value => value.GetUInt64()).ToArray();
		Require(expectedMercIds.SequenceEqual(archivedMercIds), "saved personal route identities did not match the host's surface inventory: " + row);
		context.Read(aggregate + " archived run", row);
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
			await CheckStoryWaitAsync(context, member: false, cancellationToken).ConfigureAwait(false);
			await Recipe(context, false, "story-screen", cancellationToken, ("mode", "watch")).ConfigureAwait(false);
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
		foreach (var member in new[] { false, true })
		{
			var restored = await WaitAsync(() => Recipe(context, member, "story-screen", cancellationToken, ("mode", "read")),
				state => Number(state, "markers") > 0, TimeSpan.FromSeconds(8), cancellationToken).ConfigureAwait(false);
			Require(Number(restored, "markers") > 0 && !Flag(restored, "covered") && !Flag(restored, "count") && !Flag(restored, "list"),
				$"The world labels did not replace the story after loading: {restored}");
			if (!member)
			{
				context.Read("surface transition frames", restored);
				Require(Flag(restored, "loading") && Number(restored, "frames") > 0 && Number(restored, "gaps") == 0 && Number(restored, "leaks") == 0,
					$"The closing page did not cover the wait until loading: {restored}");
			}
		}
	}

	internal static async Task CheckStoryWaitAsync(CaseContext context, bool member, CancellationToken token)
	{
		Task<JsonElement?> View(string mode) => Recipe(context, member, "story-screen", token, ("mode", mode));
		static bool Held(JsonElement? state) => Flag(state, "covered") && Flag(state, "page") && Flag(state, "count")
			&& Number(state, "markers") == 0 && Flag(state, "withinScreen");
		var page = await WaitAsync(() => View("read"), Held, TimeSpan.FromSeconds(6), token).ConfigureAwait(false);
		context.Read("shared story closing page", page);
		Require(Held(page), "The completed page, count or world marker visibility was wrong: " + page);
		try
		{
			await View("hover").ConfigureAwait(false);
			var hover = await WaitAsync(() => View("read"), state => Flag(state, "showsPeer") && Held(state),
				TimeSpan.FromSeconds(5), token).ConfigureAwait(false);
			context.Read("remaining reader on hover", hover);
			Require(Held(hover) && Flag(hover, "hovered") && Flag(hover, "showsPeer"), "Missing reader on hover: " + hover);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			await Recipe(context, member, "story-screen", cleanup.Token, ("mode", "leave")).ConfigureAwait(false);
		}
		var left = await WaitAsync(() => View("read"), state => !Flag(state, "list"), TimeSpan.FromSeconds(3), token).ConfigureAwait(false);
		Require(Held(left) && !Flag(left, "list"), "Reader names remained after pointer exit: " + left);
	}

	internal static async Task FinishPersonalRoutesAsync(CaseContext context, bool hostMerc, bool guestMerc, CancellationToken cancellationToken)
	{
		var host = hostMerc
			? FinishMercAsync(context, false, cancellationToken)
			: FinishSurfaceBreachAsync(context, false, cancellationToken);
		var guest = guestMerc
			? FinishMercAsync(context, true, cancellationToken)
			: FinishSurfaceBreachAsync(context, true, cancellationToken);
		await Task.WhenAll(host, guest).ConfigureAwait(false);
	}

	private static async Task FinishSurfaceBreachAsync(CaseContext context, bool member, CancellationToken cancellationToken)
	{
		try
		{
			var waiting = await AdvanceEndingAsync(context, member,
				state => Flag(state, "waitingForParty") || Number(state, "depth") == 11,
				"the normal surface route did not reach the shared barrier", cancellationToken).ConfigureAwait(false);
			context.Read(member ? "guest normal route at barrier" : "host normal route at barrier", waiting);
		}
		finally
		{
			await Recipe(context, member, "surface-ending", cancellationToken, ("mode", "release")).ConfigureAwait(false);
		}
	}

	internal static async Task VerifyLabArrivalAsync(CaseContext context, bool hostMerc, bool guestMerc, CancellationToken cancellationToken)
	{
		foreach (var member in new[] { false, true })
		{
			var merc = member ? guestMerc : hostMerc;
			var layer = await WaitAsync(() => Recipe(context, member, "layer-state", cancellationToken),
				state => Number(state, "biomeDepth") == 11 && LayerSettled(state),
				TimeSpan.FromSeconds(50), cancellationToken).ConfigureAwait(false);
			context.Read((member ? "guest" : "host") + " settled lab layer", layer);
			if (Number(layer, "biomeDepth") != 11 || !LayerSettled(layer))
			{
				var hostState = Recipe(context, false, "surface-ending", cancellationToken, ("mode", "read"));
				var guestState = Recipe(context, true, "surface-ending", cancellationToken, ("mode", "read"));
				var storyStates = await Task.WhenAll(hostState, guestState).ConfigureAwait(false);
				context.Read("host surface story state at descent timeout", storyStates[0]);
				context.Read("guest surface story state at descent timeout", storyStates[1]);
			}

			Require(Number(layer, "biomeDepth") == 11 && LayerSettled(layer),
				"the shared descent did not settle in the lab: " + layer);
			var arrival = await Read(context, member, cancellationToken).ConfigureAwait(false);
			context.Read((member ? "guest" : "host") + " local route in the lab", arrival);
			Require(Number(arrival, "depth") == 11
				&& Text(arrival, "route") == (merc ? "Merc" : "SurfaceBreach"),
				"the shared descent did not preserve each local story route: " + arrival);
			if (merc)
			{
				Require(Flag(arrival, "observer") && Flag(arrival, "departed")
					&& !Flag(arrival, "bodyVisible") && !Flag(arrival, "bodySimulated"),
					"the Merc-route player remained playable or visible in the laboratory: " + arrival);
			}
			else
			{
				Require(!Flag(arrival, "observer") && Flag(arrival, "bodyVisible") && Flag(arrival, "bodySimulated"),
					"the normal-route player was hidden or frozen after the shared descent: " + arrival);
			}

			var otherMerc = member ? hostMerc : guestMerc;
			if (otherMerc)
			{
				Require(Flag(arrival, "remoteMercDeparted"), "the remote Merc observer was not excluded on the normal-route client: " + arrival);
			}
		}
		await WaitForPlayablePairAsync(context, cancellationToken).ConfigureAwait(false);
	}

	private static async Task FinishMercAsync(CaseContext context, bool member, CancellationToken cancellationToken)
	{
		try
		{
			var final = await AdvanceEndingAsync(context, member, state => Flag(state, "endScreenActive") && Flag(state, "receiptPanelReady"),
				"the Merc ending did not show the native end screen", cancellationToken).ConfigureAwait(false);
			context.Read(member ? "guest Merc end screen" : "host Merc end screen", final);
			var confirmed = await Recipe(context, member, "surface-ending", cancellationToken, ("mode", "confirm-receipt")).ConfigureAwait(false);
			context.Read(member ? "guest Merc receipt confirmation" : "host Merc receipt confirmation", confirmed);
			Require(Flag(confirmed, "ok") && Flag(confirmed, "receiptConfirmSent"),
				"the native Merc receipt button did not accept its confirmation: " + confirmed);
			var receiptState = await WaitAsync(() => Recipe(context, member, "surface-ending", cancellationToken, ("mode", "read")),
				state => Number(state, "depth") == 11 || Number(state, "storyReceipt") == 3,
				TimeSpan.FromSeconds(10), cancellationToken).ConfigureAwait(false);
			context.Read((member ? "guest" : "host") + " Merc receipt joined the story barrier", receiptState);
			Require(Number(receiptState, "depth") == 11 || Number(receiptState, "storyReceipt") == 3,
				"the native Merc receipt did not finish or enter the lab: " + receiptState);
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

	private static async Task CheckLocalLabOutcomeAsync(CaseContext context, bool member, CancellationToken token)
	{
		Task<JsonElement?> Probe(bool targetMember, string mode) => Recipe(context, targetMember, "lab-biopod", token, ("mode", mode));
		var otherBefore = await Probe(!member, "read").ConfigureAwait(false);
		context.Read((!member ? "guest" : "host") + " before local lab outcome", otherBefore);
		var started = await Probe(member, "critical").ConfigureAwait(false);
		context.Read((member ? "guest" : "host") + " critical lab patient", started);
		Require(Flag(started, "localPatient") && Flag(started, "cutscene") && Flag(started, "textVisible"),
			"the native lab did not start its Biopod alternative for the local patient: " + started);

		var result = await WaitAsync(() => Probe(member, "dismiss"), state => Flag(state, "resultVisible"),
			TimeSpan.FromSeconds(10), token).ConfigureAwait(false);
		context.Read((member ? "guest" : "host") + " Biopod end screen", result);
		Require(Flag(result, "resultVisible") && Number(result, "body") == Number(started, "body"),
			"the local player did not reach the native ending screen on its own body: " + result);

		var otherAfter = await Probe(!member, "read").ConfigureAwait(false);
		context.Read("other client while local player ends", otherAfter);
		Require(Flag(otherAfter, "ok")
			&& Flag(otherAfter, "cutscene") == Flag(otherBefore, "cutscene")
			&& Flag(otherAfter, "resultVisible") == Flag(otherBefore, "resultVisible")
			&& Number(otherAfter, "body") == Number(otherBefore, "body"), "one player's lab outcome affected the other client's body: " + otherAfter);
		await WaitForPlayableAsync(context, member: !member, token).ConfigureAwait(false);
	}

	private static async Task<JsonElement?> AdvanceEndingAsync(CaseContext context, bool member, Func<JsonElement?, bool> ready,
		string error, CancellationToken cancellationToken)
	{
		// The last reveal can finish after this frame's observation. Allow both
		// native fades and a subsequent frame confirming the receipt or descent.
		var state = await WaitAsync(() => Recipe(context, member, "surface-ending", cancellationToken, ("mode", "advance")),
			ready, TimeSpan.FromSeconds(65), cancellationToken).ConfigureAwait(false);
		Require(ready(state), error + ": " + state);
		return state;
	}

	internal static Task<JsonElement?> Recipe(CaseContext context, bool member, string name, CancellationToken token,
		params (string Key, string Value)[] args) => member ? context.MemberRecipeAsync(name, token, args) : context.RecipeAsync(name, token, args);

	internal static Task<JsonElement?> Read(CaseContext context, bool member, CancellationToken token) =>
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
		var window = await context.Session.ActionAsync(member ? context.Session.MemberUrl : context.Session.HostUrl, "state", cancellationToken).ConfigureAwait(false);
		if (Flag(window, "windowVisible"))
		{
			var closed = await context.Session.CloseWindowAsync(member ? context.Session.MemberUrl : context.Session.HostUrl, cancellationToken).ConfigureAwait(false);
			context.Read(label + " CUO overlay closed", closed);
			Require(!Flag(closed, "visible"), label + " CUO overlay stayed open over the native story: " + closed);
		}
	}

	private static bool LayerSettled(JsonElement? state) => Flag(state, "worldExists") && !Flag(state, "generating") && !Flag(state, "regenerating");

	internal static async Task<JsonElement?> WaitAsync(Func<Task<JsonElement?>> read, Func<JsonElement?, bool> ready,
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

	internal static bool Flag(JsonElement? state, string field) => Value(state, field).ValueKind == JsonValueKind.True;

	internal static string Text(JsonElement? state, string field) => Value(state, field).ToString();

	internal static int Number(JsonElement? state, string field) => int.TryParse(Text(state, field), out var value) ? value : -1;

	internal static ulong Unsigned(JsonElement? state, string field) =>
		Value(state, field).ValueKind == JsonValueKind.Number ? Value(state, field).GetUInt64() : 0UL;

	private static JsonElement Value(JsonElement? state, string field) =>
		state is { ValueKind: JsonValueKind.Object } row && row.TryGetProperty(field, out var value) ? value : default;

	internal static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}

/// <summary>Separate bounded acceptance row for host-only and dual-player Merc routes.</summary>
internal sealed class EndingIdentityCase : AcceptanceCase
{
	public override string Name => "ending-identities";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await MercenaryRouteCase.StartAndActivateAsync(context, cancellationToken, compete: true).ConfigureAwait(false);
		await EndingCase.CheckBranchAsync(context, hostScarf: true, guestScarf: false, guestFirst: false, cancellationToken).ConfigureAwait(false);
		await EndingCase.FinishPersonalRoutesAsync(context, hostMerc: true, guestMerc: false, cancellationToken).ConfigureAwait(false);
		await EndingCase.VerifyLabArrivalAsync(context, hostMerc: true, guestMerc: false, cancellationToken).ConfigureAwait(false);
		await MercenaryLifecycleCase.WatchAndStopAsync(context, member: false, cancellationToken).ConfigureAwait(false);

		context.Note(await context.Session.RestartRunAsync(cancellationToken).ConfigureAwait(false));
		await EndingCase.CheckBranchAsync(context, hostScarf: true, guestScarf: true, guestFirst: true, cancellationToken).ConfigureAwait(false);
		await EndingCase.FinishPersonalRoutesAsync(context, hostMerc: true, guestMerc: true, cancellationToken).ConfigureAwait(false);
		await EndingCase.VerifyLabArrivalAsync(context, hostMerc: true, guestMerc: true, cancellationToken).ConfigureAwait(false);
		await MercenaryLifecycleCase.ExitWithoutTargetAsync(context, cancellationToken).ConfigureAwait(false);

		var exits = await Task.WhenAll(
			context.Session.WaitWorldExitAsync(context.Session.HostUrl, cancellationToken),
			context.Session.WaitWorldExitAsync(context.Session.MemberUrl, cancellationToken)).ConfigureAwait(false);
		EndingCase.Require(exits.All(exited => exited), "the personal Merc runs did not return both clients to the menu");
	}
}
