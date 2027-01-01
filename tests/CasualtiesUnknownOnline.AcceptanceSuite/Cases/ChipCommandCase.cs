using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class ChipCommandCase(bool subjects = false) : AcceptanceCase
{
	public override string Name => subjects ? "subject-selectors" : "chip-command";
	public override bool StartsOwnWorld => subjects;
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		if (!subjects)
		{
			await CheckCommandsAsync(context, token);
			return;
		}

		Require(!string.IsNullOrEmpty(context.SaveRoot), "the character test needs an isolated world");
		try
		{
			await LayerArrivalCharacterClearanceCase.StartMixedCharacterRunAsync(context, "paradise", token);
			var fixture = new RemoteInventoryFixture(context);
			await Task.WhenAll(See(context.Session.HostUrl, "1"), See(context.Session.MemberUrl, "2"));
			context.UseMember(await context.Session.SingleMemberIdAsync(token) ?? throw new AssertionException("missing guest"));

			Task See(string url, string expected) => UntilAsync(() => fixture.ReadAsync(url, "character-read", token),
				x => Text(x, "remoteCharTypes") == expected, "teammate character " + expected, token);
			await CheckCommandsAsync(context, token);
		}
		finally
		{
			await LayerArrivalCharacterClearanceCase.RestoreMenuSelectionsAsync(context);
		}
	}

	private async Task CheckCommandsAsync(CaseContext context, CancellationToken token)
	{
		var run = context.Session;
		var host = run.HostUrl;
		var guest = run.MemberUrl;
		var member = context.MemberId;
		var fixture = new RemoteInventoryFixture(context);
		await context.WaitForCustodyAsync(token);
		await Task.WhenAll(run.CloseWindowAsync(host, token), run.CloseWindowAsync(guest, token));
		var enable = !Flag(await Rules(token), "allowMemberCheatVerbs");
		var grant = !Flag(await Registry(guest, token), "canGive");
		try
		{
			await Compare("fresh", false, false);
			if (grant)
			{
				var refused = await Command(guest, "/unchipped true @a", token);
				Require(Text(refused, "key") is "cheat.refused.not_on_roster" or "cheat.refused.switch_closed"
					|| !Flag(refused, "accepted"), "ungranted change " + refused);
				await Compare("without permission", false, false);
			}
			if (enable)
			{
				await Command(host, "/gamerule allowMemberCheatVerbs true", token);
				await UntilAsync(() => Rules(token), s => Flag(s, "allowMemberCheatVerbs"), "member rule", token);
			}
			if (grant)
			{
				await Command(host, "/op " + member, token);
				await UntilAsync(() => Registry(guest, token), s => Flag(s, "canGive"), "member permission", token);
			}

			if (subjects)
			{
				await CheckSelectorsAsync(context, fixture, host, token);
				await CheckSelectorsAsync(context, fixture, guest, token);
				await Command(host, "/unchipped true @a[kind=milky,type=player]", token);
				await Reply(host, "remove");
				await Compare("host selected Milky", false, true);
				await Command(guest, "/unchipped true @p[kind=dune]", token);
				await Reply(guest, "remove");
				await Compare("guest selected Dune", true, true);
				await Command(guest, "/unchipped false @s[kind=milky]", token);
				await Compare("guest selected self", true, false);
				await Command(host, "/unchipped false @a[kind=exp]", token);
				await Compare("no Exp present", true, false);
				await run.ActionAsync(host, "console-ui", token, ("-Text", "/unchipped false @a"));
				var submitted = await run.ActionAsync(host, "console-enter", token);
				Require(Text(submitted, "input") == "/unchipped false @a" && !Flag(submitted, "openAfter"), "Enter changed the bare selector");
				await Compare("bare selector", false, false);
				return;
			}

			foreach (var url in new[] { host, guest })
			{
				try
				{
					await run.ActionAsync(url, "console-ui", token, ("-Text", "/unchipped "));
					var hints = await fixture.ReadAsync(url, "console-layout", token, ("mode", "hints"));
					context.Read(url == host ? "host choices" : "member choices", hints);
					var descriptions = hints.GetProperty("descriptions").EnumerateArray().Select(d => d.GetString()).ToArray();
					Require(hints.GetProperty("labels").EnumerateArray().Select(d => d.GetString()).SequenceEqual(["true", "false"])
						&& descriptions.Length == 2 && descriptions[0] != descriptions[1]
						&& descriptions.All(d => !string.IsNullOrWhiteSpace(d) && !d.StartsWith("travel.", StringComparison.Ordinal)),
						"missing chip choices or explanations " + hints);
				}
				finally
				{
					await fixture.ReadAsync(url, "console-layout", token, ("mode", "close"));
				}
			}
			await Command(guest, "/unchipped true", token);
			await Reply(guest, "remove_self");
			await Compare("member removed own chip", false, true);
			await fixture.ReadAsync(guest, "native-console-route", token, ("line", "unchipped false"));
			await Reply(guest, "restore_self");
			await Compare("native member restore", false, false);
			await Command(host, "/unchipped true", token);
			await Reply(host, "remove_self");
			await Compare("host removed own chip", true, false);
			foreach (var invalid in new[] { "on", "@a false", "false @a true" })
			{
				var result = await Command(host, "/unchipped " + invalid, token);
				Require(Text(result, "key") == "console.hint.usage", "missing usage for invalid input " + result);
				await Compare("rejected " + invalid, true, false);
			}

			await Command(host, "/unchipped true " + member, token);
			await Reply(host, "remove");
			await Compare("member selected", true, true);
			await Command(guest, "/unchipped false @a", token);
			await Reply(guest, "restore");
			await Compare("member restored both", false, false);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(20));
			if (grant && Flag(await Registry(guest, cleanup.Token), "canGive"))
			{
				await Command(host, "/deop " + member, cleanup.Token);
			}
			if (enable && Flag(await Rules(cleanup.Token), "allowMemberCheatVerbs"))
			{
				await Command(host, "/gamerule allowMemberCheatVerbs false", cleanup.Token);
			}
		}

		Task<JsonElement> Rules(CancellationToken ct) => fixture.ReadAsync(host, "host-rules-read", ct);
		Task<JsonElement> Registry(string url, CancellationToken ct) => fixture.ReadAsync(url, "console-registry", ct);

		async Task<JsonElement> Command(string url, string line, CancellationToken ct)
		{
			var answer = await fixture.ReadAsync(url, "console-run", ct, ("line", line));
			Require(Text(answer, "error").Length == 0, "command exception " + answer);
			return answer;
		}

		async Task Reply(string url, string action)
		{
			var result = await UntilAsync(() => Registry(url, token), s => Text(s, "key") == "travel.chip." + action, action, token);
			var name = Text(result, "speaker");
			Require(name.Length > 1 && !Text(result, "last").StartsWith(name, StringComparison.Ordinal), "unexpected issuer " + result);
			context.Note(action + " returned directly to the issuer");
		}

		async Task Compare(string label, bool local, bool remote)
		{
			await Check(host, " host", local);
			await Check(guest, " member", remote);

			async Task Check(string url, string role, bool removed)
			{
				var state = await UntilAsync(() => fixture.ReadAsync(url, "chip-state", token),
					s => Flag(s, "unchipped") == removed && Flag(s, "meter") != removed
						&& Number(s, "total") > 0 && Number(s, "enabled") == (removed ? 0 : Number(s, "total")), label + role, token);
				context.Read(label + role, state);
			}
		}
	}

	private static async Task CheckSelectorsAsync(CaseContext context, RemoteInventoryFixture fixture, string url, CancellationToken token)
	{
		var session = context.Session;
		var label = url == session.HostUrl ? "host" : "guest";
		const string command = "/unchipped true ";
		try
		{
			await Draft("@");
			var selected = await Tab();
			Require(selected == command + "@a", "first Tab did not stop on the bare selector");
			await Hints("cycling", "[");
			await Draft("@a");
			await Hints("typed", "[");
			Require(await Tab() == command + "@a[", "Tab missed the optional bracket");
			await Hints("keys", "kind=");
			await Draft("@a[k");
			Require(await Tab() == command + "@a[kind=", "Tab missed the subject key");
			await Hints("subjects", "exp", "milky", "dune");
			await Draft("@a[kind=m");
			Require(await Tab() == command + "@a[kind=milky", "Tab missed Milky");
			Require(await Tab() == command + "@a[kind=milky]", "Tab did not close the filter");
		}
		finally
		{
			await fixture.ReadAsync(url, "console-layout", token, ("mode", "close"));
		}

		Task Draft(string target) => session.ActionAsync(url, "console-ui", token, ("-Text", command + target));
		async Task<string> Tab() => Text(await session.ActionAsync(url, "console-accept", token, ("-Argument", "tab")), "input");

		async Task Hints(string step, params string[] expected)
		{
			var hints = await fixture.ReadAsync(url, "console-layout", token, ("mode", "hints"));
			context.Read(label + " " + step, hints);
			var labels = hints.GetProperty("labels").EnumerateArray().Select(x => x.GetString()).ToArray();
			foreach (var row in expected)
			{
				var index = Array.IndexOf(labels, row);
				Require(index >= 0 && hints.GetProperty("descriptions")[index].GetString() is { Length: > 0 } hint
					&& !hint.StartsWith("console.", StringComparison.Ordinal), label + " missing " + row + " in " + hints);
			}
		}
	}

	private static bool Flag(JsonElement row, string name) => row.GetProperty(name).GetBoolean();
}
