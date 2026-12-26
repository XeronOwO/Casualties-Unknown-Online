using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Use the participant's bound keys. The pose predicates bound when a capture can be taken.</summary>
internal static class BodyMovement
{
	internal static async Task PlaceAsync(CaseContext context, bool member, CancellationToken token, bool jump = false)
	{
		var mode = ("jump", jump ? "1" : "0");
		var floor = member
			? await context.MemberRecipeAsync("body-lane", token, mode).ConfigureAwait(false)
			: await context.RecipeAsync("body-lane", token, mode).ConfigureAwait(false);
		if (floor is not { } reading || !reading.GetProperty("ok").GetBoolean())
		{
			throw new AssertionException($"Could not find clear ground: {floor}");
		}

		var role = member ? "member" : "host";
		context.Read(role + (jump ? " jump column" : " walkway"), reading);
		await WaitAsync(context, member, "standing on the walkway", state =>
			state.GetProperty("grounded").GetBoolean() && state.GetProperty("standing").GetBoolean()
			&& state.GetProperty("alive").GetBoolean() && state.GetProperty("movingAllowed").GetBoolean()
			&& !state.GetProperty("forceWalk").GetBoolean()
			&& state.GetProperty("crouchAmount").GetDouble() < 0.2, token).ConfigureAwait(false);
	}

	internal static async Task FaceAndWalkAsync(CaseContext context, bool member, bool right, string phase,
		bool? pair, CancellationToken token, bool shortStep = false)
	{
		var start = await ReadAsync(context, member, token).ConfigureAwait(false);
		var x = start.GetProperty("bodyX").GetDouble();
		var y = start.GetProperty("bodyY").GetDouble();
		var direction = right ? 1 : -1;
		var url = member ? context.Session.MemberUrl : context.Session.HostUrl;
		var key = right ? "right" : "left";
		try
		{
			var aim = await context.Session.RecipeAtAsync(url, "aim-at-world", new Dictionary<string, string>
			{
				["x"] = (x + direction * 12).ToString(CultureInfo.InvariantCulture),
				["y"] = (y + 1).ToString(CultureInfo.InvariantCulture),
			}, token).ConfigureAwait(false);
			if (aim is not { } target || !target.GetProperty("ok").GetBoolean())
			{
				throw new AssertionException("Could not turn toward the requested side: " + aim);
			}

			await KeyAsync(context, url, key, shortStep ? "step" : "down", token).ConfigureAwait(false);
			var reached = await WaitAsync(context, member, phase, state =>
				state.GetProperty("isRight").GetBoolean() == right
				&& (state.GetProperty("bodyX").GetDouble() - x) * direction > 0.85, token).ConfigureAwait(false);
			context.Read(phase + " motion", reached);
			if (pair is { } includePair)
			{
				await WaitForObserverAsync(context, member, right, phase, token).ConfigureAwait(false);
				await BodyDetail.CaptureAsync(context, phase, includePair ? null : member, token).ConfigureAwait(false);
			}
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(6));
			await KeyAsync(context, url, key, "up", cleanup.Token).ConfigureAwait(false);
			await context.Session.RecipeAtAsync(url, "virtual-input", new Dictionary<string, string>
			{
				["mode"] = "uninstall",
				["x"] = "0",
				["y"] = "0",
				["button"] = "0",
			}, cleanup.Token).ConfigureAwait(false);
		}
	}

	private static async Task WaitForObserverAsync(CaseContext context, bool member, bool right, string phase, CancellationToken token)
	{
		var timer = Stopwatch.StartNew();
		var observer = member ? context.Session.HostUrl : context.Session.MemberUrl;
		JsonElement owner;
		JsonElement clone;
		do
		{
			var own = ReadAsync(context, member, token);
			var peer = context.Session.RecipeAtAsync(observer, "body-ownership", null, token);
			await Task.WhenAll(own, peer).ConfigureAwait(false);
			owner = await own.ConfigureAwait(false);
			var view = await peer.ConfigureAwait(false) ?? throw new AssertionException("Missing body view.");
			clone = view.GetProperty("bodies").EnumerateArray().Single(body => !body.GetProperty("local").GetBoolean());
			var crouch = owner.GetProperty("crouchAmount").GetDouble();
			var remoteCrouch = clone.GetProperty("crouch").GetDouble();
			if (clone.GetProperty("right").GetBoolean() == right
				&& owner.GetProperty("isRight").GetBoolean() == right
				&& Math.Abs(crouch - remoteCrouch) < 0.2)
			{
				context.Read(phase + " observer posture", clone);
				context.Read(phase + " owner posture", owner);
				return;
			}
		}
		while (timer.Elapsed < TimeSpan.FromSeconds(4));

		throw new AssertionException($"{phase} did not reach the observer: {owner} vs {clone}");
	}

	internal static async Task JumpAsync(CaseContext context, bool member, string phase, CancellationToken token)
	{
		var url = member ? context.Session.MemberUrl : context.Session.HostUrl;
		await WaitAsync(context, member, phase + " ready", state =>
			state.GetProperty("grounded").GetBoolean() && state.GetProperty("standing").GetBoolean()
			&& state.GetProperty("jumpCooldown").GetDouble() <= 0, token).ConfigureAwait(false);
		try
		{
			await KeyAsync(context, url, "jump", "down", token).ConfigureAwait(false);
			var jump = await WaitAsync(context, member, phase, state =>
				!state.GetProperty("grounded").GetBoolean()
				&& state.GetProperty("jumpVelocity").GetDouble() > 0.5, token).ConfigureAwait(false);
			context.Read(phase + " motion", jump);
			await BodyDetail.CaptureAsync(context, phase, null, token).ConfigureAwait(false);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			await KeyAsync(context, url, "jump", "up", cleanup.Token).ConfigureAwait(false);
		}
		await WaitAsync(context, member, phase + " landing", state =>
			state.GetProperty("grounded").GetBoolean(), token).ConfigureAwait(false);
	}

	internal static async Task<JsonElement> WaitAsync(CaseContext context, bool member, string phase,
		Func<JsonElement, bool> ready, CancellationToken token)
	{
		var timer = Stopwatch.StartNew();
		JsonElement state;
		do
		{
			state = await ReadAsync(context, member, token).ConfigureAwait(false);
			if (ready(state))
			{
				return state;
			}
		}
		while (timer.Elapsed < TimeSpan.FromSeconds(5));

		throw new AssertionException(phase + " did not reach its movement condition: " + state.GetRawText());
	}

	private static async Task<JsonElement> ReadAsync(CaseContext context, bool member, CancellationToken token)
	{
		var url = member ? context.Session.MemberUrl : context.Session.HostUrl;
		return await context.Session.RecipeAtAsync(url, "layer-panel-state", null, token).ConfigureAwait(false)
			?? throw new AssertionException("Missing movement state.");
	}

	internal static async Task KeyAsync(CaseContext context, string url, string key, string action, CancellationToken token)
	{
		var result = await context.Session.RecipeAtAsync(url, "stage-bind", new Dictionary<string, string>
		{
			["bind"] = key,
			["action"] = action,
		}, token).ConfigureAwait(false);
		if (result is not { } answer || !answer.GetProperty("ok").GetBoolean())
		{
			throw new AssertionException($"Could not stage {key} {action}: {result}");
		}
	}
}
