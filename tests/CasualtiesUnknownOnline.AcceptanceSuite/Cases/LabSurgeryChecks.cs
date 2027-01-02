using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Verifies the guest's device interaction, clamps, extraction and hoses through game inputs.</summary>
internal sealed class LabSurgeryChecks(CaseContext context, CancellationToken cancellationToken)
{
	internal async Task RunAsync()
	{
		var supply = await Task.WhenAll(context.RecipeAsync("lab-surgery", cancellationToken, ("mode", "supplies")),
			context.MemberRecipeAsync("lab-surgery", cancellationToken, ("mode", "supplies"))).ConfigureAwait(false);
		foreach (var side in supply)
		{
			Require(Flag(side, "stacked") && Number(side, "doses") == 2 && Number(side, "locked") == 2 && Number(side, "exposed") == 1,
				"expected two doses at the surgery point with a single pickup target", side);
		}
		context.Read("host surgery supplies", supply[0]);
		context.Read("guest surgery supplies", supply[1]);
		var hostBefore = await context.RecipeAsync("lab-surgery", cancellationToken, ("mode", "read")).ConfigureAwait(false);
		var start = await new LabEscapeChecks(context, cancellationToken).StartAndCheckAsync().ConfigureAwait(false);
		Require(Flag(hostBefore, "ok") && !Flag(hostBefore, "escape") && Flag(start, "escape") && Flag(start, "cargo"),
			"the guest's native researcher hit did not prepare the laboratory operation", start);
		// Native EscapeCoroutine waits five game seconds. One boxed run advanced
		// only 3.16 game seconds in 25 wall seconds. Still require the actual text.
		var announcement = await SampleAsync(state => Flag(state, "announced") || Flag(state, "brainDying"),
			85, sampleIntervalMs: 850).ConfigureAwait(false);
		Require(Flag(announcement, "announced"), "the native escape announcement did not appear", announcement);
		context.Read("guest escape announcement", announcement);
		var entrance = await ReadAsync("entrance").ConfigureAwait(false);
		context.Read("guest surgery entrance", entrance);
		// The game waits for GlobalDark to finish before moving the body into the surgery room.
		var room = await WaitAsync(state => Flag(state, "timer") || Flag(state, "brainDying"),
			"the native entrance did not load the surgery room", seconds: 35).ConfigureAwait(false);
		Require(Flag(room, "timer"), "the patient died during the entrance transition", room);
		context.Read("guest surgery room", room);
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
			var sign = Math.Sign(Number(target, "x"));
			var y = index <= 2 ? 248 : -365;
			var offsetX = Number(grab, "offsetX");
			var offsetY = Number(grab, "offsetY");
			// The game pins X at the edge until the held clamp crosses the slot's
			// Y band. Pain moves the native hand away from the staged pointer; use
			// the actual held position to steer it, without changing native state.
			var pointerY = y - offsetY;
			var lastAim = Number(grab, "unityTime");
			var pushing = false;
			await AimAsync(grab, sign * 455 - offsetX, pointerY).ConfigureAwait(false);
			var loosened = await SampleAsync(state => ClampOpen(state, index), 10, async state =>
			{
				Require(Number(state, "heldIndex") == index, $"the guest lost its grip on clamp {index}", state);
				var clock = Number(state, "unityTime");
				if (clock - lastAim < 0.35)
				{
					return;
				}

				var error = y - Number(Target(state, index), "y");
				var aligned = Math.Abs(error) < 12;
				if (aligned && pushing)
				{
					return;
				}

				pushing |= aligned;
				pointerY = Math.Clamp(pointerY + Math.Clamp(error * 0.7, -24, 24), y - offsetY - 64, y - offsetY + 64);
				await AimAsync(state, sign * (pushing ? 310 : 455) - offsetX, pointerY).ConfigureAwait(false);
				lastAim = clock;
			}).ConfigureAwait(false);
			Require(ClampOpen(loosened, index), $"the guest's drag did not open clamp {index}", loosened);
			await KeyAsync("attack", "up").ConfigureAwait(false);
			context.Read($"guest released clamp {index}", loosened);
		}

		var extraction = await WaitAsync(state => Number(state, "stage") == 1, "the four clamps did not unlock extraction").ConfigureAwait(false);
		var cargoY = Number(Target(extraction, 0), "y");
		var grip = await GrabAsync(extraction, 0, -516, cargoY - 170).ConfigureAwait(false);
		context.Read("guest gripped cargo at extraction edge", grip);
		// A measured 600-unit move left the cargo at x=955; 700 reached only x=986 against the x=980 boundary.
		// Keep more room beyond the native hand clamp so pain-related offset cannot strand the cargo at the edge.
		await AimAsync(grip, 800, cargoY - Number(grip, "offsetY")).ConfigureAwait(false);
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

