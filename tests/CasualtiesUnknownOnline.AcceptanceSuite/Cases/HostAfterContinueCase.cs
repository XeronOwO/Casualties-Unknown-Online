using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The natural order row: continue a world with no session, then invite. Until 2026-11-17 the
/// IP-direct host refused that order ("IP-direct start refused: a world is running or generating";
/// <c>IpDirectActions.CanStart</c> asked the same question for create and join), so the player had to
/// open the session at the menu first. The row saves, ends the session on the host, leaves the world,
/// continues from the menu alone, opens the session over that restored world, and requires the member
/// to land in the SAME run — the create must adopt the running world, not restart it.
/// </summary>
internal sealed class HostAfterContinueCase : AcceptanceCase
{
	public override string Name => "host-after-continue";

	// The row continues a world that carries the pair's bags, so the next row starts from the batch's empty staging
	// bags rather than from whatever the restored run held.
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands;

	public override CaseCost Cost => CaseCost.NewWorld;

	/// <summary>
	/// It gives up the session and restores a world (tens of seconds); that restore is the cost it declares.
	/// </summary>

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.ClearBodyAsync(cancellationToken).ConfigureAwait(false);
		var provided = await context.RecipeAsync("item-provide", cancellationToken, ("type", "bandage"), ("mode", "create")).ConfigureAwait(false);
		Require(IsTrue(provided, "ok"), "the host needs a carried item: " + Raw(provided));
		var marked = await context.RecipeAsync("item-customize-native", cancellationToken, ("slot", Text(provided, "slot")),
			("label", "HostContinue"), ("swatch", "5")).ConfigureAwait(false);
		Require(IsTrue(marked, "ok"), "the host could not mark the item: " + Raw(marked));
		await context.WaitForCustodyAsync(cancellationToken).ConfigureAwait(false);
		var before = await context.RecipeAsync("body-marker", cancellationToken, ("label", "HostContinue"), ("swatch", "5")).ConfigureAwait(false);
		context.Read("host marker before saving", before);
		Require(Text(before, "count") == "1" && Text(before, "instanceId") is not ("" or "0"), "missing host marker: " + Raw(before));
		await SaveContinueCycle.SaveAsync(context, cancellationToken).ConfigureAwait(false);

		// Only closing the room can persist this change. A successful /save must not mask a lost exit save.
		var crack = await context.RecipeAsync("continue-crack", cancellationToken).ConfigureAwait(false);
		context.Read("host crack after the command save, without a terrain diff", crack);
		Require(IsTrue(crack, "ok"), "could not stage a crack: " + Raw(crack));
		var x = Text(crack, "x");
		var y = Text(crack, "y");
		var adjacent = (ReadInt(crack, "x") + 1).ToString(CultureInfo.InvariantCulture);

		// End the session while both players stand in the world and observe both sides' exit.
		var closeMark = AcceptanceLog.Mark(context.HostLogPath);
		await EndSessionAsync(context, cancellationToken).ConfigureAwait(false);
		var hostLeft = await WaitForStateAsync(
			context.Session,
			context.Session.HostUrl,
			state => Text(state, "role") == "None" && !IsTrue(state, "active"),
			TimeSpan.FromSeconds(15),
			cancellationToken).ConfigureAwait(false);
		context.Read("host after ending the session", hostLeft);
		Require(Text(hostLeft, "role") == "None" && !IsTrue(hostLeft, "active"), "the host kept a session after leaving: " + Raw(hostLeft));
		var memberLeave = WaitForStateAsync(
			context.Session,
			context.Session.MemberUrl,
			state => Text(state, "role") == "None",
			TimeSpan.FromSeconds(25),
			cancellationToken);
		// The host already closed its session. Restore the solo world while the
		// member independently observes the disconnect.
		var soloRestore = ContinueWithoutSessionAsync();
		await Task.WhenAll(memberLeave, soloRestore).ConfigureAwait(false);
		var memberLeft = await memberLeave.ConfigureAwait(false);
		context.Read("member after the session ended", memberLeft);
		Require(Text(memberLeft, "role") == "None", "the member kept its role after the session ended: " + Raw(memberLeft));

