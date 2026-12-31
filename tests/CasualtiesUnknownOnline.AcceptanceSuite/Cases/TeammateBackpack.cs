using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Exercise the shared teammate menu by right-clicking the visible player.</summary>
internal static class TeammateBackpack
{
	internal static async Task CheckMarkersAsync(CaseContext context, string viewer, string ownerId, CancellationToken token)
	{
		var fixture = new RemoteInventoryFixture(context);
		await context.Session.CloseWindowAsync(viewer, token);
		await fixture.ReadAsync(viewer, "console-close", token);
		Task<JsonElement> Gesture(string mode, CancellationToken ct) =>
			fixture.ReadAsync(viewer, "teammate-menu", ct, ("mode", mode), ("peer", ownerId));

		await RemoteInventoryFixture.UntilAsync(() => Gesture("read", token),
			x => x.GetProperty("onScreen").GetBoolean(), "visible teammate", token);
		context.Read("passive name", await Gesture("label", token));
		context.Read("visible body", await Gesture("open", token));
		try
		{
			await Gesture("pan", token);
			var hidden = await RemoteInventoryFixture.UntilAsync(() => Gesture("read", token),
				x => !x.GetProperty("onScreen").GetBoolean() && !x.GetProperty("open").GetBoolean(), "off-screen dismissal", token);
			context.Read("closed on loss of view", hidden);
			context.Read("passive arrow", await Gesture("arrow", token));
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(8));
			await Gesture("restore", cleanup.Token);
			await RemoteInventoryFixture.UntilAsync(() => Gesture("read", cleanup.Token),
				x => x.GetProperty("onScreen").GetBoolean(), "restored view", cleanup.Token);
		}
	}

	internal static async Task CheckOverlapAsync(CaseContext context, string first, string second, CancellationToken token)
	{
		var session = context.Session;
		var host = session.HostUrl;
		var fixture = new RemoteInventoryFixture(context);
		var body = (await fixture.ReadAsync(session.MemberUrl, "body-read", token)).GetProperty("localBody");
		await fixture.ReadAsync(session.AltUrl, "body-place", token,
			("x", body.GetProperty("positionX").GetRawText()), ("y", body.GetProperty("positionY").GetRawText()));
		Task<JsonElement> Gesture(string mode, string id) =>
			fixture.ReadAsync(host, "teammate-menu", token, ("mode", mode), ("peer", id));

		var opened = await RemoteInventoryFixture.UntilAsync(() => Gesture("overlap", first),
			x => x.GetProperty("open").GetBoolean(), "overlapping bodies", token);
		context.Read("overlap default", opened);
		var other = opened.GetProperty("targetMatched").GetBoolean() ? second : first;
		static string Key(string id) => $"menu.target.{ulong.Parse(id, CultureInfo.InvariantCulture):X}";
		var names = await session.WaitUntilAsync(host, row => HasControl(row, Key(first)) && HasControl(row, Key(second)),
			TimeSpan.FromSeconds(6), token);
		RemoteInventoryFixture.Require(HasControl(names, Key(first)) && HasControl(names, Key(second)), "both names must be available");
		await session.ActionAsync(host, "click", token, ("-Control", Key(other)));
		var layout = await RemoteInventoryFixture.UntilAsync(() => Gesture("read", other),
			x => x.GetProperty("targetMatched").GetBoolean() && x.GetProperty("insideMenu").GetBoolean()
				&& x.GetProperty("buttons").GetInt32() >= 3, "other player and contained menu buttons", token);
		context.Read("other name selected", layout);
		RemoteInventoryFixture.Require(layout.GetProperty("panelAlpha").GetSingle() is > 0 and <= 0.45f
			&& layout.GetProperty("lightRows").GetBoolean(), "expected translucent, clickable menu rows " + layout);
		RemoteInventoryFixture.Require(layout.GetProperty("outlinedRows").GetInt32() == layout.GetProperty("buttons").GetInt32(),
			"every button needs four visible edges that leave clicks to the button " + layout);
		RemoteInventoryFixture.Require(layout.GetProperty("marks").GetInt32() == 1 && layout.GetProperty("prefixes").GetInt32() == 2,
			"expected two numbered names with one selection " + layout);
		var view = $"menu.member.open_backpack.{ulong.Parse(other, CultureInfo.InvariantCulture):X}";
		var actions = await session.WaitUntilAsync(host, row => HasControl(row, view), TimeSpan.FromSeconds(6), token);
		RemoteInventoryFixture.Require(HasControl(actions, view), "backpack action did not follow the selected name");
		await Gesture("dismiss", other);
		await fixture.ReadAsync(host, "virtual-input", token, ("mode", "move"), ("x", "920"), ("y", "500"), ("button", "0"));
		try
		{
			await CheckDragOverlapAsync(context, fixture, first, token);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			await fixture.ReadAsync(host, "virtual-input", cleanup.Token, ("mode", "uninstall"), ("x", "0"), ("y", "0"), ("button", "0"));
		}
	}

	private static async Task CheckDragOverlapAsync(CaseContext context, RemoteInventoryFixture fixture, string peer, CancellationToken token)
	{
		var host = context.Session.HostUrl;
		var id = "0";
		Task<JsonElement> Drag(string mode) => fixture.ReadAsync(host, "drag-hover", token, ("mode", mode), ("id", id), ("slot", "-1"));
		await Drag("drop");
		var source = await RemoteInventoryFixture.UntilAsync(() => Drag("source"), s => RemoteInventoryFixture.Text(s, "id") != "0",
			"overlap test item", token);
		id = RemoteInventoryFixture.Text(source, "id");
		await Drag("start");
		try
		{
			context.Read("held item before selecting a player", await RemoteInventoryFixture.UntilAsync(() => Drag("read"),
				s => RemoteInventoryFixture.Text(s, "drag") == id, "held item before selecting a player", token));
			// A previous case may have left the guests beside the host. Require the
			// native inventory hit as well as both rendered teammates for this drag.
			var body = (await fixture.ReadAsync(host, "body-read", token)).GetProperty("localBody");
			context.Note("Placed both guests at the host for the three-body drag.");
			await Task.WhenAll(new[] { context.Session.MemberUrl, context.Session.AltUrl }.Select(url =>
				fixture.ReadAsync(url, "body-place", token, ("x", body.GetProperty("positionX").GetRawText()),
					("y", body.GetProperty("positionY").GetRawText()))));
			var point = await RemoteInventoryFixture.UntilAsync(
				() => fixture.ReadAsync(host, "teammate-menu", token, ("mode", "shared-point"), ("peer", peer)),
				s => s.TryGetProperty("x", out _), "both teammates over a native body hit", token);
			context.Read("shared visible body area", point);
			await fixture.ReadAsync(host, "virtual-input", token, ("mode", "move"), ("x", point.GetProperty("x").GetRawText()),
				("y", point.GetProperty("y").GetRawText()), ("button", "0"));
			var first = await RemoteInventoryFixture.UntilAsync(() => Drag("read"), s => s.GetProperty("distinct").GetBoolean()
				&& s.GetProperty("selected").GetInt32() >= 0, "two readable names under the pointer", token);
			context.Read("two possible recipients", first);
			RemoteInventoryFixture.Require(first.GetProperty("nativeHit").GetBoolean() && first.GetProperty("bodies").GetInt32() == 2
				&& !first.GetProperty("open").GetBoolean() && !first.GetProperty("chart").GetBoolean(),
				"expected the wheel alone over all three players " + first);
			RemoteInventoryFixture.Require(first.GetProperty("scrollHint").GetBoolean()
				&& first.GetProperty("nameAlpha").GetSingle() is > 0 and <= 0.45f
				&& first.GetProperty("ringAlpha").GetSingle() is > 0 and <= 0.45f, "missing hint or opaque wheel " + first);
			await Drag("scroll");
			var scrolled = await RemoteInventoryFixture.UntilAsync(() => Drag("read"), s => s.GetProperty("selected").GetInt32()
				== 1 - first.GetProperty("selected").GetInt32(), "wheel selected the other player", token);
			context.Read("scroll changed the target", scrolled);
			await Drag("switch");
			var next = await RemoteInventoryFixture.UntilAsync(() => Drag("read"), s => s.GetProperty("selected").GetInt32()
				== first.GetProperty("selected").GetInt32(), "sliding back to the original name while holding", token);
			context.Read("slide returned to first recipient without opening a panel", next);
			RemoteInventoryFixture.Require(RemoteInventoryFixture.Text(next, "drag") == id &&
				!next.GetProperty("open").GetBoolean() && !next.GetProperty("chart").GetBoolean(), "switch consumed the drag");
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			await fixture.ReadAsync(host, "drag-hover", cleanup.Token, ("mode", "release"), ("id", id), ("slot", "-1"));
		}

		context.Read("neutral release left item in place", await RemoteInventoryFixture.UntilAsync(() => Drag("read"),
			s => RemoteInventoryFixture.Text(s, "drag") == "0" && s.GetProperty("ground").GetBoolean()
			&& !s.GetProperty("wheel").GetBoolean() && !s.GetProperty("open").GetBoolean() && !s.GetProperty("chart").GetBoolean(),
			"neutral cancellation", token));
	}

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

		await session.CloseWindowAsync(viewer, token);
		await session.RecipeAtAsync(viewer, "console-close", null, token);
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
