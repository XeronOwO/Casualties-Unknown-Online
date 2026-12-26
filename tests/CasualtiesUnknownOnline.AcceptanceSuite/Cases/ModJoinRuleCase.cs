using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class ModJoinRuleCase : AcceptanceCase
{
	public override string Name => "mod-join-rule";

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		var host = session.HostUrl;
		var guest = session.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		Require(!string.IsNullOrEmpty(context.SaveRoot), "requires isolated preferences");
		await context.WaitForCustodyAsync(token);
		var hostLanguage = Text(await Window(host, "read", token), "language");
		var guestLanguage = Text(await Window(guest, "read", token), "language");
		var original = Text(await Read(host), "value");
		try
		{
			foreach (var language in new[] { "en", "zh" })
			{
				foreach (var url in new[] { host, guest })
				{
					await Window(url, language, token);
					await session.ActionAsync(url, "open-window", token);
					await session.ActionAsync(url, "click", token, ("-Control", "tab.admin"));
					await Hover(url);
				}

				foreach (var (index, option) in new[] { ("0", "allow"), ("2", "require"), ("1", "warn") })
				{
					if (Text(await Read(host), "value") != option)
					{
						await Read(host, "open", index);
						await UntilAsync(() => Read(host), row => Flag(row, "open"), "dropdown", token);
						await Read(host, "choose", index);
					}
					foreach (var url in new[] { host, guest })
					{
						var state = await UntilAsync(() => Read(url), s => Text(s, "value") == option && Flag(s, "fits")
							&& !Flag(s, "open") && (url == guest || Flag(s, "saved")), "displayed join rule " + option, token);
						Require(Flag(state, "picker") == (url == host), "wrong editor role " + state);
						context.Read((url == host ? "host " : "guest ") + language, state);
					}
				}
			}
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(16));
			foreach (var url in new[] { host, guest })
			{
				await Move(url, "uninstall", "0", "0", cleanup.Token);
				await session.CloseWindowAsync(url, cleanup.Token);
				await Window(url, url == host ? hostLanguage : guestLanguage, cleanup.Token);
			}
			await fixture.ReadAsync(host, "console-run", cleanup.Token, ("line", "/gamerule nativeBindingParity " + original));
			await UntilAsync(() => fixture.ReadAsync(host, "host-rules-read", cleanup.Token),
				s => original.Equals(Text(s, "nativeBindingParity"), StringComparison.OrdinalIgnoreCase), "restore join rule", cleanup.Token);
		}

		Task<JsonElement> Read(string url, string action = "read", string index = "0") =>
			fixture.ReadAsync(url, Name, token, ("action", action), ("choice", index));

		Task<JsonElement> Window(string url, string language, CancellationToken ct) =>
			fixture.ReadAsync(url, "online-window-review", ct, ("language", language));

		Task<JsonElement> Move(string url, string mode, string x, string y, CancellationToken ct) =>
			fixture.ReadAsync(url, "virtual-input", ct, ("mode", mode), ("x", x), ("y", y), ("button", "0"));

		async Task Hover(string url)
		{
			Task<JsonElement> Probe(string focus = "0") => fixture.ReadAsync(url, "online-rule-hover", token,
				("label", "admin.rule_native_binding_parity"), ("focus", focus));

			await UntilAsync(() => Probe(), x => Flag(x, "found"), "join label", token);
			var start = await Probe("1");
			var row = await UntilAsync(() => Probe(), x => Flag(x, "visible") && Number(x, "frame") > Number(start, "frame") + 1,
				"join label in view", token);
			Require(Flag(row, "fits"), "join label clipped " + row);
			var before = await Read(url);
			await Move(url, "move", Number(row, "x").ToString("0", CultureInfo.InvariantCulture),
				Number(row, "y").ToString("0", CultureInfo.InvariantCulture), token);
			var hint = await UntilAsync(() => Probe(), x => Text(x, "shown") == Text(before, "expectedHelp") && Flag(x, "onScreen"),
				"mod rule help", token);
			context.Read(url == host ? "host help" : "guest help", hint);
			Require(!Flag(hint, "blocking") && Text(await Read(url), "value") == Text(before, "value"), "hover changed the control");
			await Move(url, "move", "8", "8", token);
			await UntilAsync(() => Probe(), x => Text(x, "shown").Length == 0, "dismiss hint", token);
		}
	}

	private static bool Flag(JsonElement row, string name) => Text(row, name) == bool.TrueString;
}
