using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The group's living bodies reach the floor and the host uses the native Continue
/// button. The member's floor movement restriction clears in the new layer.
/// </summary>
internal sealed class LayerPanelCase : AcceptanceCase
{
	public override string Name => "layer-panel";

	public override CaseCost Cost => CaseCost.NewWorld;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);

		var host = await context.RecipeAsync("layer-panel-state", cancellationToken).ConfigureAwait(false);
		context.Read("host-panel", host);
		Require(Boolean(host, "ok") == true, "the host's panel could not be read: " + Raw(host));
		Require(Boolean(host, "panelActive") == false, "the panel was already open at the run's start: " + Raw(host));

		// The floor line is the game's own: the case checks the arithmetic the panel reports, so a
		// wrong halfHeight or a wrong offset is a visible reading rather than a silent pass.
		var halfHeight = Number(host, "halfHeight");
		var floorY = Number(host, "floorY");
		if (halfHeight is null || floorY is null)
		{
			throw new AssertionException("the panel did not report its floor line: " + Raw(host));
		}

		var expected = -halfHeight.Value + 3.1;
		Require(Math.Abs(floorY.Value - expected) <= 0.001, $"the floor line {floorY.Value} is not -halfHeight + 3.1 ({expected}).");

		var member = await context.MemberRecipeAsync("layer-panel-state", cancellationToken).ConfigureAwait(false);
		context.Read("member-panel", member);
		Require(Boolean(member, "ok") == true, "the member's panel could not be read: " + Raw(member));
		Require(Boolean(member, "choicesVisible") == false, "the member's own panel showed a choice: " + Raw(member));
		Require(Boolean(host, "allowMovement") == Boolean(member, "allowMovement"), "the two clients disagree on the run's floor movement setting.");
		Require(Boolean(host, "alive") == true && Boolean(member, "alive") == true, "the case requires both bodies alive.");

		await StageAsync(context, member: true, "movement-on", cancellationToken).ConfigureAwait(false);
		await StageAsync(context, member: true, "floor", cancellationToken).ConfigureAwait(false);
		var mobile = await WaitForAsync(context, member: true,
			state => AtFloor(state) && Boolean(state, "grounded") == true && Boolean(state, "forceWalk") == false,
			"the member could not stand at the floor with movement enabled", 6, cancellationToken).ConfigureAwait(false);
		context.Read("member at the floor with movement enabled", mobile);
		await JumpAsync(context, "the member could not jump at the floor with movement enabled", cancellationToken).ConfigureAwait(false);

		await StageAsync(context, member: true, "movement-off", cancellationToken).ConfigureAwait(false);
		await StageAsync(context, member: true, "floor", cancellationToken).ConfigureAwait(false);
		var restricted = await WaitForAsync(context, member: true,
			state => AtFloor(state) && Boolean(state, "forceWalk") == true && Boolean(state, "choicesVisible") == false,
			"the member's floor did not apply the native walk restriction", 6, cancellationToken).ConfigureAwait(false);
		context.Read("member at the floor with movement disabled", restricted);
		var livingHost = await context.RecipeAsync("layer-panel-state", cancellationToken).ConfigureAwait(false);
		Require(Boolean(livingHost, "alive") == true && Boolean(livingHost, "panelActive") == false,
			"the living host above the floor should still count towards the floor threshold: " + Raw(livingHost));

		await StageAsync(context, member: false, "floor", cancellationToken).ConfigureAwait(false);
		var hostAtFloor = await WaitForAsync(context, member: false, state => AtFloor(state) && Boolean(state, "panelActive") == true
			&& Boolean(Property(state, "next"), "hit") == true && Boolean(Property(state, "next"), "interactable") == true,
			"the host could not reach the native Continue button", 6, cancellationToken).ConfigureAwait(false);
		context.Read("host at the floor with reachable Continue button", hostAtFloor);
		await ClickContinueAsync(context, Property(hostAtFloor, "next"), cancellationToken).ConfigureAwait(false);

		var nextDepth = Number(host, "depth") + 1;
		await Task.WhenAll(
			WaitForAsync(context, member: false, NextLayer, "the host did not finish the next layer", 35, cancellationToken),
			WaitForAsync(context, member: true, NextLayer, "the member did not finish the next layer", 35, cancellationToken)).ConfigureAwait(false);
		await Task.WhenAll(
			context.Session.WaitUntilAsync(context.Session.HostUrl, Ready, TimeSpan.FromSeconds(35), cancellationToken),
			context.Session.WaitUntilAsync(context.Session.MemberUrl, Ready, TimeSpan.FromSeconds(35), cancellationToken)).ConfigureAwait(false);
		var hostNext = await context.RecipeAsync("layer-panel-state", cancellationToken).ConfigureAwait(false);
		var memberNext = await context.MemberRecipeAsync("layer-panel-state", cancellationToken).ConfigureAwait(false);
		context.Read("host entered the next layer", hostNext);
		context.Read("member entered the next layer", memberNext);
		Require(Number(hostNext, "depth") == nextDepth && Number(memberNext, "depth") == nextDepth
			&& Boolean(hostNext, "panelActive") == false && Boolean(memberNext, "panelActive") == false,
			"both clients should arrive in the next layer with the previous panel closed.");
		Require(Boolean(memberNext, "alive") == true && Number(memberNext, "bodyId") == Number(member, "bodyId")
			&& Boolean(memberNext, "forceWalk") == false && Boolean(memberNext, "allowMovement") == Boolean(host, "allowMovement"),
			"the member's original body carried the walk restriction or stale settings into the next layer.");
		await JumpAsync(context, "the member could not jump in the new layer", cancellationToken).ConfigureAwait(false);

		bool NextLayer(JsonElement? state) => Number(state, "depth") == nextDepth
			&& Boolean(state, "exists") == true && Boolean(state, "generating") == false;

		static bool Ready(JsonElement state) =>
			SessionDriver.StateTrue(state, "inWorld") && !SessionDriver.StateTrue(state, "gateWaiting");
	}

	private static bool AtFloor(JsonElement? state) => Number(state, "bodyY") < Number(state, "floorY");

	private static async Task StageAsync(CaseContext context, bool member, string action, CancellationToken cancellationToken)
	{
		var state = await (member
			? context.MemberRecipeAsync("layer-panel-stage", cancellationToken, ("action", action))
			: context.RecipeAsync("layer-panel-stage", cancellationToken, ("action", action))).ConfigureAwait(false);
		Require(Boolean(state, "ok") == true, $"the stage {action} failed: {Raw(state)}");
	}

	private static async Task JumpAsync(CaseContext context, string failure, CancellationToken cancellationToken)
	{
		await WaitForAsync(context, member: true, state => Boolean(state, "grounded") == true, "the member never landed", 6, cancellationToken).ConfigureAwait(false);
		for (var attempt = 0; attempt < 3; attempt++)
		{
			await context.MemberRecipeAsync("stage-bind", cancellationToken, ("bind", "jump"), ("action", "down")).ConfigureAwait(false);
			var jumped = await PollAsync(context, member: true, state => Number(state, "jumpVelocity") > 0.5, 1, cancellationToken).ConfigureAwait(false);
			await context.MemberRecipeAsync("stage-bind", cancellationToken, ("bind", "jump"), ("action", "up")).ConfigureAwait(false);
			if (Number(jumped, "jumpVelocity") > 0.5)
			{
				context.Read("member jumped with the native binding", jumped);
				return;
			}
		}

		throw new AssertionException(failure);
	}

	private static async Task ClickContinueAsync(CaseContext context, JsonElement button, CancellationToken cancellationToken)
	{
		var x = Number(button, "x")?.ToString(CultureInfo.InvariantCulture) ?? throw new AssertionException("the Continue button has no screen X");
		var y = Number(button, "y")?.ToString(CultureInfo.InvariantCulture) ?? throw new AssertionException("the Continue button has no screen Y");
		foreach (var mode in new[] { "move", "press", "release", "clear" })
		{
			var reading = await context.RecipeAsync("virtual-input", cancellationToken,
				("mode", mode), ("x", x), ("y", y), ("button", "0")).ConfigureAwait(false);
			Require(Boolean(reading, "ok") == true, $"could not stage native Continue input {mode}: {Raw(reading)}");
		}
	}

	private static async Task<JsonElement?> WaitForAsync(CaseContext context, bool member, Func<JsonElement?, bool> ready,
		string failure, double seconds, CancellationToken cancellationToken)
	{
		var state = await PollAsync(context, member, ready, seconds, cancellationToken).ConfigureAwait(false);
		Require(ready(state), failure + ": " + Raw(state));
		return state;
	}

	private static async Task<JsonElement?> PollAsync(CaseContext context, bool member, Func<JsonElement?, bool> ready,
		double seconds, CancellationToken cancellationToken)
	{
		using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
		var clock = Stopwatch.StartNew();
		JsonElement? state;
		do
		{
			state = await (member
				? context.MemberRecipeAsync("layer-panel-state", cancellationToken)
				: context.RecipeAsync("layer-panel-state", cancellationToken)).ConfigureAwait(false);
		}
		while (!ready(state) && clock.Elapsed.TotalSeconds < seconds && await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
		return state;
	}

	private static JsonElement Property(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element && element.TryGetProperty(property, out var value) ? value : default;

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	private static bool? Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
			? value.ValueKind == JsonValueKind.True
			: null;

	private static double? Number(JsonElement? reading, string property)
	{
		if (reading is not { ValueKind: JsonValueKind.Object } element || !element.TryGetProperty(property, out var value))
		{
			return null;
		}

		return value.ValueKind switch
		{
			JsonValueKind.Number => value.GetDouble(),
			JsonValueKind.String when double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) => parsed,
			_ => null,
		};
	}

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
