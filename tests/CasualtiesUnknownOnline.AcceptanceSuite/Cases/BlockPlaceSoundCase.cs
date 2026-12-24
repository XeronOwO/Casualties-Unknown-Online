using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// Place scrap through native item use and verify one local sound and one remote replay.
/// </summary>
internal sealed class BlockPlaceSoundCase : AcceptanceCase
{
	public override string Name => "block-place-sound";

	/// <summary>The placed item and whatever the row's own grant left in the hand.</summary>
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands;

	public override CaseCost Cost => CaseCost.InRun;


	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.WaitForCustodyAsync(cancellationToken).ConfigureAwait(false);

		await context.ClearBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.ClearMemberBodyAsync(cancellationToken).ConfigureAwait(false);

		var provided = await context.RecipeAsync("item-provide", cancellationToken, ("type", "scrapmetal"), ("mode", "create")).ConfigureAwait(false);
		context.Read("provided", provided);
		Require(Boolean(provided, "ok") == true, "the host could not be given metal scrap: " + Raw(provided));

		try
		{
			await RecordAsync(context, "start", cancellationToken).ConfigureAwait(false);

			// The native placement ray reaches the floor when aimed down.
			var placed = await context.RecipeAsync("item-use", cancellationToken,
				("type", "scrapmetal"),
				("aim-x", "0"),
				("aim-y", "-1")).ConfigureAwait(false);
			context.Read("host placed", placed);
			Require(Boolean(placed, "ok") == true, "the host could not place the scrap: " + Raw(placed));

			var deadline = Stopwatch.StartNew();
			using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
			JsonElement?[] heard;
			do
			{
				heard = await RecordAsync(context, "read", cancellationToken).ConfigureAwait(false);
				if (heard.All(reading => CountPlacements(reading) > 0))
				{
					break;
				}
			}
			while (deadline.Elapsed < TimeSpan.FromSeconds(8) && await tick.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));

			context.Read("host heard", heard[0]);
			context.Read("member heard", heard[1]);
			Require(CountPlacements(heard[0]) == 1 && CountPlacements(heard[1]) == 1,
				"expected one placement sound per client, host " + Raw(heard[0]) + ", member " + Raw(heard[1]));
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			await RecordAsync(context, "stop", cleanup.Token).ConfigureAwait(false);
		}
	}

	private static Task<JsonElement?[]> RecordAsync(CaseContext context, string mode, CancellationToken token) =>
		Task.WhenAll(
			context.RecipeAsync("sound-log", token, ("mode", mode), ("match", "scrapmetal")),
			context.MemberRecipeAsync("sound-log", token, ("mode", mode), ("match", "scrapmetal")));

	private static int CountPlacements(JsonElement? reading) =>
		Text(reading, "line").Split('|', ';').Count(clip => clip.StartsWith("scrapmetal@", StringComparison.Ordinal));

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	private static bool? Boolean(JsonElement? reading, string property)
	{
		if (reading is not { ValueKind: JsonValueKind.Object } element || !element.TryGetProperty(property, out var value))
		{
			return null;
		}

		return value.ValueKind switch
		{
			JsonValueKind.True => true,
			JsonValueKind.False => false,
			_ => null,
		};
	}

	private static string Text(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
			? value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.GetRawText()
			: string.Empty;

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
