using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Checks the researcher's native hit, replicated escape, alarms, soundtrack, focus and jump response.</summary>
internal sealed class LabEscapeChecks(CaseContext context, CancellationToken cancellationToken)
{
	internal async Task<JsonElement?> StartAndCheckAsync()
	{
		var baseline = await ReadPairAsync().ConfigureAwait(false);
		Require(Flag(baseline.Host, "ok") && Flag(baseline.Member, "ok")
			&& !Flag(baseline.Host, "escape") && !Flag(baseline.Member, "escape")
			&& !Flag(baseline.Host, "cargo") && !Flag(baseline.Member, "cargo"),
			"both clients must be ready without cargo before the researcher hit: " + Raw(baseline.Host) + "; " + Raw(baseline.Member));
		context.Read("host health before researcher hit", baseline.Host);
		context.Read("guest health before researcher hit", baseline.Member);

		var hit = await context.MemberRecipeAsync("lab-escape-state", cancellationToken, ("mode", "fire")).ConfigureAwait(false);
		context.Read("guest native shot at researcher", hit);
		Require(Flag(hit, "ok") && Flag(hit, "fired") && Text(hit, "target") == "Scientist",
			"the guest's native shot did not hit the researcher: " + Raw(hit));
		Require(HealthReadingsUnchanged(Property(hit, "healthBeforeFire"), Property(hit, "health")),
			"the native researcher hit changed the guest's health inside the same game-thread call: before="
			+ Raw(Property(hit, "healthBeforeFire")) + "; after=" + Health(hit));

		var started = await WaitForPairAsync(pair => Escaping(pair.Host) && Escaping(pair.Member)
			&& Flag(pair.Host, "scientistShot") && Flag(pair.Member, "scientistShot"),
			"the native researcher hit did not start the same escape sequence on both clients", 20).ConfigureAwait(false);
		context.Read("host after researcher hit", started.Host);
		context.Read("guest after researcher hit", started.Member);
		Require(HealthUnchanged(baseline.Host, started.Host),
			"the native researcher hit changed the host's health: before=" + Health(baseline.Host) + "; after=" + Health(started.Host));

		var black = await WaitForPairAsync(pair => Number(pair.Host, "escapeClock") >= 2.05
			&& Number(pair.Member, "escapeClock") >= 2.05
			&& Number(Property(pair.Host, "lights"), "black") > 0
			&& Number(Property(pair.Member, "lights"), "black") > 0,
			"both clients did not enter the native dark-alarm phase", 40).ConfigureAwait(false);
		context.Read("host dark alarm, music and focus", black.Host);
		context.Read("guest dark alarm, music and focus", black.Member);
		Require(Number(black.Host, "focusedLevel") >= 99 && Number(black.Member, "focusedLevel") >= 99,
			"escape focus did not reach both local bodies: " + Raw(black.Host) + "; " + Raw(black.Member));
		Require(MusicPlaying(black.Host) && MusicPlaying(black.Member),
			"escape music lacked a nonzero mixed source on one or both clients: " + Raw(Property(black.Host, "music")) + "; " + Raw(Property(black.Member, "music")));
		Require(Flag(black.Host, "storyEscaping") && Flag(black.Member, "storyEscaping"),
			"the host and guest did not report one replicated escape decision: " + Raw(black.Host) + "; " + Raw(black.Member));

		await CheckJumpAsync(ownerIsMember: false).ConfigureAwait(false);
		await CheckJumpAsync(ownerIsMember: true).ConfigureAwait(false);

		var surgeryPreparation = await context.MemberRecipeAsync("lab-escape-state", cancellationToken, ("mode", "prepare-surgery")).ConfigureAwait(false);
		context.Read("guest prepared cargo after escape and jump checks", surgeryPreparation);
		Require(Flag(surgeryPreparation, "ok") && Flag(surgeryPreparation, "prepared")
			&& Flag(surgeryPreparation, "cargo") && Flag(surgeryPreparation, "escape"),
			"the guest did not prepare cargo for the later surgery check: " + Raw(surgeryPreparation));
		await CheckRedAlarmAsync().ConfigureAwait(false);
		return surgeryPreparation;
	}

