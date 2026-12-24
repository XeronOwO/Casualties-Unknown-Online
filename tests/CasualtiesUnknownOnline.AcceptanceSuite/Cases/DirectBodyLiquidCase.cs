using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>One bounded live slice for report 1c. It reuses the native liquid and melee recipes instead of creating separate fixtures.</summary>
internal sealed class DirectBodyLiquidCase : AcceptanceCase
{
	public override string Name => "direct-body-liquid";

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);

		var force = await Task.WhenAll(
			context.RecipeAsync("body-fluid-forces", cancellationToken),
			context.MemberRecipeAsync("body-fluid-forces", cancellationToken)).ConfigureAwait(false);
		context.Read("host native liquid impulses", force[0]);
		context.Read("member native liquid impulses", force[1]);
		Require(Boolean(force[0], "ok") && Boolean(force[1], "ok"),
			$"both local bodies did not expose the native liquid force recipe: host={Raw(force[0])}; member={Raw(force[1])}");
		CompareImpulses(force[0], force[1]);

		var highHost = await context.RecipeAsync("melee-fatigue", cancellationToken, ("stamina", "100")).ConfigureAwait(false);
		context.Read("host full-stamina unarmed swing", highHost);
		await BodyMovement.WaitAsync(context, false, "melee recovery",
			state => state.GetProperty("attackCooldown").GetDouble() <= 0, cancellationToken).ConfigureAwait(false);
		var lowHost = await context.RecipeAsync("melee-fatigue", cancellationToken, ("stamina", "10")).ConfigureAwait(false);
		context.Read("host severe-exhaustion unarmed swing", lowHost);
		Require(Boolean(highHost, "ok") && Boolean(lowHost, "ok"),
			$"native fatigue swing could not be sampled: full={Raw(highHost)}; exhausted={Raw(lowHost)}");
		Require(Number(lowHost, "attackCooldown") > Number(highHost, "attackCooldown") + 0.01,
			$"severe exhaustion did not lengthen the native attack period: full={Raw(highHost)}; exhausted={Raw(lowHost)}");

		context.Note(await context.Session.BringTheMemberBesideTheHostAsync("the host liquid source", cancellationToken).ConfigureAwait(false));
		await ExposeAsync(context, cancellationToken).ConfigureAwait(false);
	}

	internal static void CompareImpulses(JsonElement? first, JsonElement? second)
	{
		foreach (var (liquid, index) in new[] { (1, -1), (1, 0), (2, 0) })
		{
			var a = Impulse(first, index, liquid);
			var b = Impulse(second, index, liquid);
			Require(Number(a, "x") is { } ax && Number(b, "x") is { } bx && Math.Abs(ax - bx) <= 0.05
				&& Number(a, "y") is { } ay && Number(b, "y") is { } by && Math.Abs(ay - by) <= 0.05,
				$"liquid {liquid}, body part {index} responses differ or are missing: {Raw(a)} / {Raw(b)}");
		}
	}

	private static async Task ExposeAsync(CaseContext context, CancellationToken token)
	{
		var mode = BodyDetail.Enabled ? "algae-current" : "algae";
		try
		{
			await context.MemberRecipeAsync("fluid-exposure", token, ("mode", "observe")).ConfigureAwait(false);
			await context.RecipeAsync("fluid-exposure", token, ("mode", mode)).ConfigureAwait(false);
			await WaitForExposureAsync(context, "standing in replicated algae",
				state => Int(state, "liquid") == 2 && Boolean(state, "standing")
					&& (!BodyDetail.Enabled || Frames(state).Any(MeterResponded)), token).ConfigureAwait(false);
			await BindPairAsync(context, "down", token).ConfigureAwait(false);
			await WaitForExposureAsync(context, "ragdoll in algae", state =>
				Frames(state).Count(frame => frame[1] == "2" && frame[2] == "0") >= 2, token).ConfigureAwait(false);
			await BodyDetail.CaptureAsync(context, "algae-ragdoll", null, token).ConfigureAwait(false);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(8));
			await Task.WhenAll(
				BindPairAsync(context, "up", cleanup.Token),
				context.RecipeAsync("fluid-exposure", cleanup.Token, ("mode", "stop")),
				context.MemberRecipeAsync("fluid-exposure", cleanup.Token, ("mode", "stop"))).ConfigureAwait(false);
		}
	}

	private static async Task BindPairAsync(CaseContext context, string action, CancellationToken token)
	{
		var results = await Task.WhenAll(
			context.RecipeAsync("stage-bind", token, ("bind", "ragdoll"), ("action", action)),
			context.MemberRecipeAsync("stage-bind", token, ("bind", "ragdoll"), ("action", action))).ConfigureAwait(false);
		Require(results.All(result => Boolean(result, "ok")), $"could not stage ragdoll {action} on both participants");
	}

	private static async Task WaitForExposureAsync(CaseContext context, string reason,
		Func<JsonElement?, bool> observed, CancellationToken token)
	{
		var watch = Stopwatch.StartNew();
		JsonElement?[] pair;
		do
		{
			pair = await Task.WhenAll(
				context.RecipeAsync("fluid-exposure", token, ("mode", "read")),
				context.MemberRecipeAsync("fluid-exposure", token, ("mode", "read"))).ConfigureAwait(false);
			if (pair.All(value => Boolean(value, "alive") && observed(value)))
			{
				context.Read("host " + reason, pair[0]);
				context.Read("member " + reason, pair[1]);
				return;
			}
		}
		while (watch.Elapsed < TimeSpan.FromSeconds(8));

		context.Read("host before timeout for " + reason, pair[0]);
		context.Read("member before timeout for " + reason, pair[1]);
		throw new AssertionException("Both clients did not reach " + reason);
	}

	private static IEnumerable<string[]> Frames(JsonElement? state) =>
		state is { } sample && sample.TryGetProperty("frames", out var frames) && frames.ValueKind == JsonValueKind.Array
			? frames.EnumerateArray().Select(frame => frame.GetString()!.Split(' ')).Where(parts => parts.Length == 9)
			: [];

	private static bool MeterResponded(string[] frame)
	{
		// Only WaterPusher drains this bar. Check the visible fill against that same standing body.
		static double Read(string value) => double.Parse(value, CultureInfo.InvariantCulture);
		return frame[2] == "1" && Read(frame[8]) > 0 && Read(frame[6]) < 1
			&& Math.Abs(Read(frame[6]) - Read(frame[7])) <= 0.06;
	}

	private static JsonElement? Impulse(JsonElement? state, int index, int liquid)
	{
		if (state is not { ValueKind: JsonValueKind.Object } objectState
			|| !objectState.TryGetProperty("impulses", out var values) || values.ValueKind != JsonValueKind.Array)
		{
			return null;
		}

		foreach (var value in values.EnumerateArray())
		{
			if (Int(value, "index") == index && Int(value, "liquid") == liquid)
			{
				return value;
			}
		}

		return null;
	}

	private static bool Boolean(JsonElement? state, string property) =>
		state is { ValueKind: JsonValueKind.Object } objectState
		&& objectState.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.True;

	private static int Int(JsonElement? state, string property) =>
		state is { ValueKind: JsonValueKind.Object } objectState
		&& objectState.TryGetProperty(property, out var value) && value.TryGetInt32(out var result) ? result : int.MinValue;

	private static double? Number(JsonElement? state, string property)
	{
		if (state is not { ValueKind: JsonValueKind.Object } objectState || !objectState.TryGetProperty(property, out var value))
		{
			return null;
		}

		return value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;
	}

	private static string Raw(JsonElement? state) => state?.GetRawText() ?? "null";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