		var inWorld = await soloRestore.ConfigureAwait(false);
		context.Read("host standing in the restored world", inWorld);
		Require(IsTrue(inWorld, "inWorld"), "the host did not enter the restored world");
		Require(Text(inWorld, "role") == "None", "the host's own session opened with the continue, so the row would not test the natural order");
		var runBefore = ReadInt(inWorld, "runId");
		Require(runBefore != 0, "the restored world reports no run id: " + Raw(inWorld));
		var soloBody = await context.RecipeAsync("body-items", cancellationToken).ConfigureAwait(false);
		context.Read("host body after solo continue", soloBody);
		var soloImpulse = BodyDetail.Enabled
			? await context.RecipeAsync("body-fluid-forces", cancellationToken).ConfigureAwait(false)
			: null;
		if (BodyDetail.Enabled)
		{
			context.Read("solo liquid response", soloImpulse);
		}
		var soloMarker = await context.RecipeAsync("body-marker", cancellationToken, ("label", "HostContinue"), ("swatch", "5")).ConfigureAwait(false);
		context.Read("host marker after solo continue", soloMarker);
		Require(Text(soloMarker, "count") == "1" && Text(soloMarker, "instanceId") == Text(before, "instanceId"), "solo Continue lost the saved marker: " + Raw(soloMarker));
		var restored = await context.RecipeAsync("block-read-at", cancellationToken, ("x", x), ("y", y)).ConfigureAwait(false);
		context.Read("solo restored crack", restored);
		Require(ReadInt(restored, "block") == 1 && ReadInt(restored, "damage") == 30, "lost material or crack: " + Raw(restored));
		var closeSave = AcceptanceLog.Find(context.HostLogPath, closeMark, "Cut MenuReturn committed");
		Require(closeSave is not null, "closing the room did not commit the exit save");
		context.Note("host exit save: " + closeSave);
		var placed = await context.RecipeAsync("block-set-at", cancellationToken, ("x", adjacent), ("y", y), ("block", "2")).ConfigureAwait(false);
		context.Read("solo placement before hosting", placed);
		Require(Text(placed, "blockBefore") == "0" && ReadInt(placed, "blockAfter") == 2, "solo placement failed: " + Raw(placed));

		// The one action the defect refused: open the session over the world that is already running.
		var logOffset = AcceptanceLog.Mark(context.HostLogPath);
		await context.Session.ActionAsync(context.Session.HostUrl, "open-window", cancellationToken).ConfigureAwait(false);
		await context.Session.ActionAsync(context.Session.HostUrl, "click", cancellationToken, ("-Control", "tab.home")).ConfigureAwait(false);
		await context.Session.ActionAsync(context.Session.HostUrl, "click", cancellationToken, ("-Control", "ip.create_host")).ConfigureAwait(false);
		var hostHosting = await WaitForStateAsync(
			context.Session,
			context.Session.HostUrl,
			state => Text(state, "role") == "Host" && IsTrue(state, "active"),
			TimeSpan.FromSeconds(15),
			cancellationToken).ConfigureAwait(false);
		context.Read("host session over the running world", hostHosting);
		Require(Text(hostHosting, "role") == "Host", "ip.create_host did not open a session over the running world: " + Raw(hostHosting));
		Require(IsTrue(hostHosting, "inWorld"), "opening the session moved the host out of its world: " + Raw(hostHosting));
		Require(ReadInt(hostHosting, "runId") == runBefore, "opening the session replaced the running world: run " + ReadInt(hostHosting, "runId").ToString(CultureInfo.InvariantCulture) + " instead of " + runBefore.ToString(CultureInfo.InvariantCulture));
		var hostingMarker = await context.RecipeAsync("body-marker", cancellationToken, ("label", "HostContinue"), ("swatch", "5")).ConfigureAwait(false);
		context.Read("host marker after opening session", hostingMarker);