	internal async Task CheckRedAlarmAsync()
	{
		var red = await WaitForPairAsync(pair => Number(pair.Host, "escapeClock") > 6.3
			&& Number(pair.Member, "escapeClock") > 6.3
			&& AllLightsRed(pair.Host) && AllLightsRed(pair.Member),
			"the native red alarm lights did not reach every light on both clients", 35).ConfigureAwait(false);
		context.Read("host red alarm phase", red.Host);
		context.Read("guest red alarm phase", red.Member);
		Require(Flag(red.Host, "escape") && Flag(red.Member, "escape")
			&& Flag(red.Host, "storyEscaping") && Flag(red.Member, "storyEscaping"),
			"the escape phase diverged during the red alarm: " + Raw(red.Host) + "; " + Raw(red.Member));
		Require(AllLightsRed(red.Host) && AllLightsRed(red.Member),
			"the red alarm did not reach every native light on both clients: " + Raw(Property(red.Host, "lights")) + "; " + Raw(Property(red.Member, "lights")));
		Require(MusicPlaying(red.Host) && MusicPlaying(red.Member),
			"escape music was not playing on both clients during the red alarm: " + Raw(Property(red.Host, "music")) + "; " + Raw(Property(red.Member, "music")));
		Require(Number(red.Host, "focusedLevel") >= 99 && Number(red.Member, "focusedLevel") >= 99,
			"escape focus did not reach both local bodies during the red alarm: " + Raw(red.Host) + "; " + Raw(red.Member));
	}

