using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal static class GroundCensus
{
	internal static async Task CheckPairAsync(CaseContext context, string step, CancellationToken token)
	{
		var watch = Stopwatch.StartNew();
		using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(350));
		JsonElement?[] pair;
		do
		{
			pair = await Task.WhenAll(context.RecipeAsync("ground-census", token), context.MemberRecipeAsync("ground-census", token));
			if (pair.All(s => s is { } row && row.TryGetProperty("ready", out var ready) && ready.GetBoolean()
				&& row.GetProperty("count").GetInt32() > 0 && row.GetProperty("missing").GetInt32() == 0
				&& row.GetProperty("duplicate").GetInt32() == 0 && row.GetProperty("unknown").GetInt32() == 0)
				&& pair[0]!.Value.GetProperty("fingerprint").GetString() == pair[1]!.Value.GetProperty("fingerprint").GetString())
			{
				context.Read("host " + step, pair[0]);
				context.Read("guest " + step, pair[1]);
				return;
			}
		} while (watch.Elapsed < TimeSpan.FromSeconds(15) && await timer.WaitForNextTickAsync(token));
		throw new AssertionException($"{step} did not settle {pair[0]} {pair[1]}");
	}
}
