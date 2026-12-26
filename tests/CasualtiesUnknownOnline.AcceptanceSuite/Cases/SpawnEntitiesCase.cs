using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class SpawnEntitiesCase : AcceptanceCase
{
	public override string Name => "spawn-entities";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var run = context.Session;
		var host = run.HostUrl;
		var guest = run.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		await context.WaitForCustodyAsync(token);
		context.Note(await run.BringTheMemberBesideTheHostAsync(Name, token));
		await Task.WhenAll(run.CloseWindowAsync(host, token), run.CloseWindowAsync(guest, token));
		var area = await fixture.ReadAsync(guest, "world-commands", token, ("mode", "stage"), ("x", "0"), ("y", "0"));
		var x = area.GetProperty("x").GetInt32();
		var y = area.GetProperty("y").GetInt32();
		var spike = FormattableString.Invariant($"{x + 0.5f},{y + 1.5f}");
		var bear = FormattableString.Invariant($"{x + 2.5f},{y + 1.5f}");
		var middle = FormattableString.Invariant($"{x + 1.5f},{y + 1.5f}");
		var member = context.MemberId;
		var enable = !Flag(await fixture.ReadAsync(host, "host-rules-read", token), "allowMemberCheatVerbs");
		var grant = !Flag(await fixture.ReadAsync(guest, "console-registry", token), "canGive");
		const string spikeId = "casualties_unknown:spikestabber";
		const string bearId = "casualties_unknown:beartrap";
		var identity = "";
		try
		{
			await CheckCatalog(host);
			var unsupported = await Command(host, $"/spawn {spikeId} {spike}", token);
			Require(Text(unsupported, "key") == "summon.answer.requires_ground", "no support was available " + unsupported);
			if (grant)
			{
				var denial = await Command(guest, $"/summon entity {bearId} {bear}", token);
				Require(Text(denial, "key") is "cheat.refused.not_on_roster" or "cheat.refused.switch_closed"
					&& Text(await Read(host), "bearCount") == "0", "ungranted creation " + denial);
			}
			if (enable)
			{
				await Command(host, "/gamerule allowMemberCheatVerbs true", token);
				await UntilAsync(() => fixture.ReadAsync(guest, "host-rules-read", token),
					s => Flag(s, "allowMemberCheatVerbs"), "member rule", token);
			}
			if (grant)
			{
				await Command(host, "/op " + member, token);
				await UntilAsync(() => fixture.ReadAsync(guest, "console-registry", token),
					s => Flag(s, "canGive"), "member permission", token);
			}
			await CheckCatalog(guest);
			await Command(host, $"/fill {x} {y} {x + 2} {y} casualties_unknown:wood", token);
			await Command(host, $"/summon item casualties_unknown:bandage {middle} {{Condition:0.5f}}", token);
			var item = await UntilAsync(() => Read(host), s => Items(s).Any(i => i.EndsWith("/0.5", StringComparison.Ordinal)), "loose bandage", token);
			identity = Items(item).Single(i => i.EndsWith("/0.5", StringComparison.Ordinal)).Split('/')[0];
			await InspectItem(guest, identity, "0.5");
			await Command(host, $"/data modify id {identity} Condition set 0.25f", token);
			await InspectItem(guest, identity, "0.25");
			await Command(host, $"/spawn {spikeId} {spike}", token);
			await Command(guest, $"/summon entity {bearId} {bear}", token);
			await Compare("created", false);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(20));
			if (grant && Flag(await fixture.ReadAsync(guest, "console-registry", cleanup.Token), "canGive"))
			{
				await Command(host, "/deop " + member, cleanup.Token);
			}
			if (enable && Flag(await fixture.ReadAsync(host, "host-rules-read", cleanup.Token), "allowMemberCheatVerbs"))
			{
				await Command(host, "/gamerule allowMemberCheatVerbs false", cleanup.Token);
			}
		}

		await context.RejoinMemberAsync(token);
		Require(context.MemberId == member, "rejoin changed identity");
		await Compare("after rejoin", false);
		await InspectItem(guest, identity, "0.25");
		Require(Flag(await Read(host, "trigger"), "triggered"), "the spike was spent before the host activated it");
		await Compare("activated", true);

		Task<JsonElement> Read(string url, string mode = "read") =>
			fixture.ReadAsync(url, "spawn-entities", token, ("mode", mode),
				("x", x.ToString(CultureInfo.InvariantCulture)), ("y", y.ToString(CultureInfo.InvariantCulture)), ("tracked", identity));

		async Task CheckCatalog(string url)
		{
			var result = await Read(url, "catalog");
			context.Read(url == host ? "host catalog" : "member catalog", result);
			Require(Flag(result, "combined")
				&& Strings(result, "summon").SequenceEqual(["item", "entity"])
				&& Strings(result, "variant").Contains("casualties_unknown:sidestabberflip")
				&& Strings(result, "spike").Contains(spikeId) && Strings(result, "bear").Contains(bearId)
				&& !Strings(result, "wrong").Any() && Strings(result, "bandage").Contains("casualties_unknown:bandage"),
				"wrong groups or missing native prefab " + result);
		}

		async Task<JsonElement> Command(string url, string line, CancellationToken ct)
		{
			var result = await fixture.ReadAsync(url, "console-run", ct, ("line", line));
			context.Read((url == host ? "host " : "member ") + line.Split(' ')[0], result);
			Require(Text(result, "error").Length == 0, "command exception " + result);
			return result;
		}

		async Task InspectItem(string url, string id, string condition)
		{
			context.Read("loose item " + condition, await UntilAsync(() => Read(url),
				s => Items(s).Contains(id + "/" + condition), "replicated loose condition", token));
			var result = await Command(url, $"/data get id {id} Condition", token);
			Require(Text(result, "last").Contains(condition, StringComparison.Ordinal), "item state did not match its physical copy " + result);
		}

		async Task Compare(string phase, bool spent)
		{
			bool Matches(JsonElement row) => Text(row, "spikeCount") == "1" && Text(row, "bearCount") == "1"
				&& Flag(row, "seated") && Flag(row, "spent") == spent;
			var a = await UntilAsync(() => Read(host), Matches, "host " + phase, token);
			var b = await UntilAsync(() => Read(guest), Matches, "guest " + phase, token);
			context.Read("host " + phase, a);
			context.Read("guest " + phase, b);
			Require(Text(a, "spikeKey") == Text(b, "spikeKey") && Text(a, "bearKey") == Text(b, "bearKey")
				&& Text(a, "spikeKey") != Text(a, "bearKey"), "creation identity mismatch");
		}
	}

	private static bool Flag(JsonElement row, string name) => row.GetProperty(name).GetBoolean();
	private static IEnumerable<string> Items(JsonElement row) => Strings(row, "items");
	private static IEnumerable<string> Strings(JsonElement row, string key) => row.GetProperty(key).EnumerateArray().Select(item => item.ToString());
}