	private async Task CheckJumpAsync(bool ownerIsMember)
	{
		var ownerName = ownerIsMember ? "guest" : "host";
		var owner = await ReadOwnerAsync(ownerIsMember).ConfigureAwait(false);
		var viewer = await ReadViewerAsync(ownerIsMember).ConfigureAwait(false);
		var character = Int(owner, "character");
		var initialClone = RemoteBody(viewer, character);
		Require(Flag(owner, "ok") && initialClone.ValueKind == JsonValueKind.Object
			&& Flag(initialClone, "local") == false,
			$"the {ownerName}'s peer did not expose its remote body before the jump: {Raw(owner)}; {Raw(viewer)}");
		var localY = Number(Property(owner, "jump"), "positionY");
		var cloneY = Number(initialClone, "y");
		Require(Number(Property(owner, "jump"), "jumpCooldown") <= 0
			&& Flag(Property(owner, "jump"), "grounded") && Flag(Property(owner, "jump"), "standing")
			&& !Flag(Property(owner, "jump"), "forceWalk"),
			$"the {ownerName} was not ready for a real native jump: {Raw(owner)}");

		var ownerAfter = owner;
		var viewerAfter = viewer;
		JsonElement? jumpTakeoff = null;
		for (var attempt = 0; attempt < 3 && jumpTakeoff is null; attempt++)
		{
			if (attempt > 0)
			{
				var recoveryWatch = Stopwatch.StartNew();
				while (recoveryWatch.Elapsed < TimeSpan.FromSeconds(3))
				{
					ownerAfter = await ReadOwnerAsync(ownerIsMember).ConfigureAwait(false);
					var jump = Property(ownerAfter, "jump");
					if (Flag(jump, "grounded") && Number(jump, "jumpCooldown") <= 0)
					{
						break;
					}

					await Task.Delay(TimeSpan.FromMilliseconds(80), cancellationToken).ConfigureAwait(false);
				}
			}

			var inputBefore = await StageBindAsync(ownerIsMember, "jump", "read").ConfigureAwait(false);
			context.Read($"{ownerName} jump input count before press {attempt + 1}", inputBefore);
			Require(Flag(inputBefore, "ok"), $"the {ownerName}'s native input census could not be read: {Raw(inputBefore)}");
			var down = await StageBindAsync(ownerIsMember, "jump", "down").ConfigureAwait(false);
			context.Read($"{ownerName} staged native jump {attempt + 1}", down);
			Require(Flag(down, "ok") && Flag(down, "answered"),
				$"the {ownerName}'s native jump bind was not delivered: {Raw(down)}");
			var downConsumed = false;
			try
			{
				var inputWatch = Stopwatch.StartNew();
				JsonElement? inputAfter = null;
				while (inputWatch.Elapsed < TimeSpan.FromSeconds(1.5))
				{
					inputAfter = await StageBindAsync(ownerIsMember, "jump", "read").ConfigureAwait(false);
					if (Number(inputAfter, "keyDownAnswers") > Number(inputBefore, "keyDownAnswers"))
					{
						break;
					}

					await Task.Delay(TimeSpan.FromMilliseconds(60), cancellationToken).ConfigureAwait(false);
				}

				downConsumed = Number(inputAfter, "keyDownAnswers") > Number(inputBefore, "keyDownAnswers");
				context.Read($"{ownerName} game consumed jump down {attempt + 1}", inputAfter);
				if (downConsumed)
				{
					var takeoffWatch = Stopwatch.StartNew();
					while (takeoffWatch.Elapsed < TimeSpan.FromSeconds(1.2))
					{
						ownerAfter = await ReadOwnerAsync(ownerIsMember).ConfigureAwait(false);
						if (JumpStarted(ownerAfter, localY))
						{
							jumpTakeoff = ownerAfter;
							break;
						}

						await Task.Delay(TimeSpan.FromMilliseconds(80), cancellationToken).ConfigureAwait(false);
					}
				}

				context.Read($"{ownerName} jump takeoff sample {attempt + 1}", ownerAfter);
				if (jumpTakeoff is null)
				{
					context.Note($"{ownerName} jump attempt {attempt + 1} had {(downConsumed ? "a consumed input edge without observed takeoff" : "no game-consumed input edge")}; release and retry after ground state.");
				}
			}
			finally
			{
				using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
				await StageBindAsync(ownerIsMember, "jump", "up", cleanup.Token).ConfigureAwait(false);
			}

		}

		if (jumpTakeoff is not null)
		{
			var viewerWatch = Stopwatch.StartNew();
			do
			{
				viewerAfter = await ReadViewerAsync(ownerIsMember).ConfigureAwait(false);
				if (RemoteJumpObserved(viewerAfter, character, cloneY))
				{
					break;
				}

				await Task.Delay(TimeSpan.FromMilliseconds(80), cancellationToken).ConfigureAwait(false);
			}
			while (viewerWatch.Elapsed < TimeSpan.FromSeconds(3));
		}

		context.Read($"{ownerName} native jump takeoff", jumpTakeoff ?? ownerAfter);
		context.Read($"{ownerName} jump as seen by peer", viewerAfter);
		Require(jumpTakeoff is not null && RemoteJumpObserved(viewerAfter, character, cloneY),
			$"the {ownerName}'s native jump did not move the owner and peer clone: owner={Raw(ownerAfter)}; viewer={Raw(viewerAfter)}");
	}

	private static bool JumpStarted(JsonElement? owner, double localY)
	{
		var localJump = Property(owner, "jump");
		return Number(localJump, "positionY") > localY + 0.35
			&& Number(localJump, "velocityY") > 0.4
			&& !Flag(localJump, "grounded");
	}

	private static bool RemoteJumpObserved(JsonElement? viewer, int character, double cloneY)
	{
		var clone = RemoteBody(viewer, character);
		return Number(clone, "y") > cloneY + 0.25;
	}

	private async Task<JsonElement?> ReadOwnerAsync(bool member) => member
		? await context.MemberRecipeAsync("lab-escape-state", cancellationToken, ("mode", "read")).ConfigureAwait(false)
		: await context.RecipeAsync("lab-escape-state", cancellationToken, ("mode", "read")).ConfigureAwait(false);

	private async Task<JsonElement?> ReadViewerAsync(bool ownerIsMember) => ownerIsMember
		? await context.RecipeAsync("body-ownership", cancellationToken).ConfigureAwait(false)
		: await context.MemberRecipeAsync("body-ownership", cancellationToken).ConfigureAwait(false);

	private async Task<JsonElement?> StageBindAsync(bool member, string bind, string action, CancellationToken? token = null) => member
		? await context.MemberRecipeAsync("stage-bind", token ?? cancellationToken, ("bind", bind), ("action", action)).ConfigureAwait(false)
		: await context.RecipeAsync("stage-bind", token ?? cancellationToken, ("bind", bind), ("action", action)).ConfigureAwait(false);

