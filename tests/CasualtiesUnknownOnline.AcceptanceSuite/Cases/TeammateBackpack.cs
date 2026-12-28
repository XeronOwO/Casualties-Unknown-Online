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
		context.Read("other name selected", await RemoteInventoryFixture.UntilAsync(() => Gesture("read", other),
			x => x.GetProperty("targetMatched").GetBoolean() && x.GetProperty("insideMenu").GetBoolean()
				&& x.GetProperty("buttons").GetInt32() >= 3, "other player and contained menu buttons", token));
		var view = $"menu.member.open_backpack.{ulong.Parse(other, CultureInfo.InvariantCulture):X}";
		var actions = await session.WaitUntilAsync(host, row => HasControl(row, view), TimeSpan.FromSeconds(6), token);
		RemoteInventoryFixture.Require(HasControl(actions, view), "backpack action did not follow the selected name");
		await Gesture("dismiss", other);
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
