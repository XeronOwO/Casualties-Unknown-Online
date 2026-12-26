using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Exercise both disconnected forms in a disposable profile, then use the direct form to rejoin.</summary>
internal sealed class ConnectionLayoutCase : AcceptanceCase
{
	public override string Name => "connection-layout";

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		var url = session.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		Require(!string.IsNullOrEmpty(context.SaveRoot), "requires a disposable profile");
		var run = await session.ReadCaseWorldAsync(token);
		var initial = await Window("read", token);
		var language = Text(initial, "language");
		var width = (int)Number(initial, "width");
		var height = (int)Number(initial, "height");
		await session.LeaveMemberSessionAndWorldAsync(token);
		var roster = await session.WaitForMemberRemovedAsync(context.MemberId, token);
		Require(roster is { Length: 0 }, "old guest still present");
		try
		{
			await Check("en");
			await Resize(960, 540, token);
			await Check("zh");
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(14));
			await session.CloseWindowAsync(url, cleanup.Token);
			await Window(language, cleanup.Token);
			await Resize(width, height, cleanup.Token);
		}

		context.Note(await session.EnsureMemberAsync(token));
		var after = await session.ReadCaseWorldAsync(token);
		Require(after.RunId == run.RunId && after.MemberId != null, "failed to rejoin the same world");
		context.UseMember(after.MemberId!);

		Task<JsonElement> Window(string code, CancellationToken ct) =>
			fixture.ReadAsync(url, "online-window-review", ct, ("language", code));

		async Task Resize(int w, int h, CancellationToken ct)
		{
			await fixture.ReadAsync(url, "window-size", ct,
				("width", w.ToString(CultureInfo.InvariantCulture)), ("height", h.ToString(CultureInfo.InvariantCulture)));
			await UntilAsync(() => fixture.ReadAsync(url, "screen-size", ct), s => Number(s, "width") == w && Number(s, "height") == h, "window size", ct);
		}

		async Task Action(string control, string? value = null)
		{
			var result = value is null
				? await session.ActionAsync(url, "click", token, ("-Control", control))
				: await session.ActionAsync(url, "set-text", token, ("-Control", control), ("-Text", value));
			Require(Text(result, "applied") == "True", control + " unavailable");
		}

		Task<JsonElement> Read() => fixture.ReadAsync(url, Name, token);

		async Task<JsonElement> Form(string code, string label, Func<JsonElement, bool> matches)
		{
			var first = await UntilAsync(Read, x => Text(x, "ready") == "True" && matches(x), label, token);
			var view = await UntilAsync(Read, x => Text(x, "ready") == "True" && matches(x)
				&& Number(x, "frame") > Number(first, "frame") + 1, label, token);
			context.Read(code + " " + label, view);
			Require(Text(view, "hasOldPing") == "False" && Text(view, "focused") == "False" && view.GetProperty("clipped").GetArrayLength() == 0, "focus or clipping " + view);
			return view;
		}

		async Task Click(JsonElement point)
		{
			var x = point[0].GetSingle().ToString("0", CultureInfo.InvariantCulture);
			var y = point[1].GetSingle().ToString("0", CultureInfo.InvariantCulture);
			Task<JsonElement> Pointer(string mode) => fixture.ReadAsync(url, "virtual-input", CancellationToken.None,
				("mode", mode), ("x", x), ("y", y), ("button", "0"));
			try
			{
				await Pointer("move");
				await Pointer("press");
				var down = await Read();
				await UntilAsync(Read, s => Number(s, "frame") > Number(down, "frame") + 1, "press", token);
			}
			finally
			{
				await Pointer("release");
				await Pointer("uninstall");
			}
		}

		async Task Check(string code)
		{
			await Window(code, token);
			await session.ActionAsync(url, "open-window", token);
			await UntilAsync(() => Window("read", token), x => Text(x, "visible") == "True" && Text(x, "language") == code, "open", token);
			await Action("tab.home");
			await UntilAsync(Read, s => Text(s, "ready") == "True", "mode switch", token);
			await Action("home.transport.steam");
			var steam = await Form(code, "Steam", x => Has(x, "steamStatus") && Has(x, "lobby"));
			await Action("home.lobby_id", "test-room");
			await Action("home.join");
			var error = await Form(code, "lobby error", x => Has(x, "lobbyError") && Text(x, "lobbySaved") == "True");
			await Click(error.GetProperty("lobbyField"));
			await UntilAsync(Read, x => Text(x, "focused") == "True", "focus lobby input", token);
			await Click(error.GetProperty("ip"));
			var direct = await Form(code, "direct", x => !Has(x, "steamStatus") && (Has(x, "notice") || Has(x, "ipJoin")));
			Require(!Has(direct, "lobbyError"), "Steam error crossed into direct");
			if (Has(direct, "notice"))
			{
				await Action("ip.notice_confirm");
			}
			await Form(code, "IP join", x => Has(x, "ipJoin"));
			await Action("ip.address", "long-address-for-a-connection-layout-check.invalid");
			await Action("home.transport.steam");
			var back = await Form(code, "back to Steam", x => Has(x, "steamStatus") && Text(x, "lobbySaved") == "True");
			await Action("home.transport.ip");
			var again = await Form(code, "back to direct", x => Has(x, "ipJoin") && Text(x, "addressSaved") == "True");
			foreach (var key in new[] { "steam", "ip" })
			{
				var start = steam.GetProperty(key);
				foreach (var current in new[] { error, direct, back, again })
				{
					var point = current.GetProperty(key);
					Require(point[2].GetSingle() == 1 && Math.Abs(point[0].GetSingle() - start[0].GetSingle()) < 1
						&& Math.Abs(point[1].GetSingle() - start[1].GetSingle()) < 1, "mode switch moved " + key + " " + current);
				}
			}
			await session.CloseWindowAsync(url, token);
		}
	}

	private static bool Has(JsonElement row, string key) => row.GetProperty(key).GetArrayLength() > 0;
}
