using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>A released virtual key still answers the game. Its held value tells us whether it is down.</summary>
internal static class StagedKey
{
	/// <summary>Stage one key at a time. A release cancels a pending edge, so first wait for a game query.</summary>
	internal static async Task PressBindAsync(CaseContext context, bool hostSide, string bind, CancellationToken cancellationToken)
	{
		Task<JsonElement?> StageAsync(string action, CancellationToken token) =>
			hostSide
				? context.RecipeAsync("stage-bind", token, ("bind", bind), ("action", action))
				: context.MemberRecipeAsync("stage-bind", token, ("bind", bind), ("action", action));

		var client = hostSide ? "host" : "member";
		var before = await StageAsync("read", cancellationToken).ConfigureAwait(false);
		var start = DownCount(before);
		try
		{
			var down = await StageAsync("down", cancellationToken).ConfigureAwait(false);
			if (!Matches(down, down: true))
			{
				throw new AssertionException($"{client} did not hold {bind}: {down}");
			}

			var wait = Stopwatch.StartNew();
			using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(60));
			do
			{
				var reading = await StageAsync("read", cancellationToken).ConfigureAwait(false);
				if (DownCount(reading) > start)
				{
					context.Note($"{client} read {bind} after {wait.ElapsedMilliseconds} ms");
					return;
				}
			}
			while (wait.Elapsed < TimeSpan.FromSeconds(3) && await tick.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));

			throw new AssertionException($"{client} did not read the staged {bind} key: {down}");
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			var up = await StageAsync("up", cleanup.Token).ConfigureAwait(false);
			if (!Matches(up, down: false))
			{
				throw new AssertionException($"{client} did not release {bind}: {up}");
			}
		}
	}

	private static int DownCount(JsonElement? reading) =>
		reading is { ValueKind: JsonValueKind.Object } result && result.TryGetProperty("keyDownAnswers", out var answers)
			? answers.GetInt32()
			: throw new AssertionException("no key input count: " + reading);

	internal static bool Matches(JsonElement? response, bool down) =>
		response is { ValueKind: JsonValueKind.Object } result
		&& result.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True
		&& result.TryGetProperty("answered", out var answered) && answered.ValueKind == JsonValueKind.True
		&& result.TryGetProperty("held", out var held) && held.ValueKind == (down ? JsonValueKind.True : JsonValueKind.False);
}
