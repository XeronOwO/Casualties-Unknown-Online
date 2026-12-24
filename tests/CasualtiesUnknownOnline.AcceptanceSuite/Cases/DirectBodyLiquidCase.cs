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
		var hostWater = Impulse(force[0], -1, 1);
		var memberWater = Impulse(force[1], -1, 1);
		var hostAlgae = Impulse(force[0], 0, 2);
		var memberAlgae = Impulse(force[1], 0, 2);
		Require(hostWater is not null && memberWater is not null && hostAlgae is not null && memberAlgae is not null,
			"the native liquid force recipe did not return body samples for water and algae");
		Require(Math.Abs(Number(hostWater, "x")!.Value - Number(memberWater, "x")!.Value) <= 0.05
			&& Math.Abs(Number(hostWater, "y")!.Value - Number(memberWater, "y")!.Value) <= 0.05
			&& Math.Abs(Number(hostAlgae, "x")!.Value - Number(memberAlgae, "x")!.Value) <= 0.05
			&& Math.Abs(Number(hostAlgae, "y")!.Value - Number(memberAlgae, "y")!.Value) <= 0.05,
			$"paired native liquid response diverged: hostWater={Raw(hostWater)} memberWater={Raw(memberWater)} hostAlgae={Raw(hostAlgae)} memberAlgae={Raw(memberAlgae)}");

		var highHost = await context.RecipeAsync("melee-fatigue", cancellationToken, ("stamina", "100")).ConfigureAwait(false);
		context.Read("host full-stamina unarmed swing", highHost);
		await Task.Delay(TimeSpan.FromMilliseconds(700), cancellationToken).ConfigureAwait(false);
		var lowHost = await context.RecipeAsync("melee-fatigue", cancellationToken, ("stamina", "10")).ConfigureAwait(false);
		context.Read("host severe-exhaustion unarmed swing", lowHost);
		Require(Boolean(highHost, "ok") && Boolean(lowHost, "ok"),
			$"native fatigue swing could not be sampled: full={Raw(highHost)}; exhausted={Raw(lowHost)}");
		Require(Number(lowHost, "attackCooldown") >= Number(highHost, "attackCooldown") - 0.01,
			$"severe exhaustion did not lengthen the native attack period: full={Raw(highHost)}; exhausted={Raw(lowHost)}");

		var hostExposure = await context.RecipeAsync("fluid-exposure", cancellationToken, ("mode", "algae")).ConfigureAwait(false);
		var memberExposure = await context.MemberRecipeAsync("fluid-exposure", cancellationToken, ("mode", "algae")).ConfigureAwait(false);
		context.Read("host algae exposure started", hostExposure);
		context.Read("member algae exposure started", memberExposure);
		await Task.Delay(TimeSpan.FromMilliseconds(1400), cancellationToken).ConfigureAwait(false);
		var ragdoll = await Task.WhenAll(
			context.RecipeAsync("stage-bind", cancellationToken, ("bind", "ragdoll"), ("action", "down")),
			context.MemberRecipeAsync("stage-bind", cancellationToken, ("bind", "ragdoll"), ("action", "down"))).ConfigureAwait(false);
		context.Read("host algae ragdoll input", ragdoll[0]);
		context.Read("member algae ragdoll input", ragdoll[1]);
		await Task.Delay(TimeSpan.FromMilliseconds(700), cancellationToken).ConfigureAwait(false);
		try
		{
			var readings = await Task.WhenAll(
				context.RecipeAsync("fluid-exposure", cancellationToken, ("mode", "read")),
				context.MemberRecipeAsync("fluid-exposure", cancellationToken, ("mode", "read")),
				context.RecipeAsync("body-ownership", cancellationToken),
				context.MemberRecipeAsync("body-ownership", cancellationToken)).ConfigureAwait(false);
			context.Read("host algae exposure readings", readings[0]);
			context.Read("member algae exposure readings", readings[1]);
			context.Read("host body after algae ragdoll", readings[2]);
			context.Read("member body after algae ragdoll", readings[3]);
			context.Note("algae samples observed host=" + HasLiquid(readings[0], 2) + "; member=" + HasLiquid(readings[1], 2)
				+ "; host body=" + Raw(readings[2]) + "; member body=" + Raw(readings[3]));
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			await Task.WhenAll(
				context.RecipeAsync("stage-bind", cleanup.Token, ("bind", "ragdoll"), ("action", "up")),
				context.MemberRecipeAsync("stage-bind", cleanup.Token, ("bind", "ragdoll"), ("action", "up"))).ConfigureAwait(false);
		}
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

	private static bool HasLiquid(JsonElement? state, int liquid) =>
		state is { ValueKind: JsonValueKind.Object } objectState
		&& objectState.TryGetProperty("frames", out var frames)
		&& frames.ValueKind == JsonValueKind.Array
		&& frames.EnumerateArray().Any(frame => frame.ValueKind == JsonValueKind.String
			&& frame.GetString()!.Split(' ', StringSplitOptions.RemoveEmptyEntries).ElementAtOrDefault(1) == liquid.ToString(CultureInfo.InvariantCulture));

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
