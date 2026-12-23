using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Replay the blocked entrance from report 18 and compare both real searches with the settled ground.</summary>
internal sealed class LandingReplayProbe(CaseContext context) : IAsyncDisposable
{
	private const string Recipe = "layer-landing-replay";
	private const string Baseline = "1B5A616FE140ADA4C036559B52B42AEF";
	private readonly HashSet<string> _declared = [];

	public async Task ArmAsync(CancellationToken token)
	{
		foreach (var url in new[] { context.Session.HostUrl, context.Session.MemberUrl })
		{
			var declaration = await context.Session.ActionAsync(url, "declare", token, ("-Declare", Recipe));
			if (!declaration.TryGetProperty("declared", out var loaded) || !loaded.GetBoolean())
			{
				throw new AssertionException("the landing replay probe did not load: " + declaration);
			}

			_declared.Add(url);
			var host = url == context.Session.HostUrl;
			var reading = await ReadAsync(url, host ? "arm" : "observe", token);
			if (reading.GetProperty("armed").GetBoolean() != host)
			{
				throw new AssertionException("only the host should supply the generation state: " + reading);
			}
		}
	}

	public async Task CompareAsync(CancellationToken token)
	{
		var actual = await Task.WhenAll(ReadAsync(context.Session.HostUrl, "read", token), ReadAsync(context.Session.MemberUrl, "read", token));
		var settled = await Task.WhenAll(
			context.RecipeAsync("layer-landing-census", token, ("firstDistance", "0"), ("lastDistance", "12")),
			context.MemberRecipeAsync("layer-landing-census", token, ("firstDistance", "0"), ("lastDistance", "12")));
		context.Read("host landing search during generation", actual[0]);
		context.Read("guest landing search during generation", actual[1]);
		context.Read("host settled entrance", settled[0]);
		context.Read("guest settled entrance", settled[1]);
		if (actual[0].GetProperty("captured").GetString() != Baseline || actual[1].GetProperty("captured").GetString() != "")
		{
			throw new AssertionException("the regression baseline must come from the host's capture alone");
		}

		for (var i = 0; i < actual.Length; i++)
		{
			if (settled[i] is not { } census || !MatchesEntrance(actual[i], census))
			{
				throw new AssertionException($"peer {i} missed the replayed entrance: search {actual[i]} settled {settled[i]}");
			}
		}
	}

	internal static bool MatchesEntrance(JsonElement search, JsonElement census) =>
		search.GetProperty("searches").GetInt32() == 1
		&& census.TryGetProperty("candidate", out var candidate) && candidate.ValueKind == JsonValueKind.Object
		&& census.GetProperty("depth").GetInt32() == 9 && census.GetProperty("boundaryY").GetInt32() == 479
		&& candidate.GetProperty("x").GetInt32() == 4 && candidate.GetProperty("row").GetInt32() == 476
		&& search.GetProperty("x") is { ValueKind: JsonValueKind.Number } x && x.GetInt32() == 4
		&& search.GetProperty("row").GetInt32() == 476
		&& Math.Abs(search.GetProperty("feet").GetDouble() - candidate.GetProperty("feet").GetDouble()) < 0.01;

	public async ValueTask DisposeAsync()
	{
		using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
		await Task.WhenAll(_declared.Select(url => ReadAsync(url, "stop", cleanup.Token)));
	}

	private async Task<JsonElement> ReadAsync(string url, string mode, CancellationToken token)
	{
		var result = url == context.Session.HostUrl
			? await context.RecipeAsync(Recipe, token, ("mode", mode), ("state", Baseline))
			: await context.MemberRecipeAsync(Recipe, token, ("mode", mode), ("state", "unused"));
		return result is { } reading && reading.TryGetProperty("ok", out var ok) && ok.GetBoolean()
			? reading : throw new AssertionException($"landing replay {mode} failed: {result}");
	}
}
