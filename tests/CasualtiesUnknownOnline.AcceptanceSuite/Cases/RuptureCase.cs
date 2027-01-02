using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class RuptureCase : AcceptanceCase
{
	public override string Name => "building-rupture";
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		var results = await Task.WhenAll(context.RecipeAsync(Name, token), context.MemberRecipeAsync(Name, token));
		context.Read("host rupture", results[0]);
		context.Read("member rupture", results[1]);
		for (var index = 0; index < results.Length; index++)
		{
			if (results[index] is not { } data || !data.GetProperty("ok").GetBoolean()
				|| !Matches(data, "projected", 0, 0, 0) || !Matches(data, "edge", 0, 0, 0)
				|| !Matches(data, "hit", -8, 10, index == 0 ? 7 : 0))
			{
				throw new AssertionException("Unexpected building rupture or liquid write. " + results[index]);
			}
		}
	}

	private static bool Matches(JsonElement data, string mode, int cold, int dirt, int liquid)
	{
		var row = data.GetProperty(mode);
		return row.GetProperty("correct").GetBoolean()
			&& Math.Abs(row.GetProperty("temperature").GetDouble() - cold) < 0.01
			&& Math.Abs(row.GetProperty("dirtyness").GetDouble() - dirt) < 0.01
			&& row.GetProperty("liquid").GetInt32() == liquid;
	}
}