		// The member joins the running world. The host's own log is the readable side here: the
		// member's log path resolves inside its sandbox, so a suite-side read of that path opens a
		// different file (2026-11-17: the path answered a sandbox view and the join line was
		// invisible). The host's send line plus the member's own state are the two sides of the relay.
		await context.Session.ActionAsync(context.Session.MemberUrl, "open-window", cancellationToken).ConfigureAwait(false);
		await context.Session.ActionAsync(context.Session.MemberUrl, "click", cancellationToken, ("-Control", "tab.home")).ConfigureAwait(false);
		await Task.Delay(TimeSpan.FromMilliseconds(400), cancellationToken).ConfigureAwait(false);
		await TryClickAsync(context.Session, context.Session.MemberUrl, "ip.notice_confirm", cancellationToken).ConfigureAwait(false);
		await context.Session.ActionAsync(context.Session.MemberUrl, "set-text", cancellationToken, ("-Control", "ip.address"), ("-Text", "127.0.0.1")).ConfigureAwait(false);
		await context.Session.ActionAsync(context.Session.MemberUrl, "set-text", cancellationToken, ("-Control", "ip.port"), ("-Text", context.Session.IpPort)).ConfigureAwait(false);
		await context.Session.ActionAsync(context.Session.MemberUrl, "click", cancellationToken, ("-Control", "ip.join")).ConfigureAwait(false);

		var member = await WaitForStateAsync(
			context.Session,
			context.Session.MemberUrl,
			state => Text(state, "role") == "Guest" && IsTrue(state, "inWorld"),
			TimeSpan.FromSeconds(30),
			cancellationToken,
			onMiss: async attempt =>
			{
				if (attempt % 6 == 5)
				{
					// The member's window may still be building the IP section when the first click lands
					// (measured 2026-11-14: the state offered no ip control yet); ask again before giving up.
					await TryClickAsync(context.Session, context.Session.MemberUrl, "ip.join", cancellationToken).ConfigureAwait(false);
				}
			}).ConfigureAwait(false);
		context.Read("member joined the running world", member);
		Require(Text(member, "role") == "Guest", "the member did not join the session the host opened over its world: " + Raw(member));
		Require(IsTrue(member, "inWorld"), "the member joined the session but never entered the host's world: " + Raw(member));
		Require(ReadInt(member, "runId") == runBefore, "the member entered run " + ReadInt(member, "runId").ToString(CultureInfo.InvariantCulture) + " instead of the host's running run " + runBefore.ToString(CultureInfo.InvariantCulture));
		Require(!IsTrue(member, "gateWaiting"), "the member is still held at the start gate: " + Raw(member));
		var joinedBody = await context.RecipeAsync("body-items", cancellationToken).ConfigureAwait(false);
		context.Read("host body after member entered", joinedBody);
		if (BodyDetail.Enabled)
		{
			var pairedImpulse = await context.RecipeAsync("body-fluid-forces", cancellationToken).ConfigureAwait(false);
			context.Read("same body after hosting", pairedImpulse);
			DirectBodyLiquidCase.CompareImpulses(soloImpulse, pairedImpulse);
		}
		var joinedMarker = await context.RecipeAsync("body-marker", cancellationToken, ("label", "HostContinue"), ("swatch", "5")).ConfigureAwait(false);
		context.Read("host marker after member entered", joinedMarker);

