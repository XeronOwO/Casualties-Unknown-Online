using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The last-layer attack/use gate is open on each client after the unchipped
/// cutscene. The host starts the game's own unchipped preset, both clients
/// generate the final layer, the native <c>EndLabScript</c> clears the local
/// <c>PlayerCamera.blockItemUsage</c>, and a staged attack on each client must
/// move that client's own native attack state.
/// </summary>
internal sealed class LastLayerGateCase : AcceptanceCase
{
	public override string Name => "last-layer-gate";

	public override CaseCost Cost => CaseCost.InRun;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await LayerStaging.LeaveEndingLabAsync(context, cancellationToken).ConfigureAwait(false);
		await LateLayerSwitchesCase.EnsureUnchippedRunAsync(context, cancellationToken).ConfigureAwait(false);
		await UseCurrentMemberAsync(context, cancellationToken).ConfigureAwait(false);
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);

			var descent = await context.RecipeAsync("stage-layer-descent", cancellationToken, ("depth", "10")).ConfigureAwait(false);
			context.Read("descent", descent);
			Require(Boolean(descent, "ok") == true, "the host's final-layer descent did not start: " + Raw(descent));

			var host = await WaitForLayerAsync(context, cancellationToken).ConfigureAwait(false);
			var member = await WaitForLayerAsync(context, cancellationToken, member: true).ConfigureAwait(false);

			Require(Int(host, "layer") == 11, "the host did not generate the ending lab: " + Raw(host));
			Require(Int(member, "layer") == 11, "the member did not generate the ending lab: " + Raw(member));
			Require(Boolean(host, "unchipped") == true, "the host's last layer is not unchipped: " + Raw(host));
			Require(Boolean(member, "unchipped") == true, "the member's last layer is not unchipped: " + Raw(member));
			Require(Boolean(host, "endLab") == true, "the host has no EndLabScript instance: " + Raw(host));
			Require(Boolean(member, "endLab") == true, "the member has no EndLabScript instance: " + Raw(member));
			// This case can restart the world after the runner's panel cleanup. Close
			// any Online window that opened during entry before sending movement.
			context.Note(await context.Session.CloseOurPanelAsync(cancellationToken).ConfigureAwait(false));

			var walks = await Task.WhenAll(
				WalkIntoCutsceneAsync(context, member: false, cancellationToken),
				WalkIntoCutsceneAsync(context, member: true, cancellationToken)).ConfigureAwait(false);
			context.Read("host lab entrance before walking", walks[0].Before);
			context.Read("host lab entrance after walking", walks[0].After);
			context.Read("member lab entrance before walking", walks[1].Before);
			context.Read("member lab entrance after walking", walks[1].After);
			var dialogue = await WaitForLabDialogueRenderingAsync(context, cancellationToken).ConfigureAwait(false);
			context.Read("host lab dialogue before skip", dialogue[0]);
			context.Read("member lab dialogue before skip", dialogue[1]);
			AssertLabDialogue(dialogue[0], "host");
			AssertLabDialogue(dialogue[1], "member");
			// Keep the native lines on screen for a complete capture interval before
			// the next probe advances the scripted Talkers.
			await Task.Delay(TimeSpan.FromMilliseconds(1200), cancellationToken).ConfigureAwait(false);
			host = await WaitForGateOpenAsync(context, cancellationToken).ConfigureAwait(false);
			member = await WaitForGateOpenAsync(context, cancellationToken, member: true).ConfigureAwait(false);
			context.Read("host", host);
			context.Read("member", member);
			Require(Boolean(host, "blockItemUsage") == false, "the host's last-layer cutscene did not clear blockItemUsage: " + Raw(host));
			Require(Boolean(member, "blockItemUsage") == false, "the member's last-layer cutscene did not clear blockItemUsage: " + Raw(member));

			await Task.WhenAll(
				CloseAttackPanelsAsync(context, member: false, cancellationToken),
				CloseAttackPanelsAsync(context, member: true, cancellationToken)).ConfigureAwait(false);
			var before = await Task.WhenAll(
				WaitForAttackReadyAsync(context, member: false, cancellationToken),
				WaitForAttackReadyAsync(context, member: true, cancellationToken)).ConfigureAwait(false);
			var hostBefore = before[0];
			var memberBefore = before[1];
			Require(Boolean(hostBefore, "woundView") == false && Boolean(memberBefore, "woundView") == false,
				"a wound view still intercepts the attack: " + Raw(hostBefore) + "; " + Raw(memberBefore));
			context.Read("host-before-attack", hostBefore);
			context.Read("member-before-attack", memberBefore);

			// The in-process input patch cannot observe HandleAttacks when Mono inlines
			// it into HandleInput (144 HandleInput entries, 0 HandleAttacks entries, all
			// early-return conditions false). The probe stages the same native key and
			// calls the game's own method once, so the gate and body path are measured
			// instead of the inlined call site.
			var probeHost = await context.RecipeAsync("attack-probe", cancellationToken).ConfigureAwait(false);
			var probeMember = await context.MemberRecipeAsync("attack-probe", cancellationToken).ConfigureAwait(false);
			context.Read("host-attack-probe", probeHost);
			context.Read("member-attack-probe", probeMember);

			var hostAfter = await context.RecipeAsync("last-layer-read", cancellationToken).ConfigureAwait(false);
			var memberAfter = await context.MemberRecipeAsync("last-layer-read", cancellationToken).ConfigureAwait(false);
			context.Read("host-after-attack", hostAfter);
			context.Read("member-after-attack", memberAfter);

			Require(Boolean(probeHost, "ok") == true, "the host's native attack probe failed: " + Raw(probeHost));
			Require(Boolean(probeMember, "ok") == true, "the member's native attack probe failed: " + Raw(probeMember));
			Require(Boolean(hostAfter, "blockItemUsage") == false, "the host's attack gate closed before the attack: " + Raw(hostAfter));
			Require(Boolean(memberAfter, "blockItemUsage") == false, "the member's attack gate closed before the attack: " + Raw(memberAfter));
			Require(Double(probeHost, "after") > Double(probeHost, "before") + 0.01 || Math.Abs(Double(probeHost, "rotAfter")) > 0.1, "the host's native attack did not move: " + Raw(probeHost));
			Require(Double(probeMember, "after") > Double(probeMember, "before") + 0.01 || Math.Abs(Double(probeMember, "rotAfter")) > 0.1, "the member's native attack did not move: " + Raw(probeMember));
			await new LabSurgeryChecks(context, cancellationToken).RunAsync().ConfigureAwait(false);
		}
		finally
		{
			try
			{
				using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(3));
				await Task.WhenAll(
					context.RecipeAsync("virtual-input", cleanup.Token, ("mode", "uninstall"), ("x", "0"), ("y", "0"), ("button", "0")),
					context.MemberRecipeAsync("virtual-input", cleanup.Token, ("mode", "uninstall"), ("x", "0"), ("y", "0"), ("button", "0"))).ConfigureAwait(false);
			}
			catch (Exception exception)
			{
				context.Note("could not uninstall the virtual input: " + exception.Message);
			}

		}
	}

	private static async Task<JsonElement?> WaitForAttackReadyAsync(CaseContext context, bool member, CancellationToken cancellationToken)
	{
		// An open layer gate does not cancel the body's own attack cooldown.
		var limit = Stopwatch.StartNew();
		using var ticks = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
		JsonElement? state;
		do
		{
			state = await (member ? context.MemberRecipeAsync("last-layer-read", cancellationToken)
				: context.RecipeAsync("last-layer-read", cancellationToken)).ConfigureAwait(false);
			if (Boolean(state, "ok") == true && Double(state, "attackCooldown") <= 0)
			{
				return state;
			}
		}
		while (limit.Elapsed < TimeSpan.FromSeconds(100) && await ticks.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
		throw new AssertionException($"the {(member ? "member" : "host")} did not clear the native attack cooldown: {Raw(state)}");
	}

	private static async Task CloseAttackPanelsAsync(CaseContext context, bool member, CancellationToken cancellationToken)
	{
		var panels = await (member ? context.MemberRecipeAsync("close-wound-view", cancellationToken)
			: context.RecipeAsync("close-wound-view", cancellationToken)).ConfigureAwait(false);
		Require(Boolean(panels, "ok") == true && Boolean(panels, "woundView") == false
			&& Boolean(panels, "crafting") == false && Boolean(panels, "trade") == false,
			$"native attack panels did not close on the {(member ? "member" : "host")}: {Raw(panels)}");
	}

	internal static async Task<(JsonElement? Before, JsonElement? After)> WalkIntoCutsceneAsync(
		CaseContext context, bool member, CancellationToken cancellationToken)
	{
		// EndLabScript.ScientistCutscene starts the conversation when the local body walks past x = 17.
		const double entrance = 17;
		var side = member ? "member" : "host";
		Task<JsonElement?> ReadAsync(CancellationToken token) => member
			? context.MemberRecipeAsync("last-layer-read", token)
			: context.RecipeAsync("last-layer-read", token);
		Task<JsonElement?> StageAsync(string action, CancellationToken token) => member
			? context.MemberRecipeAsync("stage-bind", token, ("bind", "left"), ("action", action))
			: context.RecipeAsync("stage-bind", token, ("bind", "left"), ("action", action));
		var before = await ReadAsync(cancellationToken).ConfigureAwait(false);
		if (Boolean(before, "consoleActive") == true)
		{
			await (member ? context.MemberRecipeAsync("console-close", cancellationToken)
				: context.RecipeAsync("console-close", cancellationToken)).ConfigureAwait(false);
			before = await ReadAsync(cancellationToken).ConfigureAwait(false);
		}
		Require(Boolean(before, "ok") == true && Boolean(before, "consoleActive") == false
			&& Boolean(before, "forceNoMovement") == false && Double(before, "bodyX") >= entrance,
			$"the {side} did not begin outside the scientist's entrance: {Raw(before)}");
		var down = await StageAsync("down", cancellationToken).ConfigureAwait(false);
		Require(Boolean(down, "ok") == true && Boolean(down, "answered") == true,
			$"the {side} could not stage its walk key: {Raw(down)}");
		using var walk = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		// Three live clients can advance Unity physics much slower than wall time.
		// At the 20 s cutoff both bodies were still moving left at native speed
		// (about 12 units/s of game time), within four units of the entrance.
		walk.CancelAfter(TimeSpan.FromSeconds(30));
		using var sample = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
		var after = before;
		try
		{
			while (await sample.WaitForNextTickAsync(walk.Token).ConfigureAwait(false))
			{
				after = await ReadAsync(walk.Token).ConfigureAwait(false);
				if (Boolean(after, "ok") == true && Double(after, "bodyX") < entrance)
				{
					var up = await StageAsync("up", cancellationToken).ConfigureAwait(false);
					Require(Boolean(up, "ok") == true, $"the {side} could not release its walk key: {Raw(up)}");
					return (before, after);
				}
			}
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			var physics = await (member ? context.MemberRecipeAsync("lab-walk-state", cancellationToken)
				: context.RecipeAsync("lab-walk-state", cancellationToken)).ConfigureAwait(false);
			context.Read($"{side} native walk state", physics);
			var input = await (member ? context.MemberRecipeAsync("walk-truth", cancellationToken)
				: context.RecipeAsync("walk-truth", cancellationToken)).ConfigureAwait(false);
			throw new AssertionException($"the {side} did not walk past the scientist's entrance: {Raw(after)}, input {Raw(input)}");
		}
		throw new AssertionException($"the {side} never crossed the scientist's entrance: {Raw(after)}");
	}

	internal static async Task<JsonElement?> WaitForLayerAsync(CaseContext context, CancellationToken cancellationToken, bool member = false)
	{
		JsonElement? last = null;
		for (var attempt = 0; attempt < 120; attempt++)
		{
			last = member
				? await context.MemberRecipeAsync("last-layer-read", cancellationToken).ConfigureAwait(false)
				: await context.RecipeAsync("last-layer-read", cancellationToken).ConfigureAwait(false);
			if (Boolean(last, "ok") == true
				&& Int(last, "layer") == 11
				&& Boolean(last, "endLab") == true
				&& Boolean(last, "generating") == false)
			{
				return last;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		return last;
	}

	private static async Task<JsonElement?> WaitForGateOpenAsync(CaseContext context, CancellationToken cancellationToken, bool member = false)
	{
		JsonElement? last = null;
		for (var attempt = 0; attempt < 120; attempt++)
		{
			try
			{
				if (member)
				{
					await context.MemberRecipeAsync("cutscene-skip", cancellationToken).ConfigureAwait(false);
				}
				else
				{
					await context.RecipeAsync("cutscene-skip", cancellationToken).ConfigureAwait(false);
				}
			}
			catch (Exception exception)
			{
				context.Note("cutscene skip did not answer: " + exception.Message);
			}

			last = member
				? await context.MemberRecipeAsync("last-layer-read", cancellationToken).ConfigureAwait(false)
				: await context.RecipeAsync("last-layer-read", cancellationToken).ConfigureAwait(false);
			if (Boolean(last, "ok") == true
				&& Int(last, "layer") == 11
				&& Boolean(last, "blockItemUsage") == false
				&& Boolean(last, "forceNoMovement") == false)
			{
				return last;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken).ConfigureAwait(false);
		}

		return last;
	}

	private static async Task UseCurrentMemberAsync(CaseContext context, CancellationToken cancellationToken)
	{
		for (var attempt = 0; attempt < 40; attempt++)
		{
			var members = await context.Session.ReadMembersAsync(cancellationToken).ConfigureAwait(false);
			if (members.Length > 0)
			{
				context.UseMember(members[0]);
				return;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}
	}

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	internal static async Task<JsonElement?[]> WaitForLabDialogueRenderingAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var limit = Stopwatch.StartNew();
		JsonElement?[] readings = [null, null];
		using var ticks = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
		do
		{
			readings = await Task.WhenAll(
				context.RecipeAsync("lab-dialogue", cancellationToken, ("mode", "read")),
				context.MemberRecipeAsync("lab-dialogue", cancellationToken, ("mode", "read"))).ConfigureAwait(false);
			if (DialogueRenderingReady(readings[0]) && DialogueRenderingReady(readings[1]))
			{
				return readings;
			}
		}
		while (limit.Elapsed < TimeSpan.FromSeconds(5)
			&& await ticks.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));

		throw new AssertionException("the scientist and subject dialogue did not render on both clients: "
			+ Raw(readings[0]) + "; " + Raw(readings[1]));
	}

	private static bool DialogueRenderingReady(JsonElement? reading)
	{
		var scientist = Speaker(reading, "scientist");
		var subject = Speaker(reading, "self");
		return scientist.HasValue && subject.HasValue
			&& Boolean(scientist, "speaking") == true && Boolean(subject, "speaking") == true
			&& Boolean(scientist, "displayActive") == true && Boolean(subject, "displayActive") == true
			&& Text(scientist, "renderedLine").Length >= 10
			&& Text(subject, "renderedLine").Length > 0;
	}

	private static void AssertLabDialogue(JsonElement? reading, string side)
	{
		Require(Boolean(reading, "ok") == true, $"the {side} lab dialogue probe failed: {Raw(reading)}");
		var scientist = Speaker(reading, "scientist");
		var subject = Speaker(reading, "self");
		Require(scientist.HasValue, $"the {side} researcher Talker was not identified: {Raw(reading)}");
		Require(subject.HasValue, $"the {side} local subject Talker was not identified: {Raw(reading)}");
		var scientistLine = Text(scientist, "line");
		var subjectLine = Text(subject, "line");
		Require(Boolean(scientist, "speaking") == true && !string.IsNullOrWhiteSpace(scientistLine),
			$"the {side} researcher has no active line: {Raw(scientist)}");
		Require(Boolean(subject, "speaking") == true && !string.IsNullOrWhiteSpace(subjectLine),
			$"the {side} subject has no active line: {Raw(subject)}");
		Require(Boolean(scientist, "displayActive") == true && !string.IsNullOrWhiteSpace(Text(scientist, "renderedLine")),
			$"the {side} researcher line is not being rendered: {Raw(scientist)}");
		Require(Boolean(subject, "displayActive") == true && !string.IsNullOrWhiteSpace(Text(subject, "renderedLine")),
			$"the {side} subject line is not being rendered: {Raw(subject)}");
		Require(!string.Equals(scientistLine, subjectLine, StringComparison.Ordinal),
			$"the {side} subject is presenting the researcher's line: {Raw(reading)}");
	}

	private static JsonElement? Speaker(JsonElement? reading, string role)
	{
		if (reading is not { ValueKind: JsonValueKind.Object } element
			|| !element.TryGetProperty("speakers", out var speakers)
			|| speakers.ValueKind != JsonValueKind.Array)
		{
			return null;
		}

		foreach (var speaker in speakers.EnumerateArray())
		{
			if (speaker.ValueKind == JsonValueKind.Object
				&& speaker.TryGetProperty("role", out var value)
				&& string.Equals(value.GetString(), role, StringComparison.Ordinal))
			{
				return speaker;
			}
		}

		return null;
	}

	private static string Text(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.String
			? value.GetString() ?? string.Empty
			: string.Empty;

	private static bool? Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
			? value.ValueKind == JsonValueKind.True
			: null;

	private static int? Int(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.TryGetInt32(out var number)
			? number
			: null;

	private static double Double(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.TryGetDouble(out var number)
			? number
			: 0;

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
