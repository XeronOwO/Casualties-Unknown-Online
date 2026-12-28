using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Exercise the shared teammate menu through the visible nameplate or direction marker.</summary>
internal static class TeammateBackpack
{
	internal static async Task UseAsync(CaseContext context, string viewer, string ownerId, bool denied, CancellationToken token)
	{
		var session = context.Session;
		var control = $"menu.member.open_backpack.{ulong.Parse(ownerId, CultureInfo.InvariantCulture):X}";
		async Task Gesture(string mode)
		{
			var result = await session.RecipeAtAsync(viewer, "teammate-menu",
				new Dictionary<string, string> { ["mode"] = mode, ["peer"] = ownerId }, token).ConfigureAwait(false);
			if (result is not { } reading || !SessionDriver.StateTrue(reading, "ok"))
			{
				throw new AssertionException("teammate menu " + mode + " failed: " + result);
			}
			context.Read("teammate menu " + mode, reading);
		}

		await Gesture("open");
		var state = await session.WaitUntilAsync(viewer,
			row => HasMenu(row) && (denied || HasControl(row, control)), TimeSpan.FromSeconds(8), token).ConfigureAwait(false);
		if (!HasMenu(state) || HasControl(state, control) == denied)
		{
			throw new AssertionException($"unexpected teammate actions for {control}, denied={denied}: {state}");
		}

		if (denied)
		{
			await Gesture("dismiss");
		}
		else
		{
			await session.ActionAsync(viewer, "click", token, ("-Control", control)).ConfigureAwait(false);
		}

		var after = await session.WaitUntilAsync(viewer, row => !HasMenu(row), TimeSpan.FromSeconds(5), token).ConfigureAwait(false);
		if (HasMenu(after))
		{
			throw new AssertionException("the teammate menu stayed open: " + after);
		}
	}

	private static bool HasMenu(JsonElement row) =>
		row.TryGetProperty("controls", out var controls) && controls.ValueKind == JsonValueKind.Array
		&& controls.EnumerateArray().Any(control => control.GetString()?.StartsWith("menu.", StringComparison.Ordinal) == true);

	private static bool HasControl(JsonElement row, string id) =>
		row.TryGetProperty("controls", out var controls) && controls.ValueKind == JsonValueKind.Array
		&& controls.EnumerateArray().Any(control => control.GetString() == id);
}
