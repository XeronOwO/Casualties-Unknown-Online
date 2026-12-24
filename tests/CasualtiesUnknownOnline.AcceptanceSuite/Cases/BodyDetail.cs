using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Save paired scene details only during a visual review, leaving the normal suite cost unchanged.</summary>
internal static class BodyDetail
{
	internal static bool Enabled => Environment.GetEnvironmentVariable("CUO_BODY_DETAIL") == "1";

	internal static async Task CaptureAsync(CaseContext context, string phase, bool? ownerIsMember, CancellationToken token)
	{
		if (!Enabled)
		{
			return;
		}

		var views = await Task.WhenAll(
			context.RecipeAsync("body-detail", token, ("phase", phase), ("subject", Subject(ownerIsMember, false))),
			context.MemberRecipeAsync("body-detail", token, ("phase", phase), ("subject", Subject(ownerIsMember, true)))).ConfigureAwait(false);
		Record(context, phase, "host", views[0]);
		Record(context, phase, "member", views[1]);
	}

	private static string Subject(bool? ownerIsMember, bool member)
	{
		if (ownerIsMember is null)
		{
			return "pair";
		}

		return ownerIsMember == member ? "self" : "peer";
	}

	private static void Record(CaseContext context, string phase, string side, JsonElement? response)
	{
		if (response is not { ValueKind: JsonValueKind.Object } view
			|| !view.TryGetProperty("name", out var file)
			|| string.IsNullOrEmpty(file.GetString()))
		{
			throw new AssertionException($"Missing {phase} detail on {side}: {response}");
		}

		context.Read($"body-details/{side}/{phase}", view);
	}
}
