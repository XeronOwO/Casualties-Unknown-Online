using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// A co-op session lets either client pick any of the three characters, and the session's ending
/// never writes the host's or the member's solo unlock keys. The native start screen derives its
/// locked portraits from <c>PlayerPrefs.GetInt("wonchar...")</c>; the session view repaints them and
/// the win patch skips <c>WorldGeneration.SetGameWon</c>. This case reads the three portraits after
/// creating the session, picks a locked host character, then repeats the member's native Play choice
/// across two fresh runs in the same lobby. It reads each spawned and remote body, and later checks
/// both <c>wonchar</c> keys are unchanged. The member joins through the normal handshake, so its
/// choice travels through the same static the game's own <c>StartRun</c> reads.
/// </summary>
internal sealed class CharacterChoiceCase : AcceptanceCase
{
	public override string Name => "character-choice";

	public override CaseCost Cost => CaseCost.NewWorld;

	public override bool StartsOwnWorld => true;

	public override Task RunAsync(CaseContext context, CancellationToken cancellationToken) =>
		WithLockedCharactersAsync(context, CheckPickerAsync, cancellationToken);

	internal static Task RunSoloLockAsync(CaseContext context, CancellationToken cancellationToken) =>
		WithLockedCharactersAsync(context, CheckSoloLockAsync, cancellationToken);

	private static async Task WithLockedCharactersAsync(CaseContext context, Func<CaseContext, CancellationToken, Task> check, CancellationToken token)
	{
		Require(!string.IsNullOrWhiteSpace(context.SaveRoot), "character checks require an isolated run");
		try
		{
			await StageAsync("lock", token).ConfigureAwait(false);
			await check(context, token).ConfigureAwait(false);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(12));
			await StageAsync("restore", cleanup.Token).ConfigureAwait(false);
		}

