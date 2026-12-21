using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// Verifies the live, native speed-control path rather than only the pure policy:
/// disabled rejects both peers, host_only lets the host through but rejects the
/// member, and anyone lets the member through. Scripted sleep ownership is not
/// changed by these manual permissions; this row keeps both bodies awake so the
/// manual result is the only clock transition being measured.
/// </summary>
internal sealed class WorldSpeedPermissionCase : AcceptanceCase
{
	public override string Name => "world-speed-permission";

	public override CaseLeftovers Leaves => CaseLeftovers.Rules | CaseLeftovers.Clock | CaseLeftovers.Body;

	public override CaseCost Cost => CaseCost.InRun;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.Session.EnsureMemberAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			await RestoreHealthyBodiesAsync(context, cancellationToken).ConfigureAwait(false);
			// Establish the baseline while the host can still change the clock. A
			// previously accelerated world cannot be reset after permission is disabled.
			await SetHostRuleAsync(context, "manual_world_speed_permission", "anyone", cancellationToken).ConfigureAwait(false);
			await WaitForPermissionAsync(context, "anyone", cancellationToken).ConfigureAwait(false);
			await SetNormalAsync(context, cancellationToken).ConfigureAwait(false);
			await SetHostRuleAsync(context, "manual_world_speed_permission", "disabled", cancellationToken).ConfigureAwait(false);
			await WaitForPermissionAsync(context, "disabled", cancellationToken).ConfigureAwait(false);

			// Disabled rejects manual input at either origin, before the local clock changes.
			await PressBindAsync(context, hostSide: true, "speed3", cancellationToken).ConfigureAwait(false);
			Require(await WaitForUnityScaleAsync(context, "1", hostSide: true, cancellationToken).ConfigureAwait(false),
				"disabled allowed the host to change its local clock");
			Require(await WaitForUnityScaleAsync(context, "1", hostSide: false, cancellationToken).ConfigureAwait(false),
				"disabled changed the member clock after the host's refused key");
			await PressBindAsync(context, hostSide: false, "speed3", cancellationToken).ConfigureAwait(false);
			Require(await WaitForUnityScaleAsync(context, "1", hostSide: false, cancellationToken).ConfigureAwait(false),
				"disabled allowed the member to change its local clock");
			Require(await WaitForUnityScaleAsync(context, "1", hostSide: true, cancellationToken).ConfigureAwait(false),
				"disabled changed the host clock after the member's refused key");
			await ClickSpeedControlAsync(context, hostSide: true, index: 2, cancellationToken).ConfigureAwait(false);
			await WaitForBothScalesAsync(context, "1", "disabled allowed the host's native lower-right speed control", cancellationToken).ConfigureAwait(false);
			await ClickSpeedControlAsync(context, hostSide: false, index: 2, cancellationToken).ConfigureAwait(false);
			await WaitForBothScalesAsync(context, "1", "disabled allowed the member's native lower-right speed control", cancellationToken).ConfigureAwait(false);

