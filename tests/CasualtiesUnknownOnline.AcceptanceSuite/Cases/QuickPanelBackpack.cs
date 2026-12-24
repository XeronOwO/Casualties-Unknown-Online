using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Exercise the teammate action through Quick Actions on an isolated default profile.</summary>
internal static class QuickPanelBackpack
{
	private const string Close = "quick.close";

	internal static async Task UseAsync(CaseContext context, string viewer, string ownerId, bool denied, CancellationToken token)
	{
		var session = context.Session;
		var control = $"quick.member.open_backpack.{ulong.Parse(ownerId, CultureInfo.InvariantCulture):X}";
		async Task StageAsync(bool down, CancellationToken ct)
		{
			var args = new Dictionary<string, string> { ["key"] = "F6", ["down"] = down ? "1" : "0" };
			var key = await session.RecipeAtAsync(viewer, "virtual-key", args, ct).ConfigureAwait(false);
			if (key is not { } result || !SessionDriver.StateTrue(result, "ok") || !SessionDriver.StateTrue(result, "installed"))
			{
				throw new AssertionException("could not stage the quick panel key: " + key);
			}
		}

		var state = await session.ActionAsync(viewer, "state", token).ConfigureAwait(false);
		if (SessionDriver.StateTrue(state, "windowVisible") || HasControl(state, Close))
		{
			throw new AssertionException("close the online window and quick panel before the backpack action: " + state);
		}

		try
		{
			await StageAsync(true, token).ConfigureAwait(false);
			state = await session.WaitUntilAsync(viewer, row => HasControl(row, Close), TimeSpan.FromSeconds(8), token).ConfigureAwait(false);
		}
		finally
		{
			using var release = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			await StageAsync(false, release.Token).ConfigureAwait(false);
		}

		if (!HasControl(state, Close))
		{
			throw new AssertionException("F6 did not open the quick panel: " + state);
		}

		if (!denied && !HasControl(state, control))
		{
			state = await session.WaitUntilAsync(viewer, row => HasControl(row, control), TimeSpan.FromSeconds(8), token).ConfigureAwait(false);
		}

		context.Read(denied ? "quick panel under deny" : "quick panel before opening the backpack", state);
		if (!HasControl(state, Close) || HasControl(state, control) == denied)
		{
			throw new AssertionException($"unexpected quick panel actions for {control}, denied={denied}: {state}");
		}

		var click = await session.ActionAsync(viewer, "click", token, ("-Control", denied ? Close : control)).ConfigureAwait(false);
		if (!SessionDriver.StateTrue(click, "ok"))
		{
			throw new AssertionException("quick panel action refused: " + click);
		}

		var after = await session.WaitUntilAsync(viewer, row => !HasControl(row, Close), TimeSpan.FromSeconds(5), token).ConfigureAwait(false);
		if (HasControl(after, Close))
		{
			throw new AssertionException("the quick panel did not close after the action: " + after);
		}
	}

	private static bool HasControl(JsonElement row, string id) =>
		row.TryGetProperty("controls", out var controls) && controls.ValueKind == JsonValueKind.Array
		&& controls.EnumerateArray().Any(control => control.GetString() == id);
}
