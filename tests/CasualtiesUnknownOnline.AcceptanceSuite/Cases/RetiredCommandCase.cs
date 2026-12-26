using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class RetiredCommandCase : AcceptanceCase
{
	public override string Name => "retired-command";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var run = context.Session;
		var host = run.HostUrl;
		var guest = run.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		try
		{
			await LayerArrivalCharacterClearanceCase.StartMixedCharacterRunAsync(context, "unchipped", token);
			await Task.WhenAll(run.CloseWindowAsync(host, token), run.CloseWindowAsync(guest, token));
			var member = (await run.ReadCaseWorldAsync(token)).MemberId ?? throw new AssertionException("missing member");
			var enable = !Flag(await Rules(token), "allowMemberCheatVerbs");
			var grant = !Flag(await Registry(guest, token), "canGive");
			try
			{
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

				await Check(host, "host", "2", "1");
				await Check(guest, "guest", "1", "2");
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
		}
		finally
		{
			await LayerArrivalCharacterClearanceCase.RestoreMenuSelectionsAsync(context);
		}

		Task<JsonElement> Rules(CancellationToken ct) => fixture.ReadAsync(host, "host-rules-read", ct);
		Task<JsonElement> Registry(string url, CancellationToken ct) => fixture.ReadAsync(url, "console-registry", ct);
		Task<JsonElement> Command(string url, string line, CancellationToken ct) => fixture.ReadAsync(url, "console-run", ct, ("line", line));

		async Task Check(string url, string role, string local, string remote)
		{
			var catalog = await Registry(url, token);
			Require(Flag(catalog, "canGive") && !Text(catalog, "names").Split(',').Contains("dunemode"), role + " command list");
			foreach (var line in new[] { "/dunemode", "/help DuneMode" })
			{
				var response = await Command(url, line, token);
				Require(Text(response, "key") == "console.command.unknown" && Text(response, "error") == "", role + " " + line + " " + response);
			}

			foreach (var line in new[] { "DuneMode", "repeat 1 0 dunemode" })
			{
				var response = await fixture.ReadAsync(url, "native-console-route", token, ("line", line));
				Require(Number(response, "lineDelta") == 1 && Text(response, "lastKey") == "console.command.unknown", role + " " + line + " " + response);
			}

			var state = await fixture.ReadAsync(url, "retired-command", token);
			context.Read(role + " native routes", state);
			Require(Flag(state, "registered") && Flag(state, "control") && Number(state, "rows") == 0
				&& !Flag(state, "completed") && !Flag(state, "described") && !Flag(state, "visualEffect"), role + " mode " + state);
			var player = await UntilAsync(() => fixture.ReadAsync(url, "character-read", token),
				s => Text(s, "charType") == local && Text(s, "remoteCharTypes") == remote, role + " characters", token);
			context.Note(role + " has character " + Text(player, "charType") + " and sees " + Text(player, "remoteCharTypes"));
		}
	}

	private static bool Flag(JsonElement row, string name) => row.GetProperty(name).GetBoolean();
}
