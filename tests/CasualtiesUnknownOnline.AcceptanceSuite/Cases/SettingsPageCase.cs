using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The Preferences page is where the key bindings live: the window switches to it, the state names
/// the page, and the active content area carries the rows the player reads. The assertion is structural
/// (the page rendered its controls), not a copy of any label — the labels belong to the localization
/// files and a case that quoted them would fail on a wording change.
/// </summary>
internal sealed class SettingsPageCase : AcceptanceCase
{
	public override string Name => "settings-page";

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.Session.CloseWindowAsync(context.Session.HostUrl, cancellationToken).ConfigureAwait(false);
		var bind = await context.RecipeAsync("keybind-read", cancellationToken, ("action", "up")).ConfigureAwait(false);
		context.Read("keybind", bind);
		Require(Boolean(bind, "ok") && bind!.Value.GetProperty("bind").GetString() is not (null or "" or "None"),
			"the game's upward movement is unbound: " + bind);
		try
		{
			var down = await context.RecipeAsync("stage-bind", cancellationToken, ("bind", "up"), ("action", "down")).ConfigureAwait(false);
			Require(StagedKey.Matches(down, down: true) && down!.Value.GetProperty("key").GetString() == bind!.Value.GetProperty("bind").GetString(),
				"could not hold the game's upward movement key: " + down);
			await CheckDirectionAsync(context, false, 1, "before opening settings", cancellationToken).ConfigureAwait(false);
			await context.Session.ActionAsync(context.Session.HostUrl, "open-window", cancellationToken).ConfigureAwait(false);
			await context.Session.WaitUntilAsync(context.Session.HostUrl, s => Boolean(s, "windowVisible"), TimeSpan.FromSeconds(5), cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			var up = await context.RecipeAsync("stage-bind", cleanup.Token, ("bind", "up"), ("action", "up")).ConfigureAwait(false);
			Require(StagedKey.Matches(up, down: false), "the upward movement key did not release: " + up);
		}

		try
		{
			await CheckDirectionAsync(context, true, 0, "after releasing the key inside the window", cancellationToken).ConfigureAwait(false);
			await context.Session.ActionAsync(context.Session.HostUrl, "click", cancellationToken, ("-Control", "tab.preferences")).ConfigureAwait(false);

			var state = await context.Session
				.WaitUntilAsync(context.Session.HostUrl, candidate => Page(candidate).Contains("Preference", StringComparison.OrdinalIgnoreCase), TimeSpan.FromSeconds(5), cancellationToken)
				.ConfigureAwait(false);
			context.Read("state", state);
			Require(Page(state).Contains("Preference", StringComparison.OrdinalIgnoreCase), "the preferences page did not open (page: '" + Page(state) + "')");

			var labels = await context.ActivePageLabelsAsync(cancellationToken).ConfigureAwait(false);
			context.Note($"active preference labels sampled: {labels.Length}");
			Require(labels.Length >= 10, $"the preferences page drew only {labels.Length} active text nodes");
			await CheckOptionalSearchAsync(context, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			await context.Session.CloseWindowAsync(context.Session.HostUrl, cleanup.Token).ConfigureAwait(false);
		}

		await CheckDirectionAsync(context, false, 0, "after closing settings", cancellationToken).ConfigureAwait(false);
	}

	private static async Task CheckOptionalSearchAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		var host = session.HostUrl;
		var guest = session.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		Task<JsonElement> Read(string url, CancellationToken ct, string action = "read") =>
			fixture.ReadAsync(url, "pinyin-setting", ct, ("action", action));
		var before = await Read(host, token);
		if (!Boolean(before, "installed"))
		{
			context.Note("Optional pinyin plugin absent on host.");
			return;
		}
		var other = await Read(guest, token);
		await session.ActionAsync(host, "click", token, ("-Control", "tab.mods"));
		var initial = Boolean(before, "enabled");
		async Task<JsonElement> Wait(bool expected, CancellationToken ct) =>
			await RemoteInventoryFixture.UntilAsync(() => Read(host, ct),
				row => Boolean(row, "visible") && Boolean(row, "saved") && Boolean(row, "separate")
					&& Boolean(row, "enabled") == expected, "pinyin checkbox and standalone file", ct);
		context.Read("search preference", await Wait(initial, token));
		try
		{
			await Read(host, token, "toggle");
			context.Read("changed preference", await Wait(!initial, token));
			await Read(host, token, "open-native");
			await RemoteInventoryFixture.UntilAsync(() => Read(host, token), r => Boolean(r, "nativeOpen")
				&& Boolean(r, "enabled") != initial, "native settings open", token);
			var reset = await Read(host, token, "reset-native");
			Require(Boolean(reset, "reset") && Boolean(reset, "enabled") != initial && Boolean(reset, "saved"),
				"native defaults changed a mod preference");
			context.Read("after native reset and reapply", await Wait(!initial, token));
			if (Boolean(other, "installed"))
			{
				var member = await Read(guest, token);
				context.Read("independent member", member);
				Require(Boolean(member, "enabled") == Boolean(other, "enabled") && Boolean(member, "separate")
					&& Boolean(member, "saved"), "host search preference changed the member");
			}
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(8));
			if (Boolean(await Read(host, cleanup.Token), "enabled") != initial)
			{
				await Read(host, cleanup.Token, "toggle");
			}
			context.Read("restored preference", await Wait(initial, cleanup.Token));
		}
	}

	private static async Task CheckDirectionAsync(CaseContext context, bool modal, int moveY, string phase, CancellationToken cancellationToken)
	{
		JsonElement? motion = null;
		using var poll = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
		for (var sample = 0; sample < 12; sample++)
		{
			await poll.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false);
			motion = await context.RecipeAsync("body-motion", cancellationToken).ConfigureAwait(false);
			if (Boolean(motion, "ok") && motion!.Value.GetProperty("modal").GetString() == (modal ? "true" : "false")
				&& motion.Value.GetProperty("moveY").GetDouble() == moveY)
			{
				context.Read(phase, motion);
				return;
			}
		}

		throw new AssertionException($"expected moveY={moveY}, modal={modal} {phase}, got {motion}");
	}

	private static string Page(JsonElement state) =>
		state is { ValueKind: JsonValueKind.Object } element
			&& element.TryGetProperty("page", out var page)
			&& page.ValueKind == JsonValueKind.String
			? page.GetString() ?? ""
			: "";

	private static bool Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.True;

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
