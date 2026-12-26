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
		Require(!string.IsNullOrEmpty(context.SaveRoot), "requires an isolated run");
		try
		{
			await LayerArrivalCharacterClearanceCase.StartMixedCharacterRunAsync(context, "unchipped", token);
			await Task.WhenAll(run.CloseWindowAsync(host, token), run.CloseWindowAsync(guest, token));
			await UntilAsync(() => fixture.ReadAsync(host, "character-read", token),
				s => Text(s, "remoteCharTypes") == "1", "host received the guest character", token);
			var member = (await run.ReadCaseWorldAsync(token)).MemberId ?? throw new AssertionException("missing member");
			context.UseMember(member);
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

				await Check(host, "host");
				await Check(guest, "guest");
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

			await CheckPairAsync("after commands");
			await context.RejoinMemberAsync(token);
			await CheckPairAsync("after rejoining");
			await run.LeaveMemberSessionAndWorldAsync(token);
			Require((await run.WaitForMemberRemovedAsync(member, token)) is { Length: 0 }, "host retained the departing guest");
			var alone = await Command(host, "/spawncharacter 0 player", token);
			Require(Text(alone, "key") == "console.command.unknown", "a lone host regained the solo command");
			await CheckSoloAsync();
		}
		finally
		{
			await LayerArrivalCharacterClearanceCase.RestoreMenuSelectionsAsync(context);
		}

		Task<JsonElement> Rules(CancellationToken ct) => fixture.ReadAsync(host, "host-rules-read", ct);
		Task<JsonElement> Registry(string url, CancellationToken ct) => fixture.ReadAsync(url, "console-registry", ct);
		Task<JsonElement> Command(string url, string line, CancellationToken ct) => fixture.ReadAsync(url, "console-run", ct, ("line", line));

		async Task Check(string url, string role)
		{
			var catalog = await Registry(url, token);
			var names = Text(catalog, "names").Split(',');
			Require(Flag(catalog, "canGive") && !names.Contains("dunemode") && !names.Contains("spawncharacter"), role + " command list");
			foreach (var line in new[] { "/dunemode", "/help DuneMode", "/spawncharacter 0 player", "/help SpawnCharacter" })
			{
				var response = await Command(url, line, token);
				Require(Text(response, "key") == "console.command.unknown" && Text(response, "error") == "", role + " " + line + " " + response);
			}

			foreach (var line in new[] { "DuneMode", "repeat 1 0 dunemode", "SpawnCharacter 2 player", "repeat 1 0 spawncharacter_1_player" })
			{
				var response = await fixture.ReadAsync(url, "native-console-route", token, ("line", line));
				Require(Number(response, "lineDelta") == 1 && Text(response, "lastKey") == "console.command.unknown", role + " " + line + " " + response);
			}

			foreach (var name in new[] { "dunemode", "spawncharacter" })
			{
				var state = await Inspect(url, name);
				context.Read(role + " native routes", state);
				Require(Flag(state, "registered") && Flag(state, "control") && Number(state, "rows") == 0
					&& !Flag(state, "completed") && !Flag(state, "described") && !Flag(state, "visualEffect"), role + " mode " + state);
			}
		}

		Task<JsonElement> Inspect(string url, string name = "spawncharacter") =>
			fixture.ReadAsync(url, "retired-command", token, ("name", name));

		async Task CheckPairAsync(string stage)
		{
			foreach (var (url, role) in new[] { (host, "host"), (guest, "guest") })
			{
				var player = await UntilAsync(() => fixture.ReadAsync(url, "character-read", token),
					s => Flag(s, "hasBody") && Text(s, "remoteCharTypes").Length > 0, role + " characters", token);
				var state = await Inspect(url);
				context.Read(role + " " + stage, state);
				Require(Text(player, "charType") == (url == host ? "2" : "1") && Text(player, "remoteCharTypes") == (url == host ? "1" : "2")
					&& Number(state, "bodies") == 2 && !Flag(state, "completed"), role + " " + stage + " " + player + " " + state);
			}
		}

		async Task CheckSoloAsync()
		{
			await run.CloseWindowAsync(guest, token);
			await run.ActionAsync(guest, "start-run", token);
			try
			{
				await context.WaitForMemberBodyAsync(token);
				var session = await run.ActionAsync(guest, "state", token);
				Require(!Flag(session, "active") && Text(session, "role") == "None", "expected an offline guest");
				var before = await Inspect(guest);
				context.Read("solo before", before);
				Require(Number(before, "bodies") == 1 && Number(before, "rows") == 1 && Flag(before, "completed")
					&& Flag(before, "described"), "native solo command missing");
				await fixture.ReadAsync(guest, "native-console-route", token, ("line", "SpawnCharacter 2 player"));
				var after = await Inspect(guest);
				context.Read("solo after", after);
				Require(Number(after, "bodies") == 2, "native solo command did not create a body");
			}
			finally
			{
				using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(20));
				await run.ActionAsync(guest, "leave-world", cleanup.Token);
				Require(await run.WaitWorldExitAsync(guest, cleanup.Token), "failed to leave the solo world");
			}
		}
	}

	private static bool Flag(JsonElement row, string name) => row.GetProperty(name).GetBoolean();
}