			// HostOnly: the host's native key remains authoritative and reaches both clients.
			await SetHostRuleAsync(context, "manual_world_speed_permission", "host_only", cancellationToken).ConfigureAwait(false);
			await WaitForPermissionAsync(context, "host_only", cancellationToken).ConfigureAwait(false);
			await ClickSpeedControlAsync(context, hostSide: false, index: 2, cancellationToken).ConfigureAwait(false);
			await WaitForBothScalesAsync(context, "1", "host_only allowed the member's native lower-right speed control", cancellationToken).ConfigureAwait(false);
			await ClickSpeedControlAsync(context, hostSide: true, index: 2, cancellationToken).ConfigureAwait(false);
			await WaitForBothScalesAsync(context, "20", "host_only did not allow the host's native lower-right speed control", cancellationToken).ConfigureAwait(false);
			await ClickSpeedControlAsync(context, hostSide: true, index: 0, cancellationToken).ConfigureAwait(false);
			await WaitForBothNormalAsync(context, cancellationToken).ConfigureAwait(false);
			await PressBindAsync(context, hostSide: false, "speed3", cancellationToken).ConfigureAwait(false);
			Require(await WaitForUnityScaleAsync(context, "1", hostSide: false, cancellationToken).ConfigureAwait(false),
				"host_only allowed the member to change its local clock");
			Require(await WaitForUnityScaleAsync(context, "1", hostSide: true, cancellationToken).ConfigureAwait(false),
				"host_only changed the host clock after the member's refused key");
			await PressBindAsync(context, hostSide: true, "speed3", cancellationToken).ConfigureAwait(false);
			Require(await WaitForUnityScaleAsync(context, "20", hostSide: true, cancellationToken).ConfigureAwait(false),
				"host_only did not allow the host's Ultra speed");
			Require(await WaitForUnityScaleAsync(context, "20", hostSide: false, cancellationToken).ConfigureAwait(false),
				"host_only did not broadcast the host's Ultra speed to the member");
			await SetHostRuleAsync(context, "manual_world_speed_permission", "disabled", cancellationToken).ConfigureAwait(false);
			await WaitForPermissionAsync(context, "disabled", cancellationToken).ConfigureAwait(false);
			await WaitForBothNormalAsync(context, cancellationToken).ConfigureAwait(false);

			// Anyone: a member's native key is local-first, then reported and accepted by the host.
			await SetHostRuleAsync(context, "manual_world_speed_permission", "anyone", cancellationToken).ConfigureAwait(false);
			await WaitForPermissionAsync(context, "anyone", cancellationToken).ConfigureAwait(false);
			await ClickSpeedControlAsync(context, hostSide: false, index: 1, cancellationToken).ConfigureAwait(false);
			await WaitForBothScalesAsync(context, "5", "anyone did not allow the member's native lower-right speed control", cancellationToken).ConfigureAwait(false);
			await ClickSpeedControlAsync(context, hostSide: true, index: 0, cancellationToken).ConfigureAwait(false);
			await WaitForBothNormalAsync(context, cancellationToken).ConfigureAwait(false);
			await PressBindAsync(context, hostSide: false, "speed3", cancellationToken).ConfigureAwait(false);
			Require(await WaitForUnityScaleAsync(context, "20", hostSide: false, cancellationToken).ConfigureAwait(false),
				"anyone did not allow the member's local-first Ultra speed");
			Require(await WaitForUnityScaleAsync(context, "20", hostSide: true, cancellationToken).ConfigureAwait(false),
				"anyone did not propagate the member's Ultra speed to the host");
			await SetHostRuleAsync(context, "manual_world_speed_permission", "disabled", cancellationToken).ConfigureAwait(false);
			await WaitForPermissionAsync(context, "disabled", cancellationToken).ConfigureAwait(false);
			await WaitForBothNormalAsync(context, cancellationToken).ConfigureAwait(false);