		// Once both hoses are attached, native healing still has to advance from
		// zero to >99 at 75 per game second. A slow run advanced only 0.8 s in 6 s.
		var guest = await WaitAsync(state => Flag(state, "doorUnlocked") && Number(state, "stage") == -1,
			"the guest's surgery did not finish and unlock its door", seconds: 24).ConfigureAwait(false);
		var host = await context.RecipeAsync("lab-surgery", cancellationToken, ("mode", "read")).ConfigureAwait(false);
		context.Read("guest after surgery", guest);
		context.Read("host after guest surgery", host);
		Require(!Flag(guest, "cargo") && Number(guest, "bodyId") == Number(start, "bodyId"),
			"the guest's original body did not finish surgery", guest);
		Require(Flag(host, "ok") && Flag(host, "escape"), "the guest's shot did not start the host's escape", host);
		Require(!Flag(host, "doorUnlocked") && !Flag(host, "timer") && Flag(host, "cargo") == Flag(hostBefore, "cargo")
			&& Number(host, "bodyId") == Number(hostBefore, "bodyId"),
			"the guest's surgery changed the host's body, cargo, timer or surgery door", host);
	}

	private async Task<JsonElement?> OpenDeviceAsync()
	{
		JsonElement? opened = null;
		// Native hover and native pickup use different ray priorities. A hand
		// or item can intercept pickup even while the device is highlighted.
		(double X, double Y)[] offsets = [(0, 0), (0, 12), (12, 0), (-12, 0)];
		for (var attempt = 0; attempt < offsets.Length; attempt++)
		{
			var offset = offsets[attempt];
			var before = await ReadAsync().ConfigureAwait(false);
			await PointAsync(Number(before, "screenX") + offset.X, Number(before, "screenY") + offset.Y).ConfigureAwait(false);
			var aimed = await SampleAsync(state => Number(state, "frame") > Number(before, "frame")
				&& CanUseDevice(state), 2).ConfigureAwait(false);
			context.Read($"device input attempt {attempt + 1}", aimed);
			if (!CanUseDevice(aimed))
			{
				opened = aimed;
				continue;
			}

			await KeyAsync("iteminteract", "down").ConfigureAwait(false);
			try
			{
				opened = await SampleAsync(state => Number(state, "stage") == 0, 4).ConfigureAwait(false);
			}
			finally
			{
				await KeyAsync("iteminteract", "up").ConfigureAwait(false);
			}
			if (Number(opened, "stage") == 0)
			{
				return opened;
			}
		}

		throw new AssertionException($"the interact binding did not open surgery: {opened}");
	}

	private static bool CanUseDevice(JsonElement? state) => Flag(state, "deviceHovered") && Flag(state, "deviceUsable")
		&& Flag(state, "conscious") && Flag(state, "allowUseItem") && !Flag(state, "paused")
		&& !Flag(state, "pickupBlocksDevice") && (Number(state, "uiHits") == 0 || Flag(state, "radialOpen"));

	private async Task<JsonElement?> GrabAsync(JsonElement? view, int index, double x, double y)
	{
		await AimAsync(view, x, y).ConfigureAwait(false);
		// The native hand has momentum. Correcting the full error on every sample
		// can drive it past the control in alternating directions on slow frames.
		// Let it settle in game time and compensate only for residual drift.
		var lastAim = Number(view, "unityTime");
		JsonElement? reading = null;
		for (var attempt = 0; attempt < 4; attempt++)
		{
			// Retain the requested grip, especially the left edge of the cargo.
			// Pulling towards its centre would leave too little extraction travel.
			bool Ready(JsonElement? state) => Number(state, "hoveredIndex") == index
				&& (index != 0 || Number(state, "handX") <= -470);

			reading = await SampleAsync(Ready, 10, async state =>
			{
				var clock = Number(state, "unityTime");
				if (clock - lastAim < 1.25)
				{
					return;
				}

				var aimY = index >= 6 ? Number(Target(state, index), "y") : y;
				var errorX = x - Number(state, "handX");
				var errorY = aimY - Number(state, "handY");
				await AimAsync(state, x + Math.Clamp(errorX * 0.25, -24, 24),
					aimY + Math.Clamp(errorY * 0.25, -24, 24)).ConfigureAwait(false);
				lastAim = clock;
			}).ConfigureAwait(false);
			Require(Ready(reading), $"the pointer missed surgery target {index}", reading);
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
		Func<JsonElement?, Task>? onWaiting = null, int sampleIntervalMs = 100)
	{
		using var samples = new PeriodicTimer(TimeSpan.FromMilliseconds(sampleIntervalMs));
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

	private static bool ClampOpen(JsonElement? state, int index) =>
		Target(state, index) is { ValueKind: JsonValueKind.Object } control && !Flag(control, "active");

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