		// The instruction that seats the member is sent through three of the product's own paths, and only two of
		// them log a line: the broadcast that announces a run to everyone waiting ("World join sent to N member(s)")
		// and the targeted re-seat (`[Respawn] sent targeted world join to …`). A member that handshakes while the
		// host already holds the run is answered inside the handshake itself
		// (`src/CasualtiesUnknownOnline.Runtime/Session/Handlers/HandshakeHandler.cs:230`, `RunBaselineFollows:
		// false`, no log line), and the join pump then skips it because it is already in the world. The row's claim
		// is the member's own run id and world entry (required above); the host line is the witness, and a silent
		// handshake is a witness the product does not print, not a join that did not happen (measured 2026-11-25,
		// `.acceptance/all-11`: the member stood in run 6 with `inWorld` true and no host line, while the host's own
		// traffic line read `Send WorldJoin`).
		var joinSent = AcceptanceLog.Find(context.HostLogPath, logOffset, "World join sent to", "targeted world join to");
		var createLine = AcceptanceLog.Find(context.HostLogPath, logOffset, "IP-direct hosting opened over the solo world");
		context.Note("the host logged the adoption: " + (createLine ?? "NO LINE"));
		context.Note(joinSent is null
			? "host sent the entry instruction: no line (the handshake path answers without one); the member's run id and world entry carry the claim"
			: "host sent the entry instruction: " + joinSent);
		var hostRun = await context.Session.ActionAsync(context.Session.HostUrl, "state", cancellationToken).ConfigureAwait(false);
		Require(ReadInt(hostRun, "runId") == runBefore, "the host's run changed while the member joined");

		// The host's roster lists peers whose world entry completed, so it trails the member's own
		// in-world flag by the world's load (2026-11-17: the roster was still empty 9 s after the
		// member's state read inWorld true, then named it). Poll it, do not read it once.
		var roster = Array.Empty<string>();
		var rosterDeadline = DateTime.UtcNow + TimeSpan.FromSeconds(25);
		while (DateTime.UtcNow < rosterDeadline)
		{
			roster = await context.Session.ReadMembersAsync(cancellationToken).ConfigureAwait(false);
			if (roster.Length > 0)
			{
				break;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken).ConfigureAwait(false);
		}

		context.Note("roster after the join: " + string.Join(", ", roster));
		Require(roster.Length > 0, "the host's roster does not name the member it just accepted");
		await context.WaitForCustodyAsync(cancellationToken).ConfigureAwait(false);
		var settledBody = await context.RecipeAsync("body-items", cancellationToken).ConfigureAwait(false);
		context.Read("host body after custody wait", settledBody);
		var after = await context.RecipeAsync("body-marker", cancellationToken, ("label", "HostContinue"), ("swatch", "5")).ConfigureAwait(false);
		context.Read("host marker after the first handshake", after);
		Require(Text(after, "count") == "1" && Text(after, "instanceId") == Text(before, "instanceId"), "host marker changed: " + Raw(after));
		var memberCrack = await context.MemberRecipeAsync("block-read-at", cancellationToken, ("x", x), ("y", y)).ConfigureAwait(false);
		var memberPlacement = await context.MemberRecipeAsync("block-read-at", cancellationToken, ("x", adjacent), ("y", y)).ConfigureAwait(false);
		context.Read("member restored crack", memberCrack);
		context.Read("member solo placement", memberPlacement);
		Require(ReadInt(memberCrack, "block") == 1 && ReadInt(memberCrack, "damage") == 30, "joining member lost the crack: " + Raw(memberCrack));
		Require(ReadInt(memberPlacement, "block") == 2, "joining member lost the solo placement: " + Raw(memberPlacement));
		var unknown = AcceptanceLog.Find(context.HostLogPath, logOffset, "references unknown player");
		Require(unknown is null, "the first handshake left an unbound owner: " + unknown);

