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
		var originalShare = Number(host, "requiredShare") ?? throw new AssertionException("missing host floor share: " + Raw(host));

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
		Require(Boolean(host, "allowMovement") is { } movement && movement == Boolean(member, "allowMovement"),
			"the two clients disagree on the run's floor movement setting.");
		Require(Boolean(host, "alive") == true && Boolean(member, "alive") == true, "the case requires both bodies alive.");

		try
		{
			try
			{
				await CheckArrivalsAsync(context, host, member, cancellationToken).ConfigureAwait(false);
			}
			finally
			{
				using var restore = new CancellationTokenSource(TimeSpan.FromSeconds(12));
				await SetShareAsync(context, originalShare, restore.Token).ConfigureAwait(false);
				await SetMovementAsync(context, Boolean(host, "allowMovement") == true, restore.Token).ConfigureAwait(false);
			}

			var hostAtFloor = await WaitForStableButtonAsync(context, cancellationToken).ConfigureAwait(false);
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
				&& Boolean(hostNext, "panelActive") == (originalShare == 0) && Boolean(memberNext, "panelActive") == false
				&& Boolean(hostNext, "forceWalk") == false && Boolean(hostNext, "allowMovement") == Boolean(host, "allowMovement"),
				"the host's panel and movement in the new layer must follow the original settings.");
			Require(Boolean(memberNext, "alive") == true && Number(memberNext, "bodyId") == Number(member, "bodyId")
				&& Boolean(memberNext, "forceWalk") == false && Boolean(memberNext, "allowMovement") == Boolean(host, "allowMovement"),
				"the member's original body carried the walk restriction or stale settings into the next layer.");
			await JumpAsync(context, "the member could not jump in the new layer", cancellationToken).ConfigureAwait(false);

			bool NextLayer(JsonElement? state) => Number(state, "depth") == nextDepth
				&& Boolean(state, "exists") == true && Boolean(state, "generating") == false;
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
			await Task.WhenAll(RestoreFloorFixtureAsync(context, false, host, cleanup.Token),
				RestoreFloorFixtureAsync(context, true, member, cleanup.Token)).ConfigureAwait(false);
		}

		static bool Ready(JsonElement state) =>
			SessionDriver.StateTrue(state, "inWorld") && !SessionDriver.StateTrue(state, "gateWaiting");
	}

	private static bool AtFloor(JsonElement? state) => Number(state, "bodyY") < Number(state, "floorY");

	private static async Task CheckArrivalsAsync(CaseContext context, JsonElement? host, JsonElement? member, CancellationToken cancellationToken)
	{
		await SetMovementAsync(context, true, cancellationToken).ConfigureAwait(false);
		await SetShareAsync(context, 0.5, cancellationToken).ConfigureAwait(false);
		await ExpectHostAsync(false, false, false, "neither player has arrived").ConfigureAwait(false);
		await StageAsync(context, member: false, "floor", cancellationToken).ConfigureAwait(false);
		await ExpectHostAsync(true, true, false, "host first with half required").ConfigureAwait(false);
		await SetShareAsync(context, 1, cancellationToken).ConfigureAwait(false);
		await ExpectHostAsync(true, false, false, "host first with everyone required").ConfigureAwait(false);
		await StageAsync(context, member: true, "floor", cancellationToken).ConfigureAwait(false);
		var mobile = await WaitForAsync(context, member: true,
			state => AtFloor(state) && Boolean(state, "grounded") == true && Boolean(state, "forceWalk") == false
				&& Boolean(state, "allowMovement") == true && Boolean(state, "choicesVisible") == false,
			"the member could not stand at the floor with movement enabled", 6, cancellationToken).ConfigureAwait(false);
		context.Read("late member at the floor with movement enabled", mobile);
		await ExpectHostAsync(true, true, false, "both players ready with movement enabled", memberAtFloor: true).ConfigureAwait(false);
		await JumpAsync(context, "the member could not jump at the floor with movement enabled", cancellationToken).ConfigureAwait(false);

		// Both native arrival triggers need an upward crossing before the return trip.
		await PlaceAtOriginalPositionAsync(context, true, member, cancellationToken).ConfigureAwait(false);
		await ExpectHostAsync(true, false, false, "member left the floor").ConfigureAwait(false);
		await PlaceAtOriginalPositionAsync(context, false, host, cancellationToken).ConfigureAwait(false);
		await ExpectHostAsync(false, false, false, "both players above the floor").ConfigureAwait(false);

		await SetMovementAsync(context, false, cancellationToken).ConfigureAwait(false);
		await StageAsync(context, member: true, "floor", cancellationToken).ConfigureAwait(false);
		var restricted = await WaitForAsync(context, member: true,
			state => AtFloor(state) && Boolean(state, "forceWalk") == true && Boolean(state, "choicesVisible") == false,
			"the member's floor did not apply the native walk restriction", 6, cancellationToken).ConfigureAwait(false);
		context.Read("member first with movement disabled", restricted);
		await ExpectHostAsync(false, false, false, "member first with everyone required", memberAtFloor: true).ConfigureAwait(false);
		await SetShareAsync(context, 0.5, cancellationToken).ConfigureAwait(false);
		await ExpectHostAsync(false, true, false, "member first with half required", memberAtFloor: true).ConfigureAwait(false);
		await StageAsync(context, member: false, "floor", cancellationToken).ConfigureAwait(false);
		await ExpectHostAsync(true, true, true, "late host with an already open panel", memberAtFloor: true).ConfigureAwait(false);
		await SetShareAsync(context, 1, cancellationToken).ConfigureAwait(false);
		await PlaceAtOriginalPositionAsync(context, false, host, cancellationToken).ConfigureAwait(false);
		await ExpectHostAsync(false, false, true, "host left the floor and retained native forced walking", memberAtFloor: true).ConfigureAwait(false);
		await StageAsync(context, member: false, "floor", cancellationToken).ConfigureAwait(false);
		await ExpectHostAsync(true, true, true, "host returned to the floor", memberAtFloor: true).ConfigureAwait(false);

		async Task ExpectHostAsync(bool atFloor, bool visible, bool walk, string description, bool memberAtFloor = false)
		{
			var reading = await WaitForAsync(context, member: false,
				state => Number(state, "remoteY") is { } y && (y < Number(state, "floorY")) == memberAtFloor
					&& Boolean(state, "alive") == true && AtFloor(state) == atFloor && Boolean(state, "panelActive") == visible
					&& Boolean(state, "forceWalk") == walk, description, 8, cancellationToken).ConfigureAwait(false);
			context.Read(description, reading);
		}
	}

	private static async Task SetShareAsync(CaseContext context, double share, CancellationToken token)
	{
		var line = "/gamerule layer_complete_living_share " + share.ToString("R", CultureInfo.InvariantCulture);
		var answer = await context.RecipeAsync("console-run", token, ("line", line)).ConfigureAwait(false);
		Require(Boolean(answer, "accepted") == true, "the host refused " + line + ": " + Raw(answer));
		await WaitForAsync(context, member: false, state => Number(state, "requiredShare") == share,
			"the host did not apply " + line, 6, token).ConfigureAwait(false);
	}

	private static Task SetMovementAsync(CaseContext context, bool enabled, CancellationToken token)
	{
		var action = enabled ? "movement-on" : "movement-off";
		return Task.WhenAll(StageAsync(context, false, action, token), StageAsync(context, true, action, token));
	}

	private static async Task<JsonElement?> WaitForStableButtonAsync(CaseContext context, CancellationToken cancellationToken)
	{
		(double Frame, double X, double Y)? previous = null;
		var stable = false;
		var result = await PollAsync(context, member: false, state =>
		{
			var button = Property(state, "next");
			if (!AtFloor(state) || Boolean(state, "panelActive") != true || Boolean(button, "hit") != true
				|| Boolean(button, "interactable") != true || Number(state, "frame") is not { } frame
				|| Number(button, "x") is not { } x || Number(button, "y") is not { } y)
			{
				previous = null;
				return false;
			}

			stable = previous is { } last && frame > last.Frame && Math.Abs(x - last.X) < 1 && Math.Abs(y - last.Y) < 1;
			previous = (frame, x, y);
			return stable;
		}, 16, cancellationToken).ConfigureAwait(false);
		Require(stable, "the native Continue button did not settle at a reachable position: " + Raw(result));
		return result;
	}

	private static async Task RestoreFloorFixtureAsync(CaseContext context, bool member, JsonElement? original, CancellationToken cancellationToken)
	{
		try
		{
			var current = await (member ? context.MemberRecipeAsync("layer-panel-state", cancellationToken)
				: context.RecipeAsync("layer-panel-state", cancellationToken)).ConfigureAwait(false);
			if (Boolean(current, "ok") != true || Boolean(current, "generating") != false || Boolean(current, "regenerating") != false
				|| Number(current, "bodyId") != Number(original, "bodyId") || Number(current, "depth") != Number(original, "depth"))
			{
				return; // The native transition owns the new body and its settings.
			}

			await StageAsync(context, member, Boolean(original, "allowMovement") == true ? "movement-on" : "movement-off", cancellationToken).ConfigureAwait(false);
			if (AtFloor(current))
			{
				await PlaceAtOriginalPositionAsync(context, member, original, cancellationToken).ConfigureAwait(false);
				context.Note($"restored {(member ? "member" : "host")} to the pre-fixture position in the same layer");
			}
			if (Boolean(original, "forceWalk") == false && Boolean(current, "forceWalk") == true)
			{
				await StageAsync(context, member, "restore-unrestricted", cancellationToken).ConfigureAwait(false);
			}
		}
		catch (Exception exception) when (exception is DriverException or AssertionException or OperationCanceledException)
		{
			context.Note($"could not undo the {(member ? "member" : "host")}'s floor fixture: {exception.Message}");
		}
	}

	private static async Task PlaceAtOriginalPositionAsync(CaseContext context, bool member, JsonElement? original, CancellationToken cancellationToken)
	{
		var x = Number(original, "bodyX")?.ToString(CultureInfo.InvariantCulture) ?? throw new AssertionException("missing body X");
		var y = Number(original, "bodyY")?.ToString(CultureInfo.InvariantCulture) ?? throw new AssertionException("missing body Y");
		var restored = await (member ? context.MemberRecipeAsync("body-place", cancellationToken, ("x", x), ("y", y))
			: context.RecipeAsync("body-place", cancellationToken, ("x", x), ("y", y))).ConfigureAwait(false);
		Require(Boolean(restored, "ok") == true, "failed to restore the staged floor position: " + Raw(restored));
	}

	private static async Task StageAsync(CaseContext context, bool member, string action, CancellationToken cancellationToken)
	{
		var state = await (member
			? context.MemberRecipeAsync("layer-panel-stage", cancellationToken, ("action", action))
			: context.RecipeAsync("layer-panel-stage", cancellationToken, ("action", action))).ConfigureAwait(false);
		Require(Boolean(state, "ok") == true, $"the stage {action} failed: {Raw(state)}");
	}

	private static async Task JumpAsync(CaseContext context, string failure, CancellationToken cancellationToken)
	{
		JsonElement? last = null;
		for (var attempt = 0; attempt < 3; attempt++)
		{
			await WaitForAsync(context, member: true,
				state => Boolean(state, "grounded") == true && Boolean(state, "standing") == true
					&& Boolean(state, "movingAllowed") == true && Boolean(state, "forceWalk") == false && Number(state, "jumpCooldown") <= 0,
				"the member did not become ready for a native jump", 8, cancellationToken).ConfigureAwait(false);
			var down = await context.MemberRecipeAsync("stage-bind", cancellationToken, ("bind", "jump"), ("action", "down")).ConfigureAwait(false);
			Require(Boolean(down, "ok") == true && Boolean(down, "answered") == true, "the jump binding was not staged: " + Raw(down));
			try
			{
				last = await PollAsync(context, member: true, state => Number(state, "jumpVelocity") > 0.5, 2, cancellationToken).ConfigureAwait(false);
				if (Number(last, "jumpVelocity") > 0.5)
				{
					context.Read("member jumped with the native binding", last);
					return;
				}
			}
			finally
			{
				using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(4));
				await context.MemberRecipeAsync("stage-bind", cleanup.Token, ("bind", "jump"), ("action", "up")).ConfigureAwait(false);
			}
		}

		throw new AssertionException(failure + ": " + Raw(last));
	}

	private static async Task ClickContinueAsync(CaseContext context, JsonElement button, CancellationToken cancellationToken)
	{
		var x = Number(button, "x")?.ToString(CultureInfo.InvariantCulture) ?? throw new AssertionException("the Continue button has no screen X");
		var y = Number(button, "y")?.ToString(CultureInfo.InvariantCulture) ?? throw new AssertionException("the Continue button has no screen Y");
		try
		{
			using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
			var clock = Stopwatch.StartNew();
			var aimed = false;
			JsonElement? before;
			await InputAsync("move", cancellationToken).ConfigureAwait(false);
			do
			{
				before = await context.RecipeAsync("layer-panel-state", cancellationToken).ConfigureAwait(false);
				var current = Property(before, "next");
				if (Boolean(current, "interactable") == true && Boolean(current, "pointerHit") == true)
				{
					aimed = true;
					break;
				}
				if (Boolean(current, "hit") == true && Number(current, "x") is { } nextX && Number(current, "y") is { } nextY)
				{
					x = nextX.ToString(CultureInfo.InvariantCulture);
					y = nextY.ToString(CultureInfo.InvariantCulture);
					await InputAsync("move", cancellationToken).ConfigureAwait(false);
				}
			}
			while (clock.Elapsed.TotalSeconds < 8 && await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
			Require(aimed, "the pointer did not reach native Continue: " + Raw(before));
			await InputAsync("press", cancellationToken).ConfigureAwait(false);
			var pressed = await context.RecipeAsync("layer-panel-state", cancellationToken).ConfigureAwait(false);
			await WaitForAsync(context, member: false, state => Number(state, "frame") > Number(pressed, "frame") + 1,
				"the native UI did not advance through the press frame", 8, cancellationToken).ConfigureAwait(false);
			await InputAsync("release", cancellationToken).ConfigureAwait(false);
			var released = await context.RecipeAsync("layer-panel-state", cancellationToken).ConfigureAwait(false);
			await WaitForAsync(context, member: false, state => Number(state, "frame") > Number(released, "frame") + 1,
				"the native UI did not advance through the release frame", 8, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(6));
			try
			{
				await InputAsync("uninstall", cleanup.Token).ConfigureAwait(false);
			}
			catch (Exception exception) when (exception is DriverException or AssertionException or OperationCanceledException)
			{
				context.Note("could not retire the native Continue input: " + exception.Message);
			}
		}

		async Task InputAsync(string mode, CancellationToken token)
		{
			var reading = await context.RecipeAsync("virtual-input", token,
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
