using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Verifies the guest's device interaction, clamps, extraction and hoses through game inputs.</summary>
internal sealed class LabSurgeryChecks(CaseContext context, CancellationToken cancellationToken)
{
	internal async Task RunAsync()
	{
		var hostBefore = await context.RecipeAsync("lab-surgery", cancellationToken, ("mode", "read")).ConfigureAwait(false);
		var start = await ReadAsync("start").ConfigureAwait(false);
		Require(Flag(hostBefore, "ok") && !Flag(hostBefore, "escape") && Flag(start, "escape") && Flag(start, "cargo"),
			"the laboratory bodies could not be prepared for the guest operation", start);
		// The native coroutine waits five game seconds; heavily loaded clients
		// can take longer than ten wall seconds without losing the announcement.
		await WaitAsync(state => Flag(state, "announced"), "the native escape announcement did not appear", 25).ConfigureAwait(false);
		await ReadAsync("entrance").ConfigureAwait(false);
		await WaitAsync(state => Flag(state, "timer"), "the native entrance did not load the surgery room").ConfigureAwait(false);
		await ReadAsync("anesthesia").ConfigureAwait(false);
		await WaitAsync(state => Flag(state, "ready"), "the surgery device did not become usable").ConfigureAwait(false);

		var panels = await context.MemberRecipeAsync("close-wound-view", cancellationToken).ConfigureAwait(false);
		Require(Flag(panels, "ok") && !Flag(panels, "crafting"), "a native panel still blocks the guest's movement", panels);
		await KeyAsync("right", "down").ConfigureAwait(false);
		var approach = await WaitAsync(state => Number(state, "bodyX") >= Number(state, "deviceX") - 4
			&& Math.Abs(Number(state, "bodyY") - Number(state, "deviceY")) < 3,
			"the guest did not walk to the device").ConfigureAwait(false);
		await KeyAsync("right", "up").ConfigureAwait(false);
		context.Read("guest walked to the surgery device", approach);
		var opened = await OpenDeviceAsync().ConfigureAwait(false);
		context.Read("guest opened the surgery device", opened);
		// The native panel slides in after stage zero starts. Aim only once its
		// panel-local coordinates have a settled screen origin.
		await WaitAsync(state => Flag(state, "panelSettled"), "the surgery panel did not settle").ConfigureAwait(false);

		for (var index = 1; index <= 4; index++)
		{
			var view = await ReadAsync().ConfigureAwait(false);
			var target = Target(view, index);
			var grab = await GrabAsync(view, index, Number(target, "x"), Number(target, "y")).ConfigureAwait(false);
			await AimAsync(grab, Math.Sign(Number(target, "x")) * 380 - Number(grab, "offsetX"),
				(index <= 2 ? 248 : -365) - Number(grab, "offsetY")).ConfigureAwait(false);
			var loosened = await WaitAsync(state => Target(state, index) is { ValueKind: JsonValueKind.Object } control && !Flag(control, "active"),
				$"the guest's drag did not open clamp {index}").ConfigureAwait(false);
			await KeyAsync("attack", "up").ConfigureAwait(false);
			context.Read($"guest released clamp {index}", loosened);
		}

		var extraction = await WaitAsync(state => Number(state, "stage") == 1, "the four clamps did not unlock extraction").ConfigureAwait(false);
		var cargoY = Number(Target(extraction, 0), "y");
		var grip = await GrabAsync(extraction, 0, -516, cargoY - 170).ConfigureAwait(false);
		context.Read("guest gripped cargo at extraction edge", grip);
		// The native hand clamps at 524 after adding pain-related pointer shake.
		// Aim beyond the clamp to keep the hand pulling at the edge as pain increases.
		await AimAsync(grip, 600, cargoY - Number(grip, "offsetY")).ConfigureAwait(false);
		var removed = await WaitAsync(state => Number(state, "stage") == 2 && !Flag(state, "cargo"),
			"the pointer drag did not extract the cargo").ConfigureAwait(false);
		await KeyAsync("attack", "up").ConfigureAwait(false);
		context.Read("guest extracted cargo", removed);

		for (var index = 6; index <= 7; index++)
		{
			var view = await ReadAsync().ConfigureAwait(false);
			var sign = index == 6 ? 1 : -1;
			var grab = await GrabAsync(view, index, sign * 510, Number(Target(view, index), "y")).ConfigureAwait(false);
			await AimAsync(grab, sign * 555 - Number(grab, "offsetX"), -63 - Number(grab, "offsetY")).ConfigureAwait(false);
			var attached = await WaitAsync(state => Target(state, index) is { ValueKind: JsonValueKind.Object } control && !Flag(control, "active")
				|| Flag(state, "doorUnlocked"), $"the guest's drag did not attach hose {index - 5}").ConfigureAwait(false);
			await KeyAsync("attack", "up").ConfigureAwait(false);
			context.Read($"guest attached hose {index - 5}", attached);
		}

		var guest = await WaitAsync(state => Flag(state, "doorUnlocked") && Number(state, "stage") == -1,
			"the guest's surgery did not finish and unlock its door").ConfigureAwait(false);
		var host = await context.RecipeAsync("lab-surgery", cancellationToken, ("mode", "read")).ConfigureAwait(false);
		context.Read("guest after surgery", guest);
		context.Read("host after guest surgery", host);
		Require(!Flag(guest, "cargo") && Number(guest, "bodyId") == Number(start, "bodyId"),
			"the guest's original body did not finish surgery", guest);
		Require(Flag(host, "ok") && !Flag(host, "escape") && !Flag(host, "doorUnlocked") && Number(host, "bodyId") == Number(hostBefore, "bodyId"),
			"the guest's surgery changed the host's lab branch or body", host);
	}