			// Manual permission never owns automatic all-asleep acceleration. Keep the
			// same live session and verify both peers enter and leave that clock while
			// manual changes are disabled.
			await SetNormalAsync(context, cancellationToken).ConfigureAwait(false);
			await context.RecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "forced")).ConfigureAwait(false);
			await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "forced")).ConfigureAwait(false);
			await WaitForBothUnityScalesAsync(context, "25", cancellationToken).ConfigureAwait(false);
			await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "awake")).ConfigureAwait(false);
			await WaitForBothUnityScalesAsync(context, "1", cancellationToken).ConfigureAwait(false);
			await context.RecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "awake")).ConfigureAwait(false);
		}
		finally
		{
			// A failed assertion must not hand the next case a changed clock or rule.
			try
			{
				await SetHostRuleAsync(context, "manual_world_speed_permission", "anyone", cancellationToken).ConfigureAwait(false);
				await WaitForPermissionAsync(context, "anyone", cancellationToken).ConfigureAwait(false);
				await SetNormalAsync(context, cancellationToken).ConfigureAwait(false);
				await SetHostRuleAsync(context, "manual_world_speed_permission", "disabled", cancellationToken).ConfigureAwait(false);
				await WaitForPermissionAsync(context, "disabled", cancellationToken).ConfigureAwait(false);
			}
			catch (Exception restoreFailure)
			{
				context.Note("world-speed-permission restore failed: " + restoreFailure.Message);
			}
		}
	}

	private static async Task RestoreHealthyBodiesAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var host = await context.RecipeAsync("native-heal", cancellationToken).ConfigureAwait(false);
		var member = await context.MemberRecipeAsync("native-heal", cancellationToken).ConfigureAwait(false);
		Require(Boolean(host, "ok") && Boolean(member, "ok"), "could not restore both bodies before measuring manual speed");
		await context.RecipeAsync("console-layout", cancellationToken, ("mode", "close")).ConfigureAwait(false);
		await context.MemberRecipeAsync("console-layout", cancellationToken, ("mode", "close")).ConfigureAwait(false);
	}

	private static async Task SetHostRuleAsync(CaseContext context, string name, string value, CancellationToken cancellationToken)
	{
		var answer = await context.Session.ActionAsync(context.Session.HostUrl, "console", cancellationToken,
			("-Text", "/gamerule " + name + " " + value)).ConfigureAwait(false);
		Require(Boolean(answer, "applied"), "the console refused '/gamerule " + name + " " + value + "': " + Raw(answer));
	}

	private static async Task WaitForPermissionAsync(CaseContext context, string expected, CancellationToken cancellationToken)
	{
		JsonElement? last = null;
		for (var attempt = 0; attempt < 20; attempt++)
		{
			last = await context.MemberRecipeAsync("host-rules-read", cancellationToken).ConfigureAwait(false);
			if (StringValue(last, "manualWorldSpeedPermission") == expected)
			{
				return;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		throw new AssertionException("member did not receive manual_world_speed_permission=" + expected + ": " + Raw(last));
	}

	private static async Task SetNormalAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await PressBindAsync(context, hostSide: true, "speed1", cancellationToken).ConfigureAwait(false);
		await WaitForBothNormalAsync(context, cancellationToken).ConfigureAwait(false);
	}

	private static async Task WaitForBothNormalAsync(CaseContext context, CancellationToken cancellationToken)
	{
		Require(await WaitForUnityScaleAsync(context, "1", hostSide: true, cancellationToken).ConfigureAwait(false),
			"host clock did not return to normal");
		Require(await WaitForUnityScaleAsync(context, "1", hostSide: false, cancellationToken).ConfigureAwait(false),
			"member clock did not return to normal");
	}

	private static async Task PressBindAsync(CaseContext context, bool hostSide, string bind, CancellationToken cancellationToken)
	{
		var down = hostSide
			? await context.RecipeAsync("stage-bind", cancellationToken, ("bind", bind), ("action", "down")).ConfigureAwait(false)
			: await context.MemberRecipeAsync("stage-bind", cancellationToken, ("bind", bind), ("action", "down")).ConfigureAwait(false);
		Require(Boolean(down, "ok"), "could not stage " + bind + " down on " + (hostSide ? "host" : "member"));
		await Task.Delay(TimeSpan.FromMilliseconds(120), cancellationToken).ConfigureAwait(false);
		var up = hostSide
			? await context.RecipeAsync("stage-bind", cancellationToken, ("bind", bind), ("action", "up")).ConfigureAwait(false)
			: await context.MemberRecipeAsync("stage-bind", cancellationToken, ("bind", bind), ("action", "up")).ConfigureAwait(false);
		Require(Boolean(up, "ok"), "could not stage " + bind + " up on " + (hostSide ? "host" : "member"));
	}

	private static async Task ClickSpeedControlAsync(CaseContext context, bool hostSide, int index, CancellationToken cancellationToken)
	{
		var state = hostSide
			? await context.RecipeAsync("world-speed-control-state", cancellationToken).ConfigureAwait(false)
			: await context.MemberRecipeAsync("world-speed-control-state", cancellationToken).ConfigureAwait(false);
		Require(Boolean(state, "ok"), "could not read the native lower-right speed controls on " + (hostSide ? "host" : "member") + ": " + Raw(state));
		var target = default(JsonElement);
		var found = false;
		foreach (var control in state!.Value.GetProperty("controls").EnumerateArray())
		{
			if (control.TryGetProperty("index", out var value) && value.GetInt32() == index)
			{
				target = control;
				found = true;
				break;
			}
		}

		Require(found && Boolean(target, "interactable"),
			"native speed control " + index + " is absent or not interactable on " + (hostSide ? "host" : "member") + ": " + Raw(state));
		var x = target.GetProperty("centerX").GetDouble().ToString("0.0", CultureInfo.InvariantCulture);
		var y = target.GetProperty("centerY").GetDouble().ToString("0.0", CultureInfo.InvariantCulture);
		var moved = await VirtualInputAsync(context, hostSide, "move", x, y, cancellationToken).ConfigureAwait(false);
		Require(Boolean(moved, "ok"), "could not move the native virtual pointer to the speed control: " + Raw(moved));
		try
		{
			var pressed = await VirtualInputAsync(context, hostSide, "press", x, y, cancellationToken).ConfigureAwait(false);
			Require(Boolean(pressed, "ok"), "could not press the native speed control through VirtualInput: " + Raw(pressed));
			await Task.Delay(TimeSpan.FromMilliseconds(120), cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			await VirtualInputAsync(context, hostSide, "release", x, y, CancellationToken.None).ConfigureAwait(false);
			await VirtualInputAsync(context, hostSide, "uninstall", "0", "0", CancellationToken.None).ConfigureAwait(false);
		}
	}

	private static Task<JsonElement?> VirtualInputAsync(CaseContext context, bool hostSide, string mode, string x, string y, CancellationToken cancellationToken)
	{
		var arguments = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["mode"] = mode,
			["x"] = x,
			["y"] = y,
			["button"] = "0",
		};
		return context.Session.RecipeAtAsync(hostSide ? context.Session.HostUrl : context.Session.MemberUrl,
			"virtual-input", arguments, cancellationToken);
	}

	private static async Task<bool> WaitForUnityScaleAsync(CaseContext context, string expected, bool hostSide, CancellationToken cancellationToken)
	{
		for (var attempt = 0; attempt < 24; attempt++)
		{
			var reading = hostSide
				? await context.RecipeAsync("time-scale-read", cancellationToken).ConfigureAwait(false)
				: await context.MemberRecipeAsync("time-scale-read", cancellationToken).ConfigureAwait(false);
			if (ScalarValue(reading, "timeScale") == expected)
			{
				return true;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken).ConfigureAwait(false);
		}

		return false;
	}

	private static async Task WaitForBothUnityScalesAsync(CaseContext context, string expected, CancellationToken cancellationToken)
	{
		for (var attempt = 0; attempt < 60; attempt++)
		{
			var host = await context.RecipeAsync("time-scale-read", cancellationToken).ConfigureAwait(false);
			var member = await context.MemberRecipeAsync("time-scale-read", cancellationToken).ConfigureAwait(false);
			if (ScalarValue(host, "timeScale") == expected && ScalarValue(member, "timeScale") == expected)
			{
				return;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken).ConfigureAwait(false);
		}

		throw new AssertionException("sleep automation did not settle both clients at timeScale=" + expected);
	}

	private static async Task WaitForBothScalesAsync(CaseContext context, string expected, string failure, CancellationToken cancellationToken)
	{
		var host = await WaitForUnityScaleAsync(context, expected, hostSide: true, cancellationToken).ConfigureAwait(false);
		var member = await WaitForUnityScaleAsync(context, expected, hostSide: false, cancellationToken).ConfigureAwait(false);
		if (!host || !member)
		{
			var hostState = await context.RecipeAsync("time-scale-read", cancellationToken).ConfigureAwait(false);
			var memberState = await context.MemberRecipeAsync("time-scale-read", cancellationToken).ConfigureAwait(false);
			throw new AssertionException(failure + ": host=" + Raw(hostState) + "; member=" + Raw(memberState));
		}
	}

	private static bool Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.True;

	private static string StringValue(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.String
			? value.GetString() ?? string.Empty
			: string.Empty;

	private static string ScalarValue(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind is JsonValueKind.String or JsonValueKind.Number
			? value.ToString()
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
