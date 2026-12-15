using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal static class LayerStaging
{
	internal static async Task EnsureTraderAsync(CaseContext context, CancellationToken token)
	{
		if (await CensusAsync() > 0)
		{
			return;
		}

		context.Note("No trader generated on either peer. Starting a fresh run with the native trader chance at 100%.");
		context.Note(await context.Session.StartFreshRunAsync(token, guaranteeTrader: true));
		await context.WaitForCustodyAsync(token);
		if (await CensusAsync() == 0)
		{
			throw new AssertionException("no trader generated at 100% trader chance");
		}

		async Task<int> CensusAsync()
		{
			var pair = await Task.WhenAll(context.RecipeAsync("trader-use", token, ("mode", "census")),
				context.MemberRecipeAsync("trader-use", token, ("mode", "census")));
			if (pair[0] is not { } host || pair[1] is not { } guest || !host.TryGetProperty("count", out var count)
				|| !guest.TryGetProperty("count", out var other) || count.GetInt32() != other.GetInt32())
			{
				throw new AssertionException($"trader census failed or diverged: host={pair[0]} guest={pair[1]}");
			}
			return count.GetInt32();
		}
	}

	internal static async Task LeaveEndingLabAsync(CaseContext context, CancellationToken cancellationToken, bool includeCargoLayer = false)
	{
		var world = await context.RecipeAsync("last-layer-read", cancellationToken).ConfigureAwait(false);
		if (world is not { ValueKind: JsonValueKind.Object } reading || !reading.TryGetProperty("layer", out var layer))
		{
			throw new AssertionException("could not identify the current layer: " + world);
		}

		var lab = reading.TryGetProperty("endLab", out var active) && active.ValueKind == JsonValueKind.True;
		if (!lab && !(includeCargoLayer && layer.GetInt32() is 9 or 10))
		{
			return;
		}

		// A partial Heart cutscene can still move the body at depth nine. Descent can leave both bodies inside the bottom terrain.
		context.Note($"leaving depth {layer} through the main menu before staging the next scene");
		context.Note(await context.Session.RestartRunAsync(cancellationToken).ConfigureAwait(false));
		var (_, member) = await context.Session.ReadCaseWorldAsync(cancellationToken).ConfigureAwait(false);
		if (member is null)
		{
			throw new AssertionException("the fresh world did not have a joined guest");
		}
		context.UseMember(member);
	}
}