	private async Task<(JsonElement? Host, JsonElement? Member)> WaitForPairAsync(
		Func<(JsonElement? Host, JsonElement? Member), bool> ready, string failure, double seconds)
	{
		var watch = Stopwatch.StartNew();
		using var samples = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
		(JsonElement? Host, JsonElement? Member) pair = (null, null);
		do
		{
			pair = await ReadPairAsync().ConfigureAwait(false);
			if (ready(pair))
			{
				return pair;
			}
		}
		while (watch.Elapsed.TotalSeconds < seconds && await samples.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
		throw new AssertionException(failure + ": " + Raw(pair.Host) + "; " + Raw(pair.Member));
	}

	private async Task<(JsonElement? Host, JsonElement? Member)> ReadPairAsync()
	{
		var pair = await Task.WhenAll(
			context.RecipeAsync("lab-escape-state", cancellationToken, ("mode", "read")),
			context.MemberRecipeAsync("lab-escape-state", cancellationToken, ("mode", "read"))).ConfigureAwait(false);
		return (pair[0], pair[1]);
	}

	private static bool Escaping(JsonElement? state) => Flag(state, "escape") && Flag(state, "storyEscaping")
		&& Text(state, "phase") == "Escaping";

	private static bool MusicPlaying(JsonElement? state) => Property(state, "music") is { ValueKind: JsonValueKind.Array } music
		&& music.EnumerateArray().Any(item => Flag(item, "playing") && Flag(item, "mixed") && Number(item, "volume") > 0.01);

	private static bool AllLightsRed(JsonElement? state) => Property(state, "lights") is { ValueKind: JsonValueKind.Object } lights
		&& Number(lights, "total") > 0 && Number(lights, "red") == Number(lights, "total");

	private static JsonElement RemoteBody(JsonElement? viewer, int character) =>
		Property(viewer, "bodies") is { ValueKind: JsonValueKind.Array } bodies
			? bodies.EnumerateArray().FirstOrDefault(row => Int(row, "character") == character && row.TryGetProperty("local", out var local) && local.ValueKind == JsonValueKind.False)
			: default;

	private static bool HealthUnchanged(JsonElement? before, JsonElement? after)
	{
		var first = Property(before, "health");
		var next = Property(after, "health");
		return HealthReadingsUnchanged(first, next);
	}

	private static bool HealthReadingsUnchanged(JsonElement first, JsonElement next)
	{
		return first.ValueKind == JsonValueKind.Object && next.ValueKind == JsonValueKind.Object
			&& Flag(first, "alive") == Flag(next, "alive")
			&& Flag(first, "conscious") == Flag(next, "conscious")
			&& Flag(first, "brainDying") == Flag(next, "brainDying")
			&& Math.Abs(Number(first, "brainHealth") - Number(next, "brainHealth")) < 0.5
			&& Math.Abs(Number(first, "consciousness") - Number(next, "consciousness")) < 0.5
			&& Math.Abs(Number(first, "bloodVolume") - Number(next, "bloodVolume")) < 1
			&& Math.Abs(Number(first, "bloodPressure") - Number(next, "bloodPressure")) < 4
			&& Math.Abs(Number(first, "heartRate") - Number(next, "heartRate")) < 8
			&& Math.Abs(Number(first, "bloodOxygen") - Number(next, "bloodOxygen")) < 2;
	}

	private static string Health(JsonElement? state) => Raw(Property(state, "health"));
	private static string Raw(JsonElement? value) => value?.GetRawText() ?? "null";
	private static string Text(JsonElement? value, string property) => Property(value, property) is { ValueKind: JsonValueKind.String } text ? text.GetString() ?? "" : "";
	private static bool Flag(JsonElement? value, string property) => Property(value, property).ValueKind == JsonValueKind.True;
	private static int Int(JsonElement? value, string property) => Property(value, property).TryGetInt32(out var result) ? result : -1;
	private static double Number(JsonElement? value, string property) => Property(value, property).TryGetDouble(out var result) ? result : double.NaN;
	private static JsonElement Property(JsonElement? value, string property) => value is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var result) ? result : default;
	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
