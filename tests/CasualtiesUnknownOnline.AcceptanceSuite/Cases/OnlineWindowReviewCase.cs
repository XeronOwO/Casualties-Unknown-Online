using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class OnlineWindowReviewCase : AcceptanceCase
{
	public override string Name => "online-window-review";

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		var fixture = new RemoteInventoryFixture(context);
		await context.WaitForCustodyAsync(token);
		var urls = new[] { session.HostUrl, session.MemberUrl };
		var initial = await Task.WhenAll(urls.Select(url => Read(url, "read", token)));
		var language = new[] { "en", "zh" };
		try
		{
			await Task.WhenAll(urls.Select((url, index) => Open(url, language[index])));
			foreach (var page in new[] { "Home", "Players", "Network", "Admin", "Worlds", "Preferences", "Mods", "Home" })
			{
				var pair = await Task.WhenAll(urls.Select((url, index) => Visit(url, index, page)));
				for (var i = 0; i < pair.Length; i++)
				{
					if (pair[i] is not { } reading)
					{
						context.Note($"{language[i]} client has no mod layouts");
						continue;
					}

					context.Read($"{language[i]} {page}", reading);
					Require(reading.GetProperty("clipped").GetArrayLength() == 0, "tab text clipped " + reading);
					var labels = reading.GetProperty("labels").EnumerateArray().Select(label => label.GetString() ?? "").ToArray();
					Require(labels.Length > 1, "empty page " + reading);
					if (page == "Home")
					{
						Require(!labels.Any(label => label.StartsWith("STEAM ", StringComparison.Ordinal)),
							"unrelated Steam status on direct Home");
						Require(labels.Count(label => label.Contains(i == 0 ? "Role:" : "角色：", StringComparison.Ordinal)) == 1,
							"Home must show the current role once");
					}
					else if (page == "Network")
					{
						var port = (i == 0 ? "Listening port: " : "主机端口：") + session.IpPort;
						Require(labels.Contains(port), "missing live port " + port);
					}
				}
			}
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
			await Task.WhenAll(urls.Select((url, index) => Restore(url, Text(initial[index], "language"), cleanup.Token)));
		}

		Task<JsonElement> Read(string url, string code, CancellationToken ct) =>
			fixture.ReadAsync(url, Name, ct, ("language", code));

		async Task Open(string url, string code)
		{
			await Read(url, code, token);
			await session.ActionAsync(url, "open-window", token);
			await UntilAsync(() => Read(url, "read", token), s => Flag(s, "visible") && Text(s, "language") == code, code + " window", token);
		}

		async Task<JsonElement?> Visit(string url, int index, string page)
		{
			if (page == "Mods" && !Flag(initial[index], "mods"))
			{
				return null;
			}
			await session.ActionAsync(url, "click", token, ("-Control", "tab." + page.ToLowerInvariant()));
			await session.WaitUntilAsync(url, s => Text(s, "page") == page, TimeSpan.FromSeconds(5), token);
			var first = await Read(url, "read", token);
			return await UntilAsync(() => Read(url, "read", token),
				s => Number(s, "frame") > Number(first, "frame") && Flag(s, "visible") && Flag(s, "complete")
					&& Text(s, "language") == language[index], page, token);
		}

		async Task Restore(string url, string code, CancellationToken ct)
		{
			await session.CloseWindowAsync(url, ct);
			await Read(url, code, ct);
			await UntilAsync(() => Read(url, "read", ct), s => !Flag(s, "visible") && Text(s, "language") == code, "return to play", ct);
		}
	}

	private static bool Flag(JsonElement state, string key) => state.GetProperty(key).GetBoolean();
}