	private async Task<JsonElement?> OpenDeviceAsync()
	{
		JsonElement? opened = null;
		for (var attempt = 0; attempt < 4; attempt++)
		{
			// Require the camera's screen target to settle and stay hovered across
			// samples. A transient hover can vanish before the next game's input frame.
			var x = double.NaN;
			var y = double.NaN;
			var aimed = await SampleAsync(state => Flag(state, "deviceHovered")
					&& Math.Abs(Number(state, "screenX") - x) < 1
					&& Math.Abs(Number(state, "screenY") - y) < 1, 6, async state =>
				{
					x = Number(state, "screenX");
					y = Number(state, "screenY");
					await PointAsync(x, y).ConfigureAwait(false);
				}).ConfigureAwait(false);
			Require(Flag(aimed, "deviceHovered") && Math.Abs(Number(aimed, "screenX") - x) < 1
				&& Math.Abs(Number(aimed, "screenY") - y) < 1, "the pointer missed the settled surgery device", aimed);
			await KeyAsync("iteminteract", "down").ConfigureAwait(false);
			opened = await SampleAsync(state => Number(state, "stage") == 0, 1).ConfigureAwait(false);
			await KeyAsync("iteminteract", "up").ConfigureAwait(false);
			if (Number(opened, "stage") == 0)
			{
				return opened;
			}
		}

		throw new AssertionException($"the interact binding did not open surgery: {opened}");
	}

	private async Task<JsonElement?> GrabAsync(JsonElement? view, int index, double x, double y)
	{
		await AimAsync(view, x, y).ConfigureAwait(false);
		// A staged edge can land between the input queries of two native consumers.
		// Reissue the click only when the native hand confirms it did not grab.
		JsonElement? reading = null;
		for (var attempt = 0; attempt < 4; attempt++)
		{
			// Cargo starts at x = 0 and must cross x = 980. A 500-unit grip
			// offset leaves room for the native hand to accelerate across the panel.
			await WaitAsync(state => Number(state, "hoveredIndex") == index && (index != 0 || Number(state, "handX") <= -500),
				$"the pointer missed surgery target {index}").ConfigureAwait(false);
			await KeyAsync("attack", "down").ConfigureAwait(false);
			reading = await SampleAsync(state => Number(state, "heldIndex") == index, 1).ConfigureAwait(false);
			if (Number(reading, "heldIndex") == index)
			{
				return reading;
			}

			await KeyAsync("attack", "up").ConfigureAwait(false);
		}

		throw new AssertionException($"the attack binding did not grab surgery target {index}: {reading}");
	}

	private Task<JsonElement?> AimAsync(JsonElement? view, double x, double y) => PointAsync(
		Number(view, "centerX") + x * Number(view, "scale"),
		Number(view, "centerY") + Math.Clamp(y, -524, 524) * Number(view, "scale"));

	private async Task<JsonElement?> PointAsync(double x, double y)
	{
		var answer = await context.MemberRecipeAsync("virtual-input", cancellationToken, ("mode", "move"),
			("x", x.ToString(CultureInfo.InvariantCulture)), ("y", y.ToString(CultureInfo.InvariantCulture)), ("button", "0")).ConfigureAwait(false);
		Require(Flag(answer, "ok"), "the pointer could not be staged", answer);
		return answer;
	}

	private async Task KeyAsync(string bind, string action)
	{
		var answer = await context.MemberRecipeAsync("stage-bind", cancellationToken, ("bind", bind), ("action", action)).ConfigureAwait(false);
		Require(Flag(answer, "ok"), $"could not stage {bind} {action}", answer);
	}

	private Task<JsonElement?> ReadAsync(string mode = "read") =>
		context.MemberRecipeAsync("lab-surgery", cancellationToken, ("mode", mode));

	private async Task<JsonElement?> WaitAsync(Func<JsonElement?, bool> ready, string failure, double seconds = 6)
	{
		var state = await SampleAsync(ready, seconds).ConfigureAwait(false);
		Require(ready(state), failure, state);
		return state;
	}

	private async Task<JsonElement?> SampleAsync(Func<JsonElement?, bool> ready, double seconds,
		Func<JsonElement?, Task>? onWaiting = null)
	{
		using var samples = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
		var watch = Stopwatch.StartNew();
		JsonElement? state;
		do
		{
			state = await ReadAsync().ConfigureAwait(false);
			Require(Flag(state, "ok"), "could not read the guest's surgery state", state);
			if (ready(state))
			{
				return state;
			}

			if (onWaiting is not null)
			{
				await onWaiting(state).ConfigureAwait(false);
			}
		}
		while (watch.Elapsed.TotalSeconds < seconds && await samples.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
		return state;
	}

	private static JsonElement Target(JsonElement? state, int index) => Property(state, "targets") is { ValueKind: JsonValueKind.Array } items
		? items.EnumerateArray().FirstOrDefault(item => Number(item, "index") == index)
		: default;

	private static bool Flag(JsonElement? state, string name) => Property(state, name).ValueKind == JsonValueKind.True;

	private static double Number(JsonElement? state, string name) => Property(state, name) is { ValueKind: JsonValueKind.Number } number
		? number.GetDouble() : double.NaN;

	private static JsonElement Property(JsonElement? state, string name) => state is { ValueKind: JsonValueKind.Object } value
		&& value.TryGetProperty(name, out var property) ? property : default;

	private static void Require(bool condition, string message, JsonElement? state)
	{
		if (!condition)
		{
			throw new AssertionException($"{message}: {state}");
		}
	}
}
