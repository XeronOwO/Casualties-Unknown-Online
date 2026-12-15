using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Compare the native branch with a remote death and a restored zero-health projection in the same frame.</summary>
internal sealed class CrystalShatterCase : AcceptanceCase
{
	public override string Name => "crystal-shatter";

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.WaitForHostBodyAsync(cancellationToken);
		await context.WaitForMemberBodyAsync(cancellationToken);
		var results = await Task.WhenAll(context.RecipeAsync("crystal-shatter", cancellationToken),
			context.MemberRecipeAsync("crystal-shatter", cancellationToken));
		context.Read("host destruction", results[0]);
		context.Read("member destruction", results[1]);
		foreach (var result in results)
		{
			if (result is not { } reading || !reading.GetProperty("ok").GetBoolean()
				|| !Matches(reading, "native", 1, 1) || !Matches(reading, "remote", 1, 1)
				|| !Matches(reading, "ordinary", 1, 0) || !Matches(reading, "restored", 0, 0))
			{
				throw new AssertionException("Incorrect destruction particles, tint or sound. " + result);
			}
		}
	}

	private static bool Matches(JsonElement result, string name, int common, int crystal)
	{
		var row = result.GetProperty(name);
		return row.GetProperty("destroyed").GetBoolean() && row.GetProperty("standard").GetInt32() == common
			&& row.GetProperty("special").GetInt32() == crystal && row.GetProperty("tinted").GetInt32() == crystal
			&& row.GetProperty("sounds").GetInt32() == crystal;
	}
}
