using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class SpectatorOptionsCase : AcceptanceCase
{
	public override string Name => "spectator-options";

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		var fixture = new RemoteInventoryFixture(context);
		await context.WaitForCustodyAsync(token);
		await Check(session.HostUrl, "en", "host");
		await Check(session.MemberUrl, "zh", "member");

		async Task Check(string url, string language, string role)
		{
			Task<JsonElement> Window(string lang, CancellationToken ct) =>
				fixture.ReadAsync(url, "online-window-review", ct, ("language", lang));
			Task<JsonElement> Move(string mode, string x, string y, CancellationToken ct) =>
				fixture.ReadAsync(url, "virtual-input", ct, ("mode", mode), ("x", x), ("y", y), ("button", "0"));
			var original = Text(await Window("read", token), "language");
			try
			{
				await Window(language, token);
				await session.ActionAsync(url, "open-window", token);
				await UntilAsync(() => Window("read", token), s => Text(s, "visible") == "True" && Text(s, "language") == language, "window", token);
				await session.ActionAsync(url, "click", token, ("-Control", "tab.admin"));
				foreach (var key in new[] { "allow_spectating", "allow_spectator_free_camera", "spectator_mirror_effects" })
				{
					Task<JsonElement> Probe(string focus = "0") =>
						fixture.ReadAsync(url, "online-rule-hover", token, ("label", "admin.rule_" + key), ("focus", focus));
					await UntilAsync(() => Probe(), x => Text(x, "found") == "True", key, token);
					var before = await Probe("1");
					var label = await UntilAsync(() => Probe(), x => Text(x, "visible") == "True"
						&& Number(x, "frame") > Number(before, "frame") + 1, key, token);
					Require(Text(label, "fits") == "True", "clipped " + key + " " + label);
					await Move("move", Number(label, "x").ToString("0", CultureInfo.InvariantCulture),
						Number(label, "y").ToString("0", CultureInfo.InvariantCulture), token);
					var hint = await UntilAsync(() => Probe(), x => Text(x, "onScreen") == "True" && Text(x, "shown").Length > 12, key, token);
					context.Read(role + " " + key, hint);
					Require(Text(hint, "blocking") == "False", "tooltip intercepts input");
					await Move("move", "8", "8", token);
					await UntilAsync(() => Probe(), x => Text(x, "shown").Length == 0, key + " exit", token);
				}
			}
			finally
			{
				using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(12));
				await Move("uninstall", "0", "0", cleanup.Token);
				await session.CloseWindowAsync(url, cleanup.Token);
				await Window(original, cleanup.Token);
			}
		}
	}
}
