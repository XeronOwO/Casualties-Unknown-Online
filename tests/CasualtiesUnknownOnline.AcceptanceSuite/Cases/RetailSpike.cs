using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class RetailSpike(CaseContext context)
{
	private string _site = "";

	internal async Task TriggerAndRemoveAsync(CancellationToken token)
	{
		var sites = await PairAsync("find", token);
		_site = Sites(sites[0]).Intersect(Sites(sites[1])).Order(StringComparer.Ordinal).FirstOrDefault()
			?? throw new AssertionException("no common generated spike with intact support");
		await PairAsync("arm", token);
		context.Read("guest loose copy left the spike armed", await ReadAsync(true, "guest-contact", token));
		await ReadAsync(false, "fire", token);
		await ObserveAsync("live", row => row.GetProperty("spent").GetBoolean() && row.GetProperty("standing").GetBoolean()
			&& row.GetProperty("count").GetInt32() == 1 && row.GetProperty("plays").GetInt32() == 1, token);
		await ReadAsync(false, "remove", token);
		await ObserveAsync("removed", Gone, token);
		await GroundCensus.CheckPairAsync(context, "spike drops", token);
		await PairAsync("arm", token);

		static IEnumerable<string> Sites(JsonElement state) => state.GetProperty("sites").EnumerateArray().Select(row => row.GetString()!);
	}

	internal Task CheckRestoredAsync(CancellationToken token) => ObserveAsync("restored", row => Gone(row) && row.GetProperty("plays").GetInt32() == 0, token);
	internal Task StopAsync(CancellationToken token) => PairAsync("stop", token);
	private static bool Gone(JsonElement row) => !row.GetProperty("standing").GetBoolean() && row.GetProperty("count").GetInt32() == 0;

	private async Task ObserveAsync(string step, Func<JsonElement, bool> done, CancellationToken token)
	{
		var watch = Stopwatch.StartNew();
		using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(300));
		JsonElement[] pair;
		do
		{
			pair = await PairAsync("read", token);
			if (pair.All(done))
			{
				break;
			}
		} while (watch.Elapsed < TimeSpan.FromSeconds(10) && await timer.WaitForNextTickAsync(token));
		context.Read("host spike " + step, pair[0]);
		context.Read("guest spike " + step, pair[1]);
		if (!pair.All(done))
		{
			throw new AssertionException($"spike {step} {pair[0]} {pair[1]}");
		}
	}

	private Task<JsonElement[]> PairAsync(string mode, CancellationToken token) => Task.WhenAll(ReadAsync(false, mode, token), ReadAsync(true, mode, token));

	private async Task<JsonElement> ReadAsync(bool member, string mode, CancellationToken token)
	{
		(string, string)[] args = [("mode", mode), ("site", _site)];
		var row = member ? await context.MemberRecipeAsync("retail-spike", token, args) : await context.RecipeAsync("retail-spike", token, args);
		if (row is not { } value || !value.TryGetProperty("ok", out var ok) || !ok.GetBoolean())
		{
			throw new AssertionException($"spike {mode} {row}");
		}
		return value;
	}
}
