using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal static class LayerStaging
{
	internal static async Task LeaveEndingLabAsync(CaseContext context, CancellationToken cancellationToken, bool includeCargoLayer = false)
	{
		var world = await context.RecipeAsync("last-layer-read", cancellationToken).ConfigureAwait(false);
		if (world is not { ValueKind: JsonValueKind.Object } reading || !reading.TryGetProperty("layer", out var layer))
		{
			throw new AssertionException("could not identify the current layer: " + world);
		}

		var lab = reading.TryGetProperty("endLab", out var active) && active.ValueKind == JsonValueKind.True;
		if (!lab && !(includeCargoLayer && layer.GetInt32() == 10))
		{
			return;
		}

		// The lab persists across synthetic depth writes. The cargo descent can leave both bodies inside the bottom terrain.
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
