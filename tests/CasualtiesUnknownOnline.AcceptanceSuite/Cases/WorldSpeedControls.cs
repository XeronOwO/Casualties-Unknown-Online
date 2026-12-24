using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Change the host rule through the console and wait for the member's announcement.</summary>
internal static class WorldSpeedControls
{
	internal static async Task<string> CurrentPermissionAsync(CaseContext context, CancellationToken token)
	{
		var host = await context.RecipeAsync("host-rules-read", token).ConfigureAwait(false);
		return Permission(host) ?? throw new AssertionException("missing host speed permission: " + host);
	}

	internal static async Task SetPermissionAsync(CaseContext context, string value, CancellationToken token)
	{
		var command = "/gamerule manualWorldSpeedPermission " + value;
		var answer = await context.Session.ActionAsync(context.Session.HostUrl, "console", token, ("-Text", command)).ConfigureAwait(false);
		if (!answer.TryGetProperty("applied", out var applied) || applied.ValueKind != JsonValueKind.True)
		{
			throw new AssertionException("the console refused " + command + ": " + answer);
		}

		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
		var deadline = Stopwatch.StartNew();
		JsonElement? last;
		do
		{
			last = await context.MemberRecipeAsync("host-rules-read", token).ConfigureAwait(false);
			if (Permission(last) == value)
			{
				context.Note("member confirmed manualWorldSpeedPermission=" + value);
				return;
			}
		}
		while (deadline.Elapsed < TimeSpan.FromSeconds(8) && await tick.WaitForNextTickAsync(token).ConfigureAwait(false));

		throw new AssertionException("member did not receive manualWorldSpeedPermission=" + value + ": " + last);
	}

	private static string? Permission(JsonElement? reading) =>
		reading is { ValueKind: JsonValueKind.Object } state && state.TryGetProperty("manualWorldSpeedPermission", out var permission)
			? permission.GetString()
			: null;
}
