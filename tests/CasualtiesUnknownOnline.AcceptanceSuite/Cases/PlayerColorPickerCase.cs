using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Use a disposable guest preference with a live host roster and virtual pointer.</summary>
internal sealed class PlayerColorPickerCase : AcceptanceCase
{
	public override string Name => "player-color-picker";

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		var url = session.MemberUrl;
		var host = session.HostUrl;
		var fixture = new RemoteInventoryFixture(context);
		Require(!string.IsNullOrEmpty(context.SaveRoot), "requires disposable preferences");
		var initial = await Window("read", token);
		var language = Text(initial, "language");
		var width = (int)Number(initial, "width");
		var height = (int)Number(initial, "height");

		try
		{
			await session.ActionAsync(host, "open-window", token);
			await Action(host, "tab.players");
			await Check("en", width, height);
			await Resize(960, 540, token);
			await Check("zh", 960, 540);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(14));
			await Pointer("release", default, cleanup.Token);
			await Pointer("uninstall", default, cleanup.Token);
			await session.CloseWindowAsync(host, cleanup.Token);
			await session.CloseWindowAsync(url, cleanup.Token);
			await Window(language, cleanup.Token);
			await Resize(width, height, cleanup.Token);
		}

		Task<JsonElement> Window(string code, CancellationToken ct) =>
			fixture.ReadAsync(url, "online-window-review", ct, ("language", code));

		async Task Resize(int w, int h, CancellationToken ct)
		{
			await fixture.ReadAsync(url, "window-size", ct,
				("width", w.ToString(CultureInfo.InvariantCulture)), ("height", h.ToString(CultureInfo.InvariantCulture)));
			await UntilAsync(() => fixture.ReadAsync(url, "screen-size", ct), s => Number(s, "width") == w && Number(s, "height") == h, "window size", ct);
		}

		async Task Action(string peer, string control, string? value = null)
		{
			var result = value is null
				? await session.ActionAsync(peer, "click", token, ("-Control", control))
				: await session.ActionAsync(peer, "set-text", token, ("-Control", control), ("-Text", value));
			Require(Text(result, "applied") == "True", control + " unavailable");
		}

		Task<JsonElement> Read() => fixture.ReadAsync(url, Name, token, ("scroll", "0"));
		Task<JsonElement> Roster() => fixture.ReadAsync(host, Name, token, ("scroll", "0"));

		async Task Peer(string expected)
		{
			var row = await UntilAsync(Roster, s => Text(s, "remote") == expected && Flag(s, "rendered"), "host row " + expected, token);
			context.Note("host displayed " + Text(row, "remote"));
		}

		Task<JsonElement> Pointer(string mode, (float X, float Y) p, CancellationToken ct) =>
			fixture.ReadAsync(url, "virtual-input", ct, ("mode", mode),
				("x", p.X.ToString("0", CultureInfo.InvariantCulture)),
				("y", p.Y.ToString("0", CultureInfo.InvariantCulture)), ("button", "0"));

		async Task Frames()
		{
			var frame = Number(await Read(), "frame");
			await UntilAsync(Read, s => Number(s, "frame") > frame + 1, "pointer input", token);
		}

		async Task Press((float X, float Y) point)
		{
			await Pointer("move", point, token);
			await Pointer("press", point, token);
			await Frames();
		}

		async Task Click(JsonElement row, string key)
		{
			await Press(Point(row, key));
			await Pointer("release", default, token);
			await Frames();
		}

		async Task<JsonElement> Open()
		{
			await session.ActionAsync(url, "open-window", token);
			await Action(url, "tab.preferences");
			await UntilAsync(Read, s => Flag(s, "ready"), "colour controls", token);
			await fixture.ReadAsync(url, Name, token, ("scroll", "1"));
			await Frames();
			var row = await UntilAsync(Read, s => Flag(s, "visible"), "palette in view", token);
			Require(Math.Abs(Point(row, "preset").Y - Point(row, "random").Y) < 2 && !Flag(row, "clipped"), "palette layout " + row);
			return row;
		}

		async Task Check(string code, int w, int h)
		{
			await Window(code, token);
			var first = await Open();
			context.Read(code + " palette", first);
			var last = Text(first, "hex");
			for (var i = 0; i < 2; i++)
			{
				await Click(first, "random");
				var next = await UntilAsync(Read, s => Text(s, "hex") != last && Text(s, "stored") == Text(s, "hex"), "new colour", token);
				last = Text(next, "hex");
				await Peer(last);
			}

			await Click(first, "preset");
			var preset = await UntilAsync(Read, s => Text(s, "stored") == Text(first, "presetHex") && Text(s, "hex") == Text(s, "stored"), "red preset", token);
			await Peer(Text(preset, "stored"));
			await Action(url, "prefs.player_color.hex", "#20306080");
			await Peer("#20306080");
			await Click(await Read(), "current");
			var picker = await UntilAsync(Read, s => Flag(s, "open") && Text(s, "value") == "#20306080", "picker", token);
			context.Read(code + " picker", picker);
			var corner = Point(picker, "frameBox", 1, 1);
			var lower = Point(picker, "frameBox", -1, -1);
			Require(corner.X < w && corner.Y < h && lower.X >= 0 && lower.Y >= 0 && !Flag(picker, "clipped")
				&& corner.X < Point(picker, "current").X && corner.Y > Point(picker, "current").Y, "picker fit " + picker);
			Require(picker.GetProperty("rgb").EnumerateArray().Select(x => x.ToString()).SequenceEqual(["R 32", "G 48", "B 96"]), "channel values " + picker);
			await Click(picker, "step");
			await Peer("#21306080");
			await Click(picker, "hue");
			var hue = await UntilAsync(Read, s => Flag(s, "open") && Text(s, "stored") != "#21306080", "hue", token);
			var saved = Text(hue, "stored");
			await Peer(saved);
			await Press(Point(picker, "field", -0.5f, -0.5f));
			var dark = await Preview(saved, saved);
			await Pointer("move", Point(picker, "field", 0.5f, 0.5f), token);
			var bright = await Preview(saved, Text(dark, "value"));
			context.Read(code + " drag", bright);
			await Peer(saved);
			await Pointer("move", Point(picker, "random"), token);
			await UntilAsync(Read, s => Text(s, "value") == "#00000080" && Text(s, "stored") == saved, "drag outside", token);
			await Pointer("release", default, token);
			var done = await UntilAsync(Read, s => Text(s, "stored") == "#00000080" && Flag(s, "open"), "release outside", token);
			await Peer("#00000080");
			await Click(done, "random");
			var dismissed = await UntilAsync(Read, s => !Flag(s, "open"), "outside click", token);
			Require(Text(dismissed, "stored") == "#00000080", "outside click hit Random " + dismissed);
			await Click(dismissed, "current");
			await UntilAsync(Read, s => Flag(s, "open"), "reopen", token);
			await session.CloseWindowAsync(url, token);
			var restored = await Open();
			Require(Text(restored, "hex") == "#00000080" && !Flag(restored, "open"), "reopen did not preserve choice " + restored);
			await session.CloseWindowAsync(url, token);
		}

		Task<JsonElement> Preview(string stored, string previous) => UntilAsync(Read,
			s => Text(s, "value") != previous && Text(s, "hex") == Text(s, "value") && Text(s, "stored") == stored, "local preview", token);
	}

	private static (float X, float Y) Point(JsonElement row, string key, float dx = 0, float dy = 0)
	{
		var box = row.GetProperty(key);
		return (box[0].GetSingle() + dx * box[2].GetSingle() / 2, box[1].GetSingle() + dy * box[3].GetSingle() / 2);
	}

	private static bool Flag(JsonElement row, string key) => row.TryGetProperty(key, out var value) && value.GetBoolean();
}