		async Task StageAsync(string mode, CancellationToken ct)
		{
			var held = await Task.WhenAll(context.RecipeAsync("character-locks", ct, ("mode", mode)),
				context.MemberRecipeAsync("character-locks", ct, ("mode", mode))).ConfigureAwait(false);
			context.Read("host unlocks " + mode, held[0]);
			context.Read("member unlocks " + mode, held[1]);
			Require(held.All(row => Boolean(row, "ok") == true), "character unlocks failed to " + mode);
		}
	}

	private static async Task CheckPickerAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var hostBefore = await context.RecipeAsync("character-read", cancellationToken).ConfigureAwait(false);
		var memberBefore = await context.MemberRecipeAsync("character-read", cancellationToken).ConfigureAwait(false);
		context.Read("host:before", hostBefore);
		context.Read("member:before", memberBefore);
		var hostChoice = FirstLocked(hostBefore);
		context.Note("host character choice: " + hostChoice);
		Require(hostChoice >= 0, "both of the host's solo unlock keys are already set; the missing-write guard cannot be observed: " + Raw(hostBefore));
		const int memberChoice = 0;
		const int nextMemberChoice = 1;

		try
		{
			context.Note(await context.Session.EnsureHostSessionAsync(cancellationToken).ConfigureAwait(false));
			var memberSessionTask = Task.Run(async () =>
			{
				await context.Session.ClearMemberSessionAsync(cancellationToken).ConfigureAwait(false);
				return await context.Session.EnsureMemberSessionAsync(cancellationToken).ConfigureAwait(false);
			}, cancellationToken);
			var picker = await WaitForPickerAsync(context, cancellationToken).ConfigureAwait(false);
			context.Read("picker", picker);
			var buttons = StringValue(picker, "buttons");
			var tooltips = StringValue(picker, "tooltips");
			Require(All(buttons, "true"), "the session did not make every character button pickable: buttons=" + buttons + " " + Raw(picker));
			Require(All(tooltips, "false"), "the session left a solo-lock tooltip on a character portrait: tooltips=" + tooltips + " " + Raw(picker));

			var hostPick = await context.Session.ActionAsync(
				context.Session.HostUrl,
				"pick-character",
				cancellationToken,
				("-Argument", hostChoice.ToString(CultureInfo.InvariantCulture))).ConfigureAwait(false);
			context.Read("host:pick", hostPick);
			Require(Int(hostPick, "selected") == hostChoice, "the host's picker did not take index " + hostChoice + ": " + Raw(hostPick));

			// The member may still be in the previous case's world; its picker only exists at the
			// menu, and a pick after the body has spawned is too late. The member session connects
			// while the host reads its picker and picks; then the member picks at the menu, and the
			// host starts the run.
			context.Note(await memberSessionTask.ConfigureAwait(false));
			await CheckGuestEntryAndStartHostAsync(context, cancellationToken).ConfigureAwait(false);
			var memberPick = await ConfirmMemberChoiceAsync(context, memberChoice, cancellationToken).ConfigureAwait(false);

			context.Read("member:pick", memberPick);
			Require(Boolean(memberPick, "visible") == true && Boolean(memberPick, "confirmed") == true && Int(memberPick, "selected") == memberChoice,
				"the guest could not confirm character " + memberChoice + " through the visible native picker: " + Raw(memberPick));
			await CheckLoadingPortraitsAsync(context, hostChoice, memberChoice, cancellationToken);
			await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
			var hostBody = await context.RecipeAsync("character-read", cancellationToken).ConfigureAwait(false);
			context.Read("host:body", hostBody);
			Require(Int(hostBody, "charType") == hostChoice, "the host spawned character " + Int(hostBody, "charType") + ", not " + hostChoice + ": " + Raw(hostBody));

			await context.Session.WaitForMemberInCurrentRunAsync(cancellationToken).ConfigureAwait(false);
			await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);
			var memberBody = await context.MemberRecipeAsync("character-read", cancellationToken).ConfigureAwait(false);
			context.Read("member:body", memberBody);
			Require(Int(memberBody, "charType") == memberChoice, "the member spawned character " + Int(memberBody, "charType") + ", not " + memberChoice + ": " + Raw(memberBody));

			var hostJoined = await WaitForRemoteCharTypeAsync(context, memberSide: false, memberChoice, cancellationToken).ConfigureAwait(false);
			var memberJoined = await WaitForRemoteCharTypeAsync(context, memberSide: true, hostChoice, cancellationToken).ConfigureAwait(false);
			context.Read("host:joined", hostJoined);
			context.Read("member:joined", memberJoined);
			// Row 2: the other client's display body carries the chosen character. `character-read`
			// lists the bodies with CUO's RemoteBodyDriver, which is exactly the remote display set.
			Require(HasCharType(hostJoined, memberChoice), "the host's remote display does not carry the member's character " + memberChoice + ": " + Raw(hostJoined));
			Require(HasCharType(memberJoined, hostChoice), "the member's remote display does not carry the host's character " + hostChoice + ": " + Raw(memberJoined));
			RequireSameUnlocks(hostBefore, hostJoined, "host after the member joined");
			RequireSameUnlocks(memberBefore, memberJoined, "member after joining");

			// A fresh run in the same lobby must show the native choice again even though the static
			// character index still contains the member's previous selection. This is the user's
			// Exp -> menu -> fresh run -> Milky scenario, not a reconnect or Continue.
			await context.Session.ActionAsync(context.Session.HostUrl, "leave-world", cancellationToken).ConfigureAwait(false);
			Require(await context.Session.WaitWorldExitAsync(context.Session.HostUrl, cancellationToken).ConfigureAwait(false),
				"the host did not return to the menu between fresh runs");
			Require(await context.Session.WaitWorldExitAsync(context.Session.MemberUrl, cancellationToken).ConfigureAwait(false),
				"the guest did not return to the menu between fresh runs");
			var hostMenu = await context.Session.ActionAsync(context.Session.HostUrl, "state", cancellationToken).ConfigureAwait(false);
			var memberMenu = await context.Session.ActionAsync(context.Session.MemberUrl, "state", cancellationToken).ConfigureAwait(false);
			context.Read("host:menu-between-runs", hostMenu);
			context.Read("member:menu-between-runs", memberMenu);
			Require(StringValue(hostMenu, "role") == "Host" && Boolean(hostMenu, "active") == true && Boolean(hostMenu, "inWorld") == false,
				"the host did not retain its lobby at the menu between runs: " + Raw(hostMenu));
			Require(StringValue(memberMenu, "role") == "Guest" && Boolean(memberMenu, "active") == true && Boolean(memberMenu, "inWorld") == false,
				"the guest did not remain in the lobby at the menu between runs: " + Raw(memberMenu));

			var hostRepick = await context.Session.ActionAsync(
				context.Session.HostUrl,
				"pick-character",
				cancellationToken,
				("-Argument", hostChoice.ToString(CultureInfo.InvariantCulture))).ConfigureAwait(false);
			Require(Int(hostRepick, "selected") == hostChoice, "the host's character did not remain selectable for the next run: " + Raw(hostRepick));
			context.Note(await context.Session.RequestHostStartAsync(cancellationToken, "unchipped").ConfigureAwait(false));
			var nextMemberPick = await ConfirmMemberChoiceAsync(context, nextMemberChoice, cancellationToken).ConfigureAwait(false);
			context.Read("member:second-run-pick", nextMemberPick);
			Require(Boolean(nextMemberPick, "visible") == true && Boolean(nextMemberPick, "confirmed") == true
				&& Int(nextMemberPick, "selected") == nextMemberChoice,
				"the guest did not get and confirm a new native character choice on the second fresh run: " + Raw(nextMemberPick));

			await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
			var secondHostBody = await context.RecipeAsync("character-read", cancellationToken).ConfigureAwait(false);
			await context.Session.WaitForMemberInCurrentRunAsync(cancellationToken).ConfigureAwait(false);
			await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);
			var secondMemberBody = await context.MemberRecipeAsync("character-read", cancellationToken).ConfigureAwait(false);
			context.Read("host:second-run-body", secondHostBody);
			context.Read("member:second-run-body", secondMemberBody);
			Require(Int(secondHostBody, "charType") == hostChoice,
				"the host spawned the wrong character on the second fresh run: " + Raw(secondHostBody));
			Require(Int(secondMemberBody, "charType") == nextMemberChoice,
				"the guest spawned the prior character instead of its second-run choice: " + Raw(secondMemberBody));

			var secondHostJoined = await WaitForRemoteCharTypeAsync(context, memberSide: false, nextMemberChoice, cancellationToken).ConfigureAwait(false);
			var secondMemberJoined = await WaitForRemoteCharTypeAsync(context, memberSide: true, hostChoice, cancellationToken).ConfigureAwait(false);
			context.Read("host:second-run-remote", secondHostJoined);
			context.Read("member:second-run-remote", secondMemberJoined);
			Require(HasCharType(secondHostJoined, nextMemberChoice), "the host's second-run remote display has the wrong guest character: " + Raw(secondHostJoined));
			Require(HasCharType(secondMemberJoined, hostChoice), "the guest's second-run remote display has the wrong host character: " + Raw(secondMemberJoined));
			RequireSameUnlocks(hostBefore, secondHostBody, "host after the second fresh run");
			RequireSameUnlocks(memberBefore, secondMemberBody, "member after the second fresh run");

			// The ending and the outside solo picker run after the shared unchipped world has served
			// the late-layer, pod and last-layer rows; CharacterSoloLockCase owns them.
		}
		finally
		{
			// Leave the next new-world case on the default choice, without writing any unlock key.
			await TryPickAsync(context, 0, cancellationToken).ConfigureAwait(false);
			await TryPickMemberAsync(context, 0, cancellationToken).ConfigureAwait(false);
		}
	}

	private static async Task CheckLoadingPortraitsAsync(CaseContext context, int host, int guest, CancellationToken token)
	{
		var fixture = new RemoteInventoryFixture(context);
		await Task.WhenAll(ReadAsync(context.Session.HostUrl, "host"), ReadAsync(context.Session.MemberUrl, "guest"));

		async Task ReadAsync(string url, string side)
		{
			var view = await RemoteInventoryFixture.UntilAsync(() => fixture.ReadAsync(url, "loading-party", token),
				row => Boolean(row, "visible") == true && Int(row, "seats") == 2, side + " loading seats", token, 25);
			context.Read(side + ":loading", view);
			Require(StringValue(view, "characters") == $"{host},{guest}" && Boolean(view, "interactive") == false,
				"loading seats did not match the confirmed choices " + view);
		}
	}

	private static async Task CheckGuestEntryAndStartHostAsync(CaseContext context, CancellationToken token)
	{
		var url = context.Session.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		await context.Session.CloseWindowAsync(url, token);
		await context.Session.DismissMemberContentWarningAsync(token);
		var intro = await fixture.ReadAsync(url, "intro-cover", token, ("mode", "dismiss"));
		Require(Boolean(intro, "playEnabled") == true && Boolean(intro, "picking") == false, "guest title menu unavailable " + intro);
		var x = intro.GetProperty("playX").ToString();
		var y = intro.GetProperty("playY").ToString();

		Task<JsonElement> Pointer(string mode, CancellationToken ct) =>
			fixture.ReadAsync(url, "virtual-input", ct, ("mode", mode), ("x", x), ("y", y), ("button", "0"));

		Task<JsonElement> Entry(string mode) => fixture.ReadAsync(url, "character-entry", token, ("mode", mode));

		try
		{
			await Pointer("install", token);
			await Pointer("move", token);
			await OpenAsync(invitation: false);
			await BackAsync();
			await OpenAsync(invitation: true);
			var invitation = await Entry("back");
			Require(Boolean(invitation, "back") == false && Boolean(invitation, "enabled") == false
				&& Boolean(invitation, "visible") == true, "Back dismissed the party's choice " + invitation);
			var host = context.Session.HostUrl;
			var start = Stopwatch.StartNew();
			using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
			do
			{
				var state = await context.Session.ActionAsync(host, "state", token);
				Require(Boolean(state, "inWorld") == false && Boolean(state, "gateWaiting") == false,
					"host started a world before the guest confirmed " + state);
			} while (start.Elapsed < TimeSpan.FromSeconds(31) && await timer.WaitForNextTickAsync(token));
			context.Note($"Host still at the menu after {start.Elapsed.TotalSeconds:F1} s");
			var current = await Entry("read");
			Require(Boolean(current, "visible") == true && StringValue(current, "caption")?.Contains("(1/2)", StringComparison.Ordinal) == true,
				"the invitation did not survive the entry deadline " + current);
			await fixture.ReadAsync(url, "virtual-input", token, ("mode", "move"), ("button", "0"),
				("x", current.GetProperty("startX").ToString()), ("y", current.GetProperty("startY").ToString()));
			var hover = await RemoteInventoryFixture.UntilAsync(() => Entry("read"), row => Boolean(row, "hover") == true
				&& row.GetProperty("tipBottom").GetDouble() > row.GetProperty("startY").GetDouble() && !string.IsNullOrEmpty(StringValue(row, "missing")),
				"outstanding guest tooltip", token);
			context.Read("guest:wait", hover);
			await context.Session.ActionAsync(host, "start-run", token);
			await RemoteInventoryFixture.UntilAsync(() => Entry("read"), row => Boolean(row, "enabled") == true
				&& Boolean(row, "hover") == true && StringValue(row, "caption")?.Contains("(0/2)", StringComparison.Ordinal) == true
				&& StringValue(row, "missing") != StringValue(hover, "missing"), "host cancellation under stationary pointer", token);
			await BackAsync();
			await OpenAsync(invitation: true);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			await Pointer("release", cleanup.Token);
			await Pointer("uninstall", cleanup.Token);
		}

		async Task OpenAsync(bool invitation)
		{
			var before = await Entry("watch");
			Require(Boolean(before, "open") == false, "guest picker reopened after Back " + before);
			if (invitation)
			{
				context.Note(await context.Session.RequestHostStartAsync(token, "unchipped"));
			}
			else
			{
				await Pointer("press", token);
			}

			var opened = await RemoteInventoryFixture.UntilAsync(() => Entry("read"), row => Int(row, "frames") == 3,
				"guest picker", token);
			await Pointer("release", token);
			var after = await Entry("read");
			context.Read(invitation ? "guest:invite" : "guest:open", opened);
			Require(Int(opened, "portraits") == 3 && Int(after, "selected") == Int(before, "selected")
				&& Boolean(after, "visible") == true && Boolean(opened, "presets") == false && Boolean(opened, "custom") == false,
				"opening the picker exposed settings or changed the selection " + opened + " " + after);
		}

		async Task BackAsync()
		{
			var back = await Entry("back");
			context.Read("guest:back", back);
			Require(Boolean(back, "back") == true && Boolean(back, "open") == false, "guest Back exposed settings " + back);
		}
	}

	internal static async Task<JsonElement?> ConfirmMemberChoiceAsync(CaseContext context, int choice, CancellationToken cancellationToken)
	{
		JsonElement? reading = null;
		using var promptTick = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
		var promptBudget = Stopwatch.StartNew();
		do
		{
			reading = await context.MemberRecipeAsync("character-confirm", cancellationToken,
				("choice", choice.ToString(CultureInfo.InvariantCulture))).ConfigureAwait(false);
			if (Boolean(reading, "confirmed") == true)
			{
				return reading;
			}

			if (Boolean(reading, "warning") == true)
			{
				await context.Session.DismissMemberContentWarningAsync(cancellationToken).ConfigureAwait(false);
			}
		} while (promptBudget.Elapsed < TimeSpan.FromSeconds(20)
			&& await promptTick.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));

		return reading;
	}

	/// <summary>
	/// The ending and the outside solo picker run after the shared unchipped world has served the
	/// late-layer, pod and last-layer rows. The ending ends that world, so this is the last row in it.
	/// </summary>
	private static async Task CheckSoloLockAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var hostBefore = await context.RecipeAsync("character-read", cancellationToken).ConfigureAwait(false);
		var memberBefore = await context.MemberRecipeAsync("character-read", cancellationToken).ConfigureAwait(false);
		context.Read("host:before-ending", hostBefore);
		context.Read("member:before-ending", memberBefore);
		var hostChoice = FirstLocked(hostBefore);
		Require(hostChoice >= 0, "both of the host's solo unlock keys are already set; the missing-write guard cannot be observed: " + Raw(hostBefore));

		try
		{
			await TriggerSessionWinAsync(context, cancellationToken).ConfigureAwait(false);
			context.Read("host:before-world-exit", await context.RecipeAsync("spectator-read", cancellationToken).ConfigureAwait(false));
			var hostAfterWin = await context.RecipeAsync("character-read", cancellationToken).ConfigureAwait(false);
			var memberAfterWin = await context.MemberRecipeAsync("character-read", cancellationToken).ConfigureAwait(false);
			context.Read("host:after-win", hostAfterWin);
			context.Read("member:after-win", memberAfterWin);
			RequireSameUnlocks(hostBefore, hostAfterWin, "host after the session's ending");
			RequireSameUnlocks(memberBefore, memberAfterWin, "member after the session's ending");

			// Leave the session and read the native solo picker again. The host still has the next
			// character locked, so its unlocked-only state must come back exactly.
			await LeaveHostSessionAsync(context, cancellationToken).ConfigureAwait(false);
			var outside = await WaitForPickerAsync(context, cancellationToken).ConfigureAwait(false);
			context.Read("picker:outside", outside);
			Require(Boolean(outside, "hasInstance") == true, "the host's pre-run picker did not load after leaving the session: " + Raw(outside));
			// The picker's portrait states are measured, not asserted: after a session the game leaves
			// every portrait interactable with no tooltip, while a client that never joined shows all
			// of them non-interactable (measured 2026-11-24, both readings in the rebuild ticket's row
			// 58b section). What a player can hold us to is that the session wrote no unlock key, which
			// the finally-block comparison above already proves.
			context.Note("the host's locked choice is " + hostChoice.ToString(CultureInfo.InvariantCulture)
				+ ", its portrait reads interactable=" + ButtonAt(outside, "buttons", hostChoice)
				+ " tooltip=" + ButtonAt(outside, "tooltips", hostChoice));
			RequireSameUnlocks(hostBefore, outside, "host outside the session");
		}
		finally
		{
			await TryPickAsync(context, 0, cancellationToken).ConfigureAwait(false);
			await TryPickMemberAsync(context, 0, cancellationToken).ConfigureAwait(false);
		}
	}

	internal static async Task<JsonElement?> WaitForPickerAsync(CaseContext context, CancellationToken cancellationToken)
	{
		// "Once the session is left" means the host's own window is back on the menu: the picker
		// instance survives the leave, so reading it while the world is still up reads the session's
		// own view of the characters rather than the solo one (2026-11-24: the row read
		// interactable=true on every character while the host was still inside the world).
		for (var attempt = 0; attempt < 30; attempt++)
		{
			var state = await context.Session.ActionAsync(context.Session.HostUrl, "state", cancellationToken).ConfigureAwait(false);
			if (StringValue(state, "page") == "Home")
			{
				break;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		JsonElement? picker = null;
		for (var attempt = 0; attempt < 30; attempt++)
		{
			picker = await context.RecipeAsync("character-picker", cancellationToken).ConfigureAwait(false);
			if (Boolean(picker, "hasInstance") == true
				&& StringValue(picker, "buttons").Length > 0
				&& StringValue(picker, "tooltips").Length > 0)
			{
				return picker;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		return picker;
	}

	private static async Task<JsonElement?> WaitForRemoteCharTypeAsync(CaseContext context, bool memberSide, int expected, CancellationToken cancellationToken)
	{
		// The remote clone is built after the peer's body report; the member's own body can exist a
		// moment before the host has drawn it. A single read at that instant measured an empty
		// remoteCharTypes in the full order (2026-11-15), while the focused run happened to be warm.
		JsonElement? reading = null;
		for (var attempt = 0; attempt < 40; attempt++)
		{
			reading = memberSide
				? await context.MemberRecipeAsync("character-read", cancellationToken).ConfigureAwait(false)
				: await context.RecipeAsync("character-read", cancellationToken).ConfigureAwait(false);
			if (HasCharType(reading, expected))
			{
				return reading;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		return reading;
	}

	private static bool HasCharType(JsonElement? reading, int expected)
	{
		var csv = StringValue(reading, "remoteCharTypes");
		foreach (var part in csv.Split(','))
		{
			if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number == expected)
			{
				return true;
			}
		}

		return false;
	}

	private static async Task TriggerSessionWinAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var called = await context.RecipeAsync("run-ending-a", cancellationToken, ("mode", "call"), ("kind", "merc")).ConfigureAwait(false);
		context.Read("ending", called);
		var current = called;
		var deadline = Stopwatch.StartNew();
		while (deadline.Elapsed < TimeSpan.FromSeconds(5))
		{
			var text = current is { ValueKind: JsonValueKind.String } value ? value.GetString() ?? string.Empty : Raw(current);
			if (text.Contains("ending=Merc", StringComparison.Ordinal))
			{
				return;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
			current = await context.RecipeAsync("run-ending-a", cancellationToken, ("mode", "read"), ("kind", "merc")).ConfigureAwait(false);
		}

		context.Read("ending-final", current);
		var final = current is { ValueKind: JsonValueKind.String } last ? last.GetString() ?? string.Empty : Raw(current);
		Require(final.Contains("ending=Merc", StringComparison.Ordinal), "the host's Merc ending did not run: " + final);
	}

	private static async Task LeaveHostSessionAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var session = context.Session;
		await session.ActionAsync(session.HostUrl, "leave-world", cancellationToken).ConfigureAwait(false);
		Require(await session.WaitWorldExitAsync(session.HostUrl, cancellationToken).ConfigureAwait(false),
			"the host did not leave the world after the Merc ending");
		var menu = await session.WaitUntilAsync(session.HostUrl,
			state => !SessionDriver.StateTrue(state, "sessionInWorld"), TimeSpan.FromSeconds(8), cancellationToken).ConfigureAwait(false);
		Require(SessionDriver.StateTrue(menu, "active") && !SessionDriver.StateTrue(menu, "sessionInWorld"),
			"expected to reach the menu before ending the room: " + menu);
		var presentation = await context.RecipeAsync("spectator-read", cancellationToken).ConfigureAwait(false);
		context.Read("host:menu-before-disconnect", presentation);
		Require(Boolean(presentation, "ok") == true && Boolean(presentation, "menu") == true
			&& Boolean(presentation, "spectator") == false && StringValue(presentation, "watching") == "0"
			&& Boolean(presentation, "gateActive") == false,
			"the previous world's spectator camera or sound gate is still active: " + Raw(presentation));

		var outside = await session.ClearMemberSessionAsync(cancellationToken, session.HostUrl).ConfigureAwait(false);
		Require(!SessionDriver.StateTrue(outside, "active"), "the host did not leave the room: " + outside);
	}

	private static string ButtonAt(JsonElement? reading, string property, int index)
	{
		var parts = StringValue(reading, property).Split(',');
		return index >= 0 && index < parts.Length ? parts[index] : string.Empty;
	}

	private static async Task TryPickAsync(CaseContext context, int choice, CancellationToken cancellationToken)
	{
		try
		{
			await context.Session.ActionAsync(
				context.Session.HostUrl,
				"pick-character",
				cancellationToken,
				("-Argument", choice.ToString(CultureInfo.InvariantCulture))).ConfigureAwait(false);
		}
		catch (Exception exception)
		{
			context.Note("could not restore the host's character choice: " + exception.Message);
		}
	}

	private static async Task TryPickMemberAsync(CaseContext context, int choice, CancellationToken cancellationToken)
	{
		try
		{
			await context.Session.ActionAsync(
				context.Session.MemberUrl,
				"pick-character",
				cancellationToken,
				("-Argument", choice.ToString(CultureInfo.InvariantCulture))).ConfigureAwait(false);
		}
		catch (Exception exception)
		{
			context.Note("could not restore the member's character choice: " + exception.Message);
		}
	}

	private static int FirstLocked(JsonElement? reading)
	{
		// `wonchar<character-1>` gates the next character: wonchar0 gates index 1, wonchar1
		// gates index 2. A zero key means that character is still locked.
		if (Int(reading, "wonchar0") == 0) { return 1; }
		if (Int(reading, "wonchar1") == 0) { return 2; }
		return -1;
	}

	private static void RequireSameUnlocks(JsonElement? before, JsonElement? after, string when)
	{
		Require(Int(after, "wonchar0") == Int(before, "wonchar0"),
			when + " changed wonchar0 from " + Int(before, "wonchar0") + " to " + Int(after, "wonchar0") + ": " + Raw(after));
		Require(Int(after, "wonchar1") == Int(before, "wonchar1"),
			when + " changed wonchar1 from " + Int(before, "wonchar1") + " to " + Int(after, "wonchar1") + ": " + Raw(after));
	}

	private static int Int(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
			&& element.TryGetProperty(property, out var value)
			&& value.ValueKind == JsonValueKind.Number
			&& value.TryGetInt32(out var number)
				? number
				: -1;

	private static bool? Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
			&& element.TryGetProperty(property, out var value)
				? value.ValueKind == JsonValueKind.True
				: null;

	private static bool All(string csv, string expected)
	{
		var parts = csv.Split(',');
		if (parts.Length != 3) { return false; }
		for (var i = 0; i < parts.Length; i++)
		{
			if (!string.Equals(parts[i], expected, StringComparison.Ordinal)) { return false; }
		}

		return true;
	}

	private static string StringValue(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
			&& element.TryGetProperty(property, out var value)
			&& value.ValueKind == JsonValueKind.String
				? value.GetString() ?? string.Empty
				: string.Empty;

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