		// A5: the member that joined a session opened over a running world must not be left
		// with a ghost role when that session ends, and the next run must accept it again on
		// the same processes. End the adopted session, require the member's role to clear,
		// then open a second session+run and join it. Because the host continued alone, this
		// member has no saved character in that archive and must confirm the native picker
		// before its invited entry can start.
		await EndSessionAsync(context, cancellationToken).ConfigureAwait(false);
		JsonElement? memberAfterEnd = null;
		for (var attempt = 0; attempt < 40; attempt++)
		{
			memberAfterEnd = await context.Session.ActionAsync(context.Session.MemberUrl, "state", cancellationToken).ConfigureAwait(false);
			if (Text(memberAfterEnd, "role") == "None")
			{
				break;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		context.Read("member after the adopted session ended", memberAfterEnd);
		Require(Text(memberAfterEnd, "role") == "None",
			"the member kept a role after the adopted session ended, so it is a ghost: " + Raw(memberAfterEnd));

		await context.Session.ActionAsync(context.Session.HostUrl, "open-window", cancellationToken).ConfigureAwait(false);
		await context.Session.ActionAsync(context.Session.HostUrl, "click", cancellationToken, ("-Control", "tab.home")).ConfigureAwait(false);
		await context.Session.ActionAsync(context.Session.HostUrl, "click", cancellationToken, ("-Control", "ip.create_host")).ConfigureAwait(false);
		await Task.Delay(TimeSpan.FromMilliseconds(400), cancellationToken).ConfigureAwait(false);
		await context.Session.ActionAsync(context.Session.HostUrl, "start-run", cancellationToken).ConfigureAwait(false);
		var hostNext = await WaitForStateAsync(
			context.Session,
			context.Session.HostUrl,
			state => Text(state, "role") == "Host" && IsTrue(state, "inWorld"),
			TimeSpan.FromSeconds(20),
			cancellationToken).ConfigureAwait(false);
		context.Read("host next run", hostNext);
		Require(Text(hostNext, "role") == "Host", "the host did not open the next session: " + Raw(hostNext));
		Require(IsTrue(hostNext, "inWorld"), "the host's next run did not enter the world: " + Raw(hostNext));

		await context.Session.ActionAsync(context.Session.MemberUrl, "open-window", cancellationToken).ConfigureAwait(false);
		await context.Session.ActionAsync(context.Session.MemberUrl, "click", cancellationToken, ("-Control", "tab.home")).ConfigureAwait(false);
		await Task.Delay(TimeSpan.FromMilliseconds(400), cancellationToken).ConfigureAwait(false);
		await TryClickAsync(context.Session, context.Session.MemberUrl, "ip.notice_confirm", cancellationToken).ConfigureAwait(false);
		await context.Session.ActionAsync(context.Session.MemberUrl, "set-text", cancellationToken, ("-Control", "ip.address"), ("-Text", "127.0.0.1")).ConfigureAwait(false);
		await context.Session.ActionAsync(context.Session.MemberUrl, "set-text", cancellationToken, ("-Control", "ip.port"), ("-Text", context.Session.IpPort)).ConfigureAwait(false);
		await context.Session.ActionAsync(context.Session.MemberUrl, "click", cancellationToken, ("-Control", "ip.join")).ConfigureAwait(false);
		var memberNextChoice = await CharacterChoiceCase.ConfirmMemberChoiceAsync(context, 0, cancellationToken).ConfigureAwait(false);
		context.Read("member's native choice for the next run", memberNextChoice);
		Require(IsTrue(memberNextChoice, "confirmed") && ReadInt(memberNextChoice, "selected") == 0,
			"the new member did not confirm a character through the native picker: " + Raw(memberNextChoice));
		var memberNext = await WaitForStateAsync(
			context.Session,
			context.Session.MemberUrl,
			state => Text(state, "role") == "Guest" && IsTrue(state, "inWorld"),
			TimeSpan.FromSeconds(30),
			cancellationToken,
			onMiss: async attempt =>
			{
				if (attempt % 6 == 5)
				{
					await TryClickAsync(context.Session, context.Session.MemberUrl, "ip.join", cancellationToken).ConfigureAwait(false);
				}
			}).ConfigureAwait(false);
		context.Read("member in the next run", memberNext);
		Require(Text(memberNext, "role") == "Guest",
			"the member did not join the next run after the adopted session ended: " + Raw(memberNext));
		Require(IsTrue(memberNext, "inWorld"),
			"the member joined the next session but never entered its world: " + Raw(memberNext));
		Require(ReadInt(memberNext, "runId") == ReadInt(hostNext, "runId"),
			"the member entered run " + ReadInt(memberNext, "runId").ToString(CultureInfo.InvariantCulture)
			+ " instead of the host's next run " + ReadInt(hostNext, "runId").ToString(CultureInfo.InvariantCulture) + ": " + Raw(memberNext));
		Require(!IsTrue(memberNext, "gateWaiting"), "the member is still held at the next run's start gate: " + Raw(memberNext));

		async Task<JsonElement> ContinueWithoutSessionAsync()
		{
			if (IsTrue(hostLeft, "inWorld")
				&& !await context.Session.WaitWorldExitAsync(context.Session.HostUrl, cancellationToken).ConfigureAwait(false))
			{
				await context.Session.ActionAsync(context.Session.HostUrl, "leave-world", cancellationToken).ConfigureAwait(false);
				Require(await context.Session.WaitWorldExitAsync(context.Session.HostUrl, cancellationToken).ConfigureAwait(false),
					"the host did not leave the world before continuing");
			}

			await SaveContinueCycle.ContinueOnlyAsync(context, cancellationToken).ConfigureAwait(false);
			return await WaitForStateAsync(
				context.Session,
				context.Session.HostUrl,
				state => IsTrue(state, "inWorld") && Text(state, "role") == "None",
				TimeSpan.FromSeconds(20),
				cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>Home &gt; Leave: ends the lobby (and, for IP direct, the connection that is the room).</summary>
	private static async Task EndSessionAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.Session.ActionAsync(context.Session.HostUrl, "open-window", cancellationToken).ConfigureAwait(false);
		await context.Session.ActionAsync(context.Session.HostUrl, "click", cancellationToken, ("-Control", "tab.home")).ConfigureAwait(false);
		await context.Session.ActionAsync(context.Session.HostUrl, "click", cancellationToken, ("-Control", "home.leave")).ConfigureAwait(false);
	}

	private static async Task TryClickAsync(SessionDriver session, string url, string control, CancellationToken cancellationToken)
	{
		try
		{
			await session.ActionAsync(url, "click", cancellationToken, ("-Control", control)).ConfigureAwait(false);
		}
		catch (InvalidOperationException)
		{
			// Not offered yet — the poll re-clicks; the address/port fields are offered with it.
		}
	}

	private static async Task<JsonElement> WaitForStateAsync(
		SessionDriver session,
		string url,
		Func<JsonElement, bool> until,
		TimeSpan budget,
		CancellationToken cancellationToken,
		Func<int, Task>? onMiss = null)
	{
		var deadline = DateTime.UtcNow + budget;
		var state = default(JsonElement);
		for (var attempt = 0; DateTime.UtcNow < deadline; attempt++)
		{
			state = await session.ActionAsync(url, "state", cancellationToken).ConfigureAwait(false);
			if (state.ValueKind == JsonValueKind.Object && until(state))
			{
				return state;
			}

			if (onMiss is not null)
			{
				await onMiss(attempt).ConfigureAwait(false);
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		return state;
	}

	private static string Text(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element && element.TryGetProperty(property, out var value)
			? value.ValueKind switch
			{
				JsonValueKind.String => value.GetString() ?? string.Empty,
				JsonValueKind.Number => value.GetRawText(),
				_ => string.Empty,
			}
			: string.Empty;

	private static int ReadInt(JsonElement? reading, string property) =>
		int.TryParse(Text(reading, property), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;

	private static bool IsTrue(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } state
		&& state.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.True;

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}
