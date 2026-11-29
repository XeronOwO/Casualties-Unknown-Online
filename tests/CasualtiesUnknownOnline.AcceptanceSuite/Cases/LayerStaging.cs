using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal static class LayerStaging
{
	internal static async Task LeaveEndingLabAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var world = await context.RecipeAsync("last-layer-read", cancellationToken).ConfigureAwait(false);
		if (world is not { ValueKind: JsonValueKind.Object } reading
			|| !reading.TryGetProperty("endLab", out var lab) || lab.ValueKind != JsonValueKind.True)
		{
			return;
		}

		// The lab's scene objects survive a synthetic depth write. Start a clean world before staging an earlier layer.
		context.Note("the previous world still holds the ending lab; returning through the main menu");
		context.Note(await context.Session.RestartRunAsync(cancellationToken).ConfigureAwait(false));
		var (_, member) = await context.Session.ReadCaseWorldAsync(cancellationToken).ConfigureAwait(false);
		if (member is null)
		{
			throw new AssertionException("the fresh world did not have a joined guest");
		}
		context.UseMember(member);
	}
}
