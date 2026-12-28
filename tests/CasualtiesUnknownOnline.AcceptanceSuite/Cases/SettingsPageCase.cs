using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Check native tab navigation, local mod editors and keyboard ownership in the online window.</summary>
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
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			await context.Session.CloseWindowAsync(context.Session.HostUrl, cleanup.Token).ConfigureAwait(false);
		}

		await CheckDirectionAsync(context, false, 0, "after closing settings", cancellationToken).ConfigureAwait(false);
		await CheckCatalogAsync(context, cancellationToken);
	}

	private static async Task CheckCatalogAsync(CaseContext context, CancellationToken token)
	{
		var host = context.Session.HostUrl;
		var guest = context.Session.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		Task<JsonElement> Read(string url, CancellationToken ct, string action = "read") =>
			fixture.ReadAsync(url, "pinyin-setting", ct, ("action", action));
		Task<JsonElement> Menu(string action, CancellationToken ct) =>
			fixture.ReadAsync(host, "native-mod-settings", ct, ("action", action));
		Task<JsonElement> WaitMenu(Func<JsonElement, bool> condition, string name, CancellationToken ct) =>
			RemoteInventoryFixture.UntilAsync(() => Menu("read", ct), condition, name, ct);
		Task<JsonElement> Locale(string language, CancellationToken ct) =>
			fixture.ReadAsync(host, "online-window-review", ct, ("language", language));
		static int Count(JsonElement row) => row.GetProperty("entries").GetArrayLength();
		static bool Has(JsonElement row, string key, string id) =>
			row.GetProperty(key).EnumerateArray().Any(element => element.GetString() == id);

		var language = RemoteInventoryFixture.Text(await Locale("read", token), "language");
		var before = await Read(host, token);
		var installed = Boolean(before, "installed");
		var initial = installed && Boolean(before, "enabled");
		var other = await Read(guest, token);
		async Task<JsonElement> Wait(bool expected, CancellationToken ct) =>
			await RemoteInventoryFixture.UntilAsync(() => Read(host, ct),
				row => Boolean(row, "visible") && Boolean(row, "saved") && Boolean(row, "separate")
					&& Boolean(row, "enabled") == expected, "pinyin checkbox and standalone file", ct);

		try
		{
			await Menu("open", token);
			await WaitMenu(s => Boolean(s, "ready"), "native settings tab", token);
			await Menu("mods", token);
			foreach (var (code, title) in new[] { ("zh", "模组"), ("en", "Mods") })
			{
				await Locale(code, token);
				var all = await WaitMenu(s => Boolean(s, "active") && RemoteInventoryFixture.Text(s, "tab") == title
					&& Count(s) > 0, "localized catalog " + code, token);
				context.Read("catalog " + code, all);
				Require(Boolean(all, "fits") && !Boolean(all, "reset") && all.GetProperty("icons").GetArrayLength() == Count(all)
					&& Has(all, "editors", "CasualtiesUnknownOnline"), "missing icon, editor or clipped metadata");
			}
			await Menu("find-empty-search-fixture", token);
			await WaitMenu(s => Boolean(s, "empty") && Count(s) == 0 && Boolean(s, "focused"), "empty search", token);
			await Menu("clear", token);
			await WaitMenu(s => !Boolean(s, "empty") && Count(s) > 0, "clear search", token);
			await Menu("preview", token);
			var preview = await WaitMenu(s => Has(s, "entries", "preview.catalog") && Boolean(s, "fits"), "long mod title", token);
			Require(!Has(preview, "editors", "preview.catalog") && Has(preview, "websites", "preview.catalog"), "empty editor");
			await Menu("prompt", token);
			await WaitMenu(s => Boolean(s, "warning") && !Boolean(s, "detail"), "external site prompt", token);
			await Menu("cancel", token);
			await WaitMenu(s => !Boolean(s, "warning"), "close external site prompt", token);
			context.Read("link choices with recording browser and clipboard", await Menu("routes", token));
			await Menu("clear", token);
			await Menu("edit-CasualtiesUnknownOnline", token);
			await WaitMenu(s => Boolean(s, "detail") && !Boolean(s, "focused"), "framework settings", token);
			await Menu("back", token);
			await WaitMenu(s => !Boolean(s, "detail") && Count(s) > 0, "return to catalog", token);
			if (!installed)
			{
				context.Note("Optional pinyin plugin absent on host.");
				return;
			}
			await Menu("find-PinYin SE", token);
			await WaitMenu(s => Count(s) == 1 && Has(s, "editors", "cuo.pinyinsearch"), "mod name search", token);
			await Menu("find-CUO.pinyin", token);
			await WaitMenu(s => Count(s) == 1 && Has(s, "entries", "cuo.pinyinsearch"), "mod id search", token);
			await Menu("find-cuo.", token);
			await Menu("bottom", token);
			var offset = RemoteInventoryFixture.Number(await Menu("read", token), "scroll");
			await Menu("edit-cuo.pinyinsearch", token);
			context.Read("search preference", await Wait(initial, token));
			await Menu("back", token);
			await WaitMenu(s => RemoteInventoryFixture.Text(s, "query") == "cuo." && !Boolean(s, "detail")
				&& Math.Abs(RemoteInventoryFixture.Number(s, "scroll") - offset) < 1, "filtered scroll position", token);
			await Menu("edit-cuo.pinyinsearch", token);
			await Wait(initial, token);
			await Read(host, token, "toggle");
			context.Read("changed preference", await Wait(!initial, token));
			await Menu("stock", token);
			await WaitMenu(s => !Boolean(s, "active") && Boolean(s, "reset"), "native controls restored", token);
			var reset = await Read(host, token, "reset-native");
			Require(Boolean(reset, "reset") && Boolean(reset, "enabled") != initial && Boolean(reset, "saved"),
				"native defaults changed a mod preference");
			await Menu("mods", token);
			await WaitMenu(s => Boolean(s, "active") && Has(s, "editors", "cuo.pinyinsearch"), "revisit Mods", token);
			await Menu("edit-cuo.pinyinsearch", token);
			context.Read("after native reset and reapply", await Wait(!initial, token));
			if (Boolean(other, "installed"))
			{
				var member = await Read(guest, token);
				context.Read("independent member", member);
				Require(Boolean(member, "enabled") == Boolean(other, "enabled") && Boolean(member, "separate")
					&& Boolean(member, "saved"), "host search preference changed the member");
			}
			await Read(host, token, "toggle");
			context.Read("restored preference", await Wait(initial, token));
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(8));
			await Menu("close", cleanup.Token);
			await Locale(language, cleanup.Token);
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
