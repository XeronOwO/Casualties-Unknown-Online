using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class ContextualHelpCase : AcceptanceCase
{
	public override string Name => "contextual-help";

	public override CaseLeftovers Leaves => CaseLeftovers.Rules;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		Require(!string.IsNullOrEmpty(context.SaveRoot), "requires disposable profiles");
		await context.WaitForCustodyAsync(token);
		var run = context.Session;
		var host = run.HostUrl;
		var guest = run.MemberUrl;
		var read = new RemoteInventoryFixture(context);
		var hostLanguage = Text(await Window(host, "read", token), "language");
		var guestLanguage = Text(await Window(guest, "read", token), "language");
		var original = Flag(await Rules(host, token), "allowMemberCheatVerbs");
		var member = ulong.Parse(context.MemberId, CultureInfo.InvariantCulture);
		const string Switch = "admin.rule_allow_member_cheat_verbs";
		var samples = 0;
		var minEdge = float.MaxValue;
		try
		{
			foreach (var language in new[] { "en", "zh" })
			{
				await Set(false, token);
				foreach (var url in new[] { host, guest })
				{
					await Window(url, language, token);
					await run.ActionAsync(url, "open-window", token);
					await UntilAsync(() => Window(url, "read", token), r => Flag(r, "visible") && Text(r, "language") == language, "window", token);
					await Click(url, "tab.admin");
					await Hover(url, Switch);
					await Hover(url, "admin.rule_native_binding_parity");
					await Hover(url, "admin.rule_energy_recovery_rate", scroll: true);
					await Hover(url, "admin.rule_sleep_acceleration", scroll: true);
					Require(!Flag(await Rules(url, token), "allowMemberCheatVerbs"), "hover toggled member cheats");
					await Hover(url, Switch, navigate: true);
					await Click(url, "tab.players");
				}

				await WaitForRow("neither");
				await CanGive(false);
				await Hover(host, "admin.cheat.grant");
				await Hover(host, "admin.cheat.whitelist");
				await Action("whitelist", "whitelisted");
				await CanGive(false);
				await Action("op", "granted_whitelisted");
				await CanGive(false);
				await Hover(host, "admin.cheat.revoke");
				await Hover(host, "admin.cheat.unwhitelist");
				await Set(true, token);
				await CanGive(true);
				await Action("unwhitelist", "granted_only");
				await CanGive(true);
				await Action("deop", "neither");
				await CanGive(false);
				context.Note(language + " current and remembered grants independent, only enabled plus granted admitted give");
			}
			context.Note($"verified {samples} non-blocking help targets, nearest viewport edge {minEdge:F1}");
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(20));
			foreach (var url in new[] { host, guest })
			{
				await Move(url, "uninstall", "0", "0", cleanup.Token);
				await run.CloseWindowAsync(url, cleanup.Token);
				await Window(url, url == host ? hostLanguage : guestLanguage, cleanup.Token);
			}
			await Set(original, cleanup.Token);
		}

		Task<JsonElement> Click(string url, string id) =>
			run.ActionAsync(url, "click", token, ("-Control", id));

		async Task Action(string verb, string state)
		{
			await Click(host, $"member.cheat.{verb}.{member:X}");
			await WaitForRow(state);
		}

		Task<JsonElement> Window(string url, string lang, CancellationToken ct) =>
			read.ReadAsync(url, "online-window-review", ct, ("language", lang));

		Task<JsonElement> Rules(string url, CancellationToken ct) => read.ReadAsync(url, "host-rules-read", ct);

		async Task Set(bool enabled, CancellationToken ct)
		{
			var command = "/gamerule allowMemberCheatVerbs " + (enabled ? "true" : "false");
			var response = await read.ReadAsync(host, "console-run", ct, ("line", command));
			Require(Flag(response, "accepted"), "host switch refused");
			foreach (var url in new[] { host, guest })
			{
				await UntilAsync(() => Rules(url, ct), r => Flag(r, "allowMemberCheatVerbs") == enabled, "member cheat switch", ct);
			}
		}

		Task<JsonElement> WaitForRow(string state) => UntilAsync(() => Window(host, "read", token),
			r => r.GetProperty("cheats").EnumerateArray().Any(s => s.GetString() == state)
				&& r.GetProperty("clippedCheats").GetArrayLength() == 0, state, token);

		Task<JsonElement> CanGive(bool expected) => UntilAsync(() => read.ReadAsync(guest, "console-registry", token),
			r => Flag(r, "canGive") == expected, "guest command access " + expected, token);

		Task<JsonElement> Move(string url, string mode, string x, string y, CancellationToken ct) =>
			read.ReadAsync(url, "virtual-input", ct, ("mode", mode), ("x", x), ("y", y), ("button", "0"));

		async Task Hover(string url, string label, bool scroll = false, bool navigate = false)
		{
			Task<JsonElement> Probe(string focus = "0") => read.ReadAsync(url, "online-rule-hover", token,
				("label", label), ("focus", focus));

			await Move(url, "move", "8", "8", token);
			await UntilAsync(() => Probe(), r => Flag(r, "found"), label, token);
			var start = await Probe(scroll ? "2" : navigate ? "3" : "1");
			var row = await UntilAsync(() => Probe(), r => Flag(r, "visible") && Number(r, "frame") > Number(start, "frame") + 1,
				label + " visible", token);
			var x = Number(row, "x").ToString("0", CultureInfo.InvariantCulture);
			var y = Number(row, "y").ToString("0", CultureInfo.InvariantCulture);
			await Move(url, "move", x, y, token);
			var state = await UntilAsync(() => Probe(), r => Flag(r, "matches") && Flag(r, "onScreen") && Number(r, "frame") >= Number(row, "frame") + 3, "hover " + label, token);
			Require(Flag(state, "fits") && Flag(state, "opaque") && !Flag(state, "blocking") && Flag(state, "away")
				&& Text(state, "selected") == Text(row, "selected"), "focus, layout or pointer interception " + state);
			samples++;
			minEdge = Math.Min(minEdge, Number(state, "edge"));
			context.Read((url == host ? "host " : "guest ") + label, state);
			if (scroll)
			{
				await read.ReadAsync(url, "cuo-ui-scroll", token, ("x", x), ("y", y), ("delta", "-0.25"));
				await UntilAsync(() => Probe(), r => Number(r, "scrollY") != Number(state, "scrollY") && Text(r, "shown") == "", "scroll dismissal", token);
			}
			else if (navigate)
			{
				await Click(url, "tab.preferences");
				await UntilAsync(() => Probe(), r => !Flag(r, "found") && Text(r, "shown") == "", "navigation dismissal", token);
			}
			await Move(url, "move", "8", "8", token);
			await UntilAsync(() => Probe(), r => Text(r, "shown") == "", "pointer exit", token);
		}
	}

	private static bool Flag(JsonElement row, string field) => Text(row, field) == bool.TrueString;
}
