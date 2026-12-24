using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The host's `/heal` reaches every player in the session, not only the host: a wounded member is
/// restored on its OWN client. A row from the session/console sweep (the split body-verb service's
/// acceptance rows 1-2, which named `/heal @a`), read on the release build over the sandboxed
/// IP-direct session.
/// </summary>
internal sealed class ConsoleHealCase : AcceptanceCase
{
	public override string Name => "console-heal";

	/// <summary>The seeded wound the row heals away, left wounded when the heal itself throws.</summary>
	public override CaseLeftovers Leaves => CaseLeftovers.Body;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		// The verb resets a body that is in the world; a host that is still at the menu answers
		// "this client is not in the world, so there is no body to reset" — the reading an earlier
		// suite run produced. Wait for the world, then read the member the host will heal.
		var hostState = await context.Session
			.WaitUntilAsync(context.Session.HostUrl, state => SessionDriver.StateTrue(state, "inWorld") && !SessionDriver.StateTrue(state, "gateWaiting"), TimeSpan.FromSeconds(60), cancellationToken)
			.ConfigureAwait(false);
		Require(SessionDriver.StateTrue(hostState, "inWorld"), "the host is not in a world");

		var members = await context.Session.ReadMembersAsync(cancellationToken).ConfigureAwait(false);
		if (members.Length > 0)
		{
			context.UseMember(members[0]);
		}

		// The heal is EXECUTED on the target's own client (the host only relays the verb), so the
		// member must be in the world too — a member at the menu answers "no body to reset".
		var joined = await context.Session.EnsureMemberAsync(cancellationToken).ConfigureAwait(false);
		context.Note("member before the heal: " + joined);
		var memberState = await context.Session
			.WaitUntilAsync(context.Session.MemberUrl, state => SessionDriver.StateTrue(state, "inWorld"), TimeSpan.FromSeconds(30), cancellationToken)
			.ConfigureAwait(false);
		Require(SessionDriver.StateTrue(memberState, "inWorld"), "the member is not in the world to be healed");

