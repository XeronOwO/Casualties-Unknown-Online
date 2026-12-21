using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Checks that a local carried rider can leave the relation from a visible native HUD button.</summary>
internal sealed class RidingHudCase : AcceptanceCase
{
	public override string Name => "riding-hud-stop";

	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Position;

	public override CaseCost Cost => CaseCost.InRun;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.Session.EnsureMemberAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			await StopRelationAsync(context, context.Session.HostUrl, CancellationToken.None).ConfigureAwait(false);
			await StopRelationAsync(context, context.Session.MemberUrl, CancellationToken.None).ConfigureAwait(false);
			var healed = await context.Session.ActionAsync(context.Session.HostUrl, "console", cancellationToken,
				("-Text", "/heal @a")).ConfigureAwait(false);
			Require(Boolean(healed, "applied"), "could not prepare healthy riders: " + Raw(healed));
			context.Note(await context.Session.BringTheMemberBesideTheHostAsync(
				"riding HUD stop action",
				cancellationToken,
				allowCloseWithoutSight: false,
				requireMemberSight: true).ConfigureAwait(false));
			await WaitForRelationAsync(context, false, cancellationToken).ConfigureAwait(false);

			var start = await context.MemberRecipeAsync("carry-start", cancellationToken,
				("mode", "piggyback"), ("target", "auto")).ConfigureAwait(false);
			Require(Boolean(start, "ok"), "the rider's native piggyback request was not sent: " + Raw(start));
			await WaitForRelationAsync(context, true, cancellationToken).ConfigureAwait(false);

			var hostHud = await ReadRidingHudAsync(context, context.Session.HostUrl, cancellationToken).ConfigureAwait(false);
			var riderHud = await WaitForRidingHudAsync(context, context.Session.MemberUrl, cancellationToken).ConfigureAwait(false);
			Require(!Boolean(hostHud, "visible"), "the carrier saw a local rider-only stop action: " + Raw(hostHud));
			Require(Boolean(riderHud, "stopButton") && Boolean(riderHud, "interactable"),
				"the local rider did not see an enabled direct stop action: " + Raw(riderHud));
			Require(ContainsAnyText(riderHud, "get down from", "从", "CUO Acceptance Host"),
				"the direct action did not identify its carrier: " + Raw(riderHud));

			await ClickStopAsync(context, context.Session.MemberUrl, riderHud, cancellationToken).ConfigureAwait(false);
			await WaitForRelationAsync(context, false, cancellationToken).ConfigureAwait(false);
			var idleHud = await ReadRidingHudAsync(context, context.Session.MemberUrl, cancellationToken).ConfigureAwait(false);
			Require(!Boolean(idleHud, "visible"), "the stop action remained visible after the rider left: " + Raw(idleHud));
		}
		finally
		{
			try
			{
				await context.MemberRecipeAsync("virtual-input", CancellationToken.None,
					("mode", "uninstall"), ("x", "0"), ("y", "0"), ("button", "0")).ConfigureAwait(false);
				await StopRelationAsync(context, context.Session.MemberUrl, CancellationToken.None).ConfigureAwait(false);
				await StopRelationAsync(context, context.Session.HostUrl, CancellationToken.None).ConfigureAwait(false);
			}
			catch (Exception restoreFailure)
			{
				context.Note("riding HUD restore failed: " + restoreFailure.Message);
			}
		}
	}

	private static async Task StopRelationAsync(CaseContext context, string url, CancellationToken cancellationToken)
	{
		await context.Session.RecipeAtAsync(url, "carry-stop", new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["target"] = "auto",
		}, cancellationToken).ConfigureAwait(false);
	}

	private static async Task WaitForRelationAsync(CaseContext context, bool expected, CancellationToken cancellationToken)
	{
		JsonElement? host = null;
		JsonElement? member = null;
		for (var attempt = 0; attempt < 40; attempt++)
		{
			host = await context.RecipeAsync("carry-read", cancellationToken).ConfigureAwait(false);
			member = await context.MemberRecipeAsync("carry-read", cancellationToken).ConfigureAwait(false);
			var hostCarries = Scalar(host, "localCarries") != "0";
			var memberCarried = Scalar(member, "localCarriedBy") != "0";
			if (hostCarries == expected && memberCarried == expected)
			{
				return;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(150), cancellationToken).ConfigureAwait(false);
		}

		throw new AssertionException($"the host/member carry relation did not converge to expected={expected}: host={Raw(host)}; member={Raw(member)}");
	}

	private static async Task<JsonElement?> WaitForRidingHudAsync(CaseContext context, string url, CancellationToken cancellationToken)
	{
		JsonElement? state = null;
		for (var attempt = 0; attempt < 30; attempt++)
		{
			state = await ReadRidingHudAsync(context, url, cancellationToken).ConfigureAwait(false);
			if (Boolean(state, "visible"))
			{
				return state;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken).ConfigureAwait(false);
		}

		throw new AssertionException("the direct riding stop HUD did not appear: " + Raw(state));
	}

	private static Task<JsonElement?> ReadRidingHudAsync(CaseContext context, string url, CancellationToken cancellationToken) =>
		context.Session.RecipeAtAsync(url, "riding-hud-state", new Dictionary<string, string>(), cancellationToken);

	private static async Task ClickStopAsync(CaseContext context, string url, JsonElement? state, CancellationToken cancellationToken)
	{
		var x = Number(state, "stopX").ToString("0", CultureInfo.InvariantCulture);
		var y = Number(state, "stopY").ToString("0", CultureInfo.InvariantCulture);
		var moved = await VirtualInputAsync(context, url, "move", x, y, cancellationToken).ConfigureAwait(false);
		Require(Boolean(moved, "ok"), "could not stage the virtual pointer over the riding stop control: " + Raw(moved));
		try
		{
			var pressed = await VirtualInputAsync(context, url, "press", x, y, cancellationToken).ConfigureAwait(false);
			Require(Boolean(pressed, "ok"), "could not press the riding stop control through VirtualInput: " + Raw(pressed));
			await Task.Delay(TimeSpan.FromMilliseconds(120), cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			await VirtualInputAsync(context, url, "release", x, y, CancellationToken.None).ConfigureAwait(false);
			await VirtualInputAsync(context, url, "uninstall", "0", "0", CancellationToken.None).ConfigureAwait(false);
		}
	}

	private static Task<JsonElement?> VirtualInputAsync(CaseContext context, string url, string mode, string x, string y, CancellationToken cancellationToken) =>
		context.Session.RecipeAtAsync(url, "virtual-input", new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["mode"] = mode,
			["x"] = x,
			["y"] = y,
			["button"] = "0",
		}, cancellationToken);

	private static bool ContainsAnyText(JsonElement? reading, params string[] needles) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty("texts", out var texts)
		&& texts.ValueKind == JsonValueKind.Array
		&& texts.EnumerateArray().Any(text => text.ValueKind == JsonValueKind.String
			&& needles.Any(needle => (text.GetString() ?? string.Empty).Contains(needle, StringComparison.OrdinalIgnoreCase)));

	private static string Scalar(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element && element.TryGetProperty(property, out var value)
			? value.ToString()
			: string.Empty;

	private static double Number(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.TryGetDouble(out var number) ? number : double.NaN;

	private static bool Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.True;

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
