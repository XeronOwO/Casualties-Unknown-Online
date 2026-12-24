using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The Worlds page is the save surface: the window opens on it, the retention line states the
/// ceiling, and each run the archive knows is listed with its save points.
///
/// The player's path is the reading: ask the game for a save, wait for the cut to land, open the
/// page and read the rows it draws. A page that greets the eye with the right words but lists no
/// run is not the page the claim is about, so the row is red until a save point it just made is
/// named there (2026-11-24: the older row matched the label text alone, and a batch with an empty
/// archive passed it while the player saw no run at all).
/// </summary>
internal sealed class WorldsPageCase : AcceptanceCase
{
	private static readonly Regex Retention = new(@"(?:保留最新\s*|Keeps the newest )(\d+)\s*(?:份备份|backup\(s\))", RegexOptions.CultureInvariant);

	private static readonly Regex SavePoints = new(@"(\d+)\s*(?:个存档点|save point\(s\))", RegexOptions.CultureInvariant);

	public override string Name => "worlds-page";

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		// The archive only lists what the game has cut, so the row takes its own cut first.
		var save = await context.Session
			.ActionAsync(context.Session.HostUrl, "console", cancellationToken, ("-Text", "/save"))
			.ConfigureAwait(false);
		context.Read("save", save);

		await context.Session
			.ActionAsync(context.Session.HostUrl, "open-window", cancellationToken)
			.ConfigureAwait(false);
		try
		{
			var menu = await context.Session.WaitUntilAsync(context.Session.HostUrl, HasWorldsTab, TimeSpan.FromSeconds(5), cancellationToken)
				.ConfigureAwait(false);
			Require(HasWorldsTab(menu), "the open window did not expose the Worlds tab");
			await context.Session.ActionAsync(context.Session.HostUrl, "click", cancellationToken, ("-Control", "tab.worlds"))
				.ConfigureAwait(false);

			var state = await context.Session.WaitUntilAsync(context.Session.HostUrl, IsWorldsPage, TimeSpan.FromSeconds(5), cancellationToken)
				.ConfigureAwait(false);
			context.Read("state", state);
			Require(IsWorldsPage(state), "the Worlds page did not open");

			using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
			var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(20);
			string text;
			var points = 0;
			do
			{
				var labels = await context.ActivePageLabelsAsync(cancellationToken).ConfigureAwait(false);
				text = string.Join(Environment.NewLine, labels);
				var match = SavePoints.Match(text);
				if (match.Success && int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out points) && points >= 1)
				{
					break;
				}
			}
			while (DateTime.UtcNow < deadline && await tick.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));

			Require(points >= 1, "the worlds page names no save point after the run took one: " + Tail(text));
			var retention = Retention.Match(text);
			Require(retention.Success, "the retention line is missing its ceiling: " + Tail(text));
			Require(
				int.TryParse(retention.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var kept) && kept >= 1,
				"the retention line names no positive number of backups: " + retention.Value);
			context.Note("the page names " + points.ToString(CultureInfo.InvariantCulture) + " save point(s) and keeps "
				+ retention.Groups[1].Value + " backup(s) per world");
		}
		finally
		{
			await context.Session.CloseWindowAsync(context.Session.HostUrl, cancellationToken).ConfigureAwait(false);
		}
	}

	private static string Tail(string text) =>
		text.Length <= 400 ? text : "…" + text.Substring(text.Length - 400);

	private static bool HasWorldsTab(JsonElement state) =>
		SessionDriver.StateTrue(state, "windowVisible")
		&& state.TryGetProperty("controls", out var controls) && controls.ValueKind == JsonValueKind.Array
		&& controls.EnumerateArray().Any(control => control.GetString() == "tab.worlds");

	private static bool IsWorldsPage(JsonElement state) =>
		SessionDriver.StateTrue(state, "windowVisible")
		&& state.TryGetProperty("page", out var page) && page.ValueKind == JsonValueKind.String
		&& page.GetString() == "Worlds";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