		// The reset needs a BODY, not just an in-world flag: the member's own body must have a
		// position before the verb lands ("this client is not in the world, so there is no body to
		// reset" was the answer a host-side heal got while the scene was still coming up).
		for (var wait = 0; wait < 40; wait++)
		{
			var probe = await context.MemberRecipeAsync("body-read", cancellationToken).ConfigureAwait(false);
			if (probe is { ValueKind: JsonValueKind.Object } probeBody
				&& probeBody.TryGetProperty("localBody", out var local)
				&& local.ValueKind == JsonValueKind.Object
				&& local.TryGetProperty("positionY", out var y)
				&& y.ValueKind == JsonValueKind.Number
				&& y.GetDouble() > 0)
			{
				context.Read("member-body", probe);
				break;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		// The verb itself runs in the HOST's world context: its own body must exist (the answer
		// "this client is not in the world, so there is no body to reset" was a host whose state
		// said in-world while its body was still coming up).
		for (var wait = 0; wait < 40; wait++)
		{
			var hostBody = await context.RecipeAsync("body-read", cancellationToken).ConfigureAwait(false);
			if (hostBody is { ValueKind: JsonValueKind.Object } hostBodyElement
				&& hostBodyElement.TryGetProperty("localBody", out var hostLocal)
				&& hostLocal.ValueKind == JsonValueKind.Object
				&& hostLocal.TryGetProperty("positionY", out var hostY)
				&& hostY.ValueKind == JsonValueKind.Number
				&& hostY.GetDouble() > 0)
			{
				context.Read("host-body", hostBody);
				break;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		// The member must be wounded for the heal to have something to restore: a cut on a limb is
		// the game's own wound seed, and the member's own client reads the limb it carries. The seed
		// is applied by the target's own frame, and a heal sent in the same frame lands FIRST (the
		// wound then reopens over the healed body — measured: a heal answered applied and stored while
		// the member's limb read 0.309). The case waits for the wound before it heals.
		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);

		// A body left by an earlier case can carry a prosthetic limb whose `Limb.body` is null; the seed
		// dereferences that field. Pick an attached, non-head limb from the member's own reading instead
		// of assuming limb 0.
		var limbIndex = -1;
		for (var candidate = 0; candidate < 6; candidate++)
		{
			var probe = await context.MemberRecipeAsync("limb-read", cancellationToken,
				("source", "local"),
				("limb", candidate.ToString(CultureInfo.InvariantCulture)),
				("target", context.MemberId)).ConfigureAwait(false);
			if (probe is { ValueKind: JsonValueKind.Object } element
				&& element.TryGetProperty("dismembered", out var dismembered) && dismembered.ValueKind == JsonValueKind.False
				&& element.TryGetProperty("hasBody", out var hasBody) && hasBody.ValueKind == JsonValueKind.True
				&& (!element.TryGetProperty("isHead", out var isHead) || isHead.ValueKind != JsonValueKind.True)
				&& element.TryGetProperty("skinHealth", out var skin) && skin.ValueKind == JsonValueKind.Number)
			{
				limbIndex = candidate;
				break;
			}
		}

		Require(limbIndex >= 0, "the member has no attached non-head limb to wound");
		var limb = limbIndex.ToString(CultureInfo.InvariantCulture);
		context.Note($"wounding the member's limb {limbIndex}");

		// The seed dereferences the limb's own body, and a member that joined a moment ago can still be
		// between frames (a null inside ImpactDamage). Retry before calling it a finding.
		JsonElement? seeded = null;
		for (var seedAttempt = 0; seedAttempt < 4; seedAttempt++)
		{
			try
			{
				seeded = await context.MemberRecipeAsync("wound-seed", cancellationToken, ("limb", limb), ("force", "300"), ("infection", "0")).ConfigureAwait(false);
				break;
			}
			catch (Exception) when (seedAttempt < 3)
			{
				await Task.Delay(TimeSpan.FromMilliseconds(750), cancellationToken).ConfigureAwait(false);
			}
		}

		context.Read("member-wound", seeded);
		JsonElement? wounded = null;
		var woundLanded = false;
		for (var wait = 0; wait < 40; wait++)
		{
			wounded = await context.MemberRecipeAsync("limb-read", cancellationToken, ("source", "local"), ("limb", limb), ("target", context.MemberId)).ConfigureAwait(false);
			woundLanded = Number(wounded, "skinHealth") < 80 || Number(wounded, "bleedAmount") > 0.5 || Boolean(wounded, "dislocated") == true;
			if (woundLanded)
			{
				break;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		context.Read("member-limb-wounded", wounded);
		Require(woundLanded, "the wound seed did not land on the member's limb: " + Raw(wounded));

		// Keep the member's trace for diagnosis. Some successful resets emit no
		// line, so start reading the limb as soon as the command returns.
		var resetLog = await context.Session.ReadLogPathAsync(context.Session.MemberUrl, cancellationToken).ConfigureAwait(false);
		var resetMark = resetLog.Length == 0 ? 0 : AcceptanceLog.Mark(resetLog);

		// The host runs the console verb; its answer is the reading that the command was accepted.
		var answer = await context.Session.ActionAsync(context.Session.HostUrl, "console", cancellationToken, ("-Text", "/heal @a")).ConfigureAwait(false);
		context.Read("console-answer", answer);
		Require(Boolean(answer, "applied") == true,
			"the host's own console did not accept /heal: " + answer.GetRawText());

		var healed = await context.MemberRecipeAsync("limb-read", cancellationToken, ("source", "local"), ("limb", limb), ("target", context.MemberId)).ConfigureAwait(false);
		context.Read("member-limb-at-reset", healed);
		for (var wait = 0; wait < 60 && !LimbRestored(healed); wait++)
		{
			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
			healed = await context.MemberRecipeAsync("limb-read", cancellationToken, ("source", "local"), ("limb", limb), ("target", context.MemberId)).ConfigureAwait(false);
		}

		var resetLine = resetLog.Length == 0 ? null : AcceptanceLog.Find(resetLog, resetMark, "local body reset");
		context.Read("member-reset-line", JsonSerializer.SerializeToElement(resetLine));
		context.Read("member-limb-healed", healed);
		Require(LimbRestored(healed), "the member's limb was not restored by the host's /heal: " + Raw(healed));

		await CheckBleedingDeathRecoveryAsync(context, limbIndex, cancellationToken).ConfigureAwait(false);
	}

	private static async Task CheckBleedingDeathRecoveryAsync(CaseContext context, int limbIndex, CancellationToken cancellationToken)
	{
		double? memberZoom = null;
		double? hostZoom = null;
		try
		{
			var memberCamera = await context.MemberRecipeAsync("nested-backpack", cancellationToken,
				("mode", "zoom"), ("outer", "0"), ("inner", "0"), ("sibling", "0"), ("wanted", "0"), ("zoom", "3")).ConfigureAwait(false);
			context.Read("member-bleeding-visual-camera", memberCamera);
			Require(Boolean(memberCamera, "ok") == true, "could not set the member's temporary close-up: " + Raw(memberCamera));
			memberZoom = Number(memberCamera, "zoom");

			var hostCamera = await context.RecipeAsync("nested-backpack", cancellationToken,
				("mode", "zoom"), ("outer", "0"), ("inner", "0"), ("sibling", "0"), ("wanted", "0"), ("zoom", "3")).ConfigureAwait(false);
			context.Read("host-bleeding-visual-camera", hostCamera);
			Require(Boolean(hostCamera, "ok") == true, "could not set the host's temporary close-up: " + Raw(hostCamera));
			hostZoom = Number(hostCamera, "zoom");

			var seeded = await context.MemberRecipeAsync("bleeding-patient", cancellationToken).ConfigureAwait(false);
			context.Read("member-near-bleeding-death", seeded);
			Require(Boolean(seeded, "ok") == true, "could not stage the native bleeding-death fixture: " + Raw(seeded));

			JsonElement? deadState = null;
			for (var wait = 0; wait < 60; wait++)
			{
				deadState = await context.MemberRecipeAsync("body-read", cancellationToken).ConfigureAwait(false);
				var body = LocalBody(deadState);
				if (Boolean(body, "alive") == false && Boolean(deadState, "deathReceiptVisible") == true)
				{
					break;
				}

				await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
			}

			context.Read("member-native-bleeding-death", deadState);
			Require(Boolean(LocalBody(deadState), "alive") == false && Boolean(deadState, "deathReceiptVisible") == true,
				"the native bleeding fixture did not reach the member's death screen: " + Raw(deadState));

			var answer = await context.Session.ActionAsync(context.Session.HostUrl, "console", cancellationToken, ("-Text", "/heal @a")).ConfigureAwait(false);
			context.Read("host-heals-dead-member", answer);
			Require(Boolean(answer, "applied") == true, "the host's /heal @a did not reach the dead member: " + answer.GetRawText());

			JsonElement? revived = null;
			JsonElement? memberView = null;
			JsonElement? hostView = null;
			var clean = false;
			for (var wait = 0; wait < 40; wait++)
			{
				var readings = await Task.WhenAll(
					context.MemberRecipeAsync("body-read", cancellationToken),
					context.MemberRecipeAsync("body-ownership", cancellationToken),
					context.RecipeAsync("body-ownership", cancellationToken)).ConfigureAwait(false);
				revived = readings[0];
				memberView = readings[1];
				hostView = readings[2];
				clean = Boolean(LocalBody(revived), "alive") == true
					&& CleanBlood(FindBody(memberView, local: true))
					&& CleanBlood(FindBody(hostView, local: false));
				if (clean)
				{
					break;
				}

				await Task.Delay(TimeSpan.FromMilliseconds(150), cancellationToken).ConfigureAwait(false);
			}

			context.Read("member-revived-body", revived);
			context.Read("member-revived-own-view", FindBody(memberView, local: true));
			context.Read("host-revived-member-clone", FindBody(hostView, local: false));
			Require(clean, "the dead member or host clone retained blood/particle state after /heal: member="
				+ Raw(FindBody(memberView, local: true)) + "; hostClone=" + Raw(FindBody(hostView, local: false)));

			await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
			memberView = await context.MemberRecipeAsync("body-ownership", cancellationToken).ConfigureAwait(false);
			hostView = await context.RecipeAsync("body-ownership", cancellationToken).ConfigureAwait(false);
			context.Read("member-revived-own-view-after-settle", FindBody(memberView, local: true));
			context.Read("host-revived-member-clone-after-settle", FindBody(hostView, local: false));
			Require(CleanBlood(FindBody(memberView, local: true)) && CleanBlood(FindBody(hostView, local: false)),
				"blood particles or overlays resumed after the reset settled: member="
				+ Raw(FindBody(memberView, local: true)) + "; hostClone=" + Raw(FindBody(hostView, local: false)));

			for (var index = 0; index < 15; index++)
			{
				var healed = await context.MemberRecipeAsync("limb-read", cancellationToken,
					("source", "local"), ("limb", index.ToString(CultureInfo.InvariantCulture)), ("target", context.MemberId)).ConfigureAwait(false);
				context.Read($"member-limb-{index}-after-bleeding-death-heal", healed);
				Require(LimbRestored(healed), $"member limb {index} was not restored after bleeding death: {Raw(healed)}");
			}

			var freshWound = await context.MemberRecipeAsync("wound-seed", cancellationToken,
				("limb", limbIndex.ToString(CultureInfo.InvariantCulture)), ("force", "300"), ("infection", "0")).ConfigureAwait(false);
			context.Read("member-fresh-wound-after-death", freshWound);
			Require(Boolean(freshWound, "ok") == true && Number(freshWound, "skinHealth") < 99 && Number(freshWound, "bleedAmount") > 0.5,
				"a fresh native wound did not work after death and recovery: " + Raw(freshWound));

			var freshLocal = await context.MemberRecipeAsync("limb-read", cancellationToken,
				("source", "local"), ("limb", limbIndex.ToString(CultureInfo.InvariantCulture)), ("target", context.MemberId)).ConfigureAwait(false);
			context.Read("member-fresh-wound-local-limb", freshLocal);
			Require(Number(freshLocal, "skinHealth") < 99 && Number(freshLocal, "bleedAmount") > 0.5,
				"the member's local limb did not retain the fresh wound: " + Raw(freshLocal));

			var freshRemote = false;
			JsonElement? freshMemberView = null;
			JsonElement? freshHostView = null;
			for (var wait = 0; wait < 20; wait++)
			{
				var views = await Task.WhenAll(
					context.MemberRecipeAsync("body-ownership", cancellationToken),
					context.RecipeAsync("body-ownership", cancellationToken)).ConfigureAwait(false);
				freshMemberView = views[0];
				freshHostView = views[1];
				freshRemote = Number(FindBody(freshMemberView, local: true), "bleed") > 0.5
					&& Number(FindBody(freshHostView, local: false), "bleed") > 0.5;
				if (freshRemote)
				{
					break;
				}

				await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
			}

			context.Read("member-fresh-wound-own-view", FindBody(freshMemberView, local: true));
			context.Read("host-fresh-wound-member-clone", FindBody(freshHostView, local: false));
			Require(freshRemote, "the fresh post-recovery wound did not reach the observer clone");
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(12));
			try
			{
				var cleanupAnswer = await context.Session.ActionAsync(context.Session.HostUrl, "console", cleanup.Token, ("-Text", "/heal @a")).ConfigureAwait(false);
				if (Boolean(cleanupAnswer, "applied") != true)
				{
					context.Note("final /heal @a cleanup was not applied: " + cleanupAnswer.GetRawText());
				}
			}
			catch (Exception exception) when (exception is DriverException or OperationCanceledException)
			{
				context.Note("final /heal @a cleanup failed: " + exception.Message);
			}

			if (memberZoom is { } previousMemberZoom)
			{
				try
				{
					var memberCamera = await context.MemberRecipeAsync("nested-backpack", cleanup.Token,
						("mode", "zoom"), ("outer", "0"), ("inner", "0"), ("sibling", "0"), ("wanted", "0"),
						("zoom", previousMemberZoom.ToString("R", CultureInfo.InvariantCulture))).ConfigureAwait(false);
					context.Read("member-camera-zoom-restored", memberCamera);
					if (Boolean(memberCamera, "ok") != true)
					{
						context.Note("member camera zoom restore was not applied: " + Raw(memberCamera));
					}
				}
				catch (Exception exception) when (exception is DriverException or OperationCanceledException)
				{
					context.Note("member camera zoom restore failed: " + exception.Message);
				}
			}

			if (hostZoom is { } previousHostZoom)
			{
				try
				{
					var hostCamera = await context.RecipeAsync("nested-backpack", cleanup.Token,
						("mode", "zoom"), ("outer", "0"), ("inner", "0"), ("sibling", "0"), ("wanted", "0"),
						("zoom", previousHostZoom.ToString("R", CultureInfo.InvariantCulture))).ConfigureAwait(false);
					context.Read("host-camera-zoom-restored", hostCamera);
					if (Boolean(hostCamera, "ok") != true)
					{
						context.Note("host camera zoom restore was not applied: " + Raw(hostCamera));
					}
				}
				catch (Exception exception) when (exception is DriverException or OperationCanceledException)
				{
					context.Note("host camera zoom restore failed: " + exception.Message);
				}
			}
		}
	}

	private static JsonElement? LocalBody(JsonElement? reading) =>
		reading is { ValueKind: JsonValueKind.Object } state && state.TryGetProperty("localBody", out var body)
			? body
			: null;

	private static JsonElement? FindBody(JsonElement? reading, bool local)
	{
		if (reading is not { ValueKind: JsonValueKind.Object } state
			|| !state.TryGetProperty("bodies", out var bodies)
			|| bodies.ValueKind != JsonValueKind.Array)
		{
			return null;
		}

		foreach (var body in bodies.EnumerateArray())
		{
			if (Boolean(body, "local") == local)
			{
				return body;
			}
		}

		return null;
	}

	private static bool CleanBlood(JsonElement? body) => body is { ValueKind: JsonValueKind.Object }
		&& Number(body, "bleed") <= 0.01
		&& Number(body, "fur") <= 0.01
		&& Number(body, "overlay") <= 0.01
		&& Number(body, "particles") == 0
		&& Number(body, "rate") <= 0.01
		&& Number(body, "airEmitters") == 15
		&& Number(body, "waterEmitters") == 15;

	private static bool LimbRestored(JsonElement? reading) =>
		Boolean(reading, "dismembered") == false && Number(reading, "skinHealth") >= 99 && Number(reading, "bleedAmount") <= 1;

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	private static bool? Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
			? value.ValueKind == JsonValueKind.True
			: null;

	private static double Number(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.Number
			? value.GetDouble()
			: throw new AssertionException($"the reading has no number '{property}': {Raw(reading)}");

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
