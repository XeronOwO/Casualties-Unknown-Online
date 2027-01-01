using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class SpentHazardCase : AcceptanceCase
{
	public override string Name => "spent-hazards";
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		var fixture = new RemoteInventoryFixture(context);
		var host = context.Session.HostUrl;
		var guest = context.Session.MemberUrl;
		var x = "0";
		var y = "0";
		Task<JsonElement> Probe(string peer, string mode) => fixture.ReadAsync(peer, "spent-hazards", token,
			("mode", mode), ("x", x), ("y", y), ("guest", context.MemberId));

		var cx = "0";
		var cy = "0";
		Task<JsonElement> Crystal(string peer, string mode) => fixture.ReadAsync(peer, "crystal-mimic", token,
			("mode", mode), ("x", cx), ("y", cy));

		var start = await Probe(host, "select");
		x = Text(start, "x");
		y = Text(start, "y");
		await Probe(host, "repair");
		await UntilAsync(() => Probe(guest, "read"), row => row.GetProperty("free").GetBoolean()
			&& !row.GetProperty("spent").GetBoolean(), "missing active trap materialized", token);
		Require(IsClamped(await Probe(guest, "clamp"), true), "member failed to clamp the selected trap");
		await UntilAsync(() => Probe(host, "read"), row => IsClamped(row, true), "host clamp", token);
		await Probe(host, "stage");
		var local = await Probe(guest, "local");
		Require(Number(local, "hatched") == 1 && Number(local, "live") == 1, "both local nests must start live");
		using var launch = JsonDocument.Parse(File.ReadAllText(context.PidsPath ?? throw new AssertionException("requires owned clients")));
		var root = launch.RootElement.GetProperty("guest").GetProperty("root").GetString()!;
		var log = Path.Combine(root, "BepInEx", "logs", "latest.log");
		var mark = AcceptanceLog.Mark(log);
		await Repair("clamped", true);
		Require(IsClamped(await Probe(guest, "release"), false), "released trap rearmed");
		await UntilAsync(() => Probe(host, "read"), row => IsClamped(row, false), "host release", token);
		await Repair("released", false);
		await Repair("repeated", false);
		await CheckMimics();
		await context.RejoinMemberAsync(token);
		await CheckPair("rejoined", false);
		foreach (var peer in new[] { host, guest })
		{
			var remaining = await UntilAsync(() => Crystal(peer, "read"), row => Matches(row, 0, false), "empty site after rejoin", token);
			context.Read((peer == host ? "host " : "member ") + "retired crystal after rejoin", remaining);
		}
		Require((await Crystal(guest, "neighbour")).GetProperty("triggered").GetBoolean(), "live neighbour cannot trigger");
		await UntilAsync(() => Crystal(host, "read"), row => row.GetProperty("triggered").GetBoolean(), "host neighbour", token);

		Require(AcceptanceLog.Find(log, mark, "has no entity", "already gone — no BearTrap", "already gone — no CaveTickSpawner",
			"[TrapLayout] cannot restore", "[TrapLayout] unexpected prefab") is null, "guest reported a missing placement during repair");

		static bool Matches(JsonElement row, int copies, bool spent) =>
			Number(row, "copies") == copies && Number(row, "siblings") == 1
			&& row.GetProperty("sibling").GetBoolean() && !row.GetProperty("triggered").GetBoolean()
			&& (copies == 0 || (Number(row, "effects") == 2 && row.GetProperty("mimic").GetBoolean()
				&& row.GetProperty("shy").GetBoolean() && row.GetProperty("spent").GetBoolean() == spent));

		async Task CheckMimics()
		{
			var stage = await Crystal(host, "stage");
			cx = Text(stage, "x");
			cy = Text(stage, "y");
			Require(Matches(stage, 1, false), "native mimic fixture");
			var first = await Sync("live", 1, false);
			var trimmed = await Crystal(guest, "partial");
			Require(!trimmed.GetProperty("shy").GetBoolean(), "partial fixture");
			var complete = await Sync("partial", 1, false);
			Require(Number(complete, "id") == Number(first, "id"), "partial repair replaced a live mimic");
			var before = AcceptanceLog.Mark(log);
			var hit = await Crystal(guest, "hit");
			Require(Matches(hit, 1, true) && Number(hit, "enemies") > Number(first, "enemies"), "attack did not trigger the encounter");
			var applied = await UntilAsync(() => Crystal(host, "read"), row => Matches(row, 1, true)
				&& Number(row, "enemies") > Number(stage, "enemies"), "host mimic and enemies", token);
			context.Read("host single encounter", applied);
			context.Read("member single encounter", hit);
			await Crystal(guest, "remove");
			await UntilAsync(() => Crystal(guest, "read"), row => Matches(row, 0, false) && Number(row, "laughs") == 0, "removed member copy", token);
			var repaired = await Sync("spent", 1, true);
			var again = await Sync("spent repeated", 1, true);
			Require(Number(repaired, "id") != Number(first, "id") && Number(repaired, "id") == Number(again, "id")
				&& Number(again, "neighbour") == Number(first, "neighbour"), "unstable mount identity");
			var retry = await Crystal(guest, "hit");
			Require(Number(retry, "laughs") == 0 && Number(retry, "enemies") <= Number(hit, "enemies"), "repeated encounter");
			Require(AcceptanceLog.Count(log, before, "reporting crystalenemy at") == Number(hit, "enemies") - Number(first, "enemies"),
				"repair emitted extra enemy reports");
			await context.RejoinMemberAsync(token);
			var returned = await UntilAsync(() => Crystal(guest, "read"), row => Matches(row, 1, true), "spent crystal after rejoin", token);
			Require(Number(returned, "laughs") == 0, "a historical encounter replayed its cue");
			context.Read("member spent after rejoin", returned);
			await Crystal(host, "remove");
			await UntilAsync(() => Crystal(host, "read"), row => Matches(row, 0, false), "retired host copy", token);
			await Sync("retired", 0, false);
			await Sync("retired repeated", 0, false);

			async Task<JsonElement> Sync(string label, int count, bool spent)
			{
				await Repair("alongside " + label, false);
				var result = await UntilAsync(() => Crystal(guest, "read"), row => Matches(row, count, spent), label, token);
				context.Read("member crystal " + label, result);
				return result;
			}
		}

		async Task Repair(string label, bool closed)
		{
			var before = AcceptanceLog.Mark(log);
			await Probe(host, "repair");
			Require(await AcceptanceLog.WaitAsync(log, before, "[TrapLayout] aligning", TimeSpan.FromSeconds(8), token) is not null,
				"guest did not receive the repair layout");
			await CheckPair(label, closed);
		}

		async Task CheckPair(string label, bool closed)
		{
			foreach (var peer in new[] { host, guest })
			{
				var result = await UntilAsync(() => Probe(peer, "read"), row => IsClamped(row, closed)
					&& Number(row, "hatched") == 0 && Number(row, "live") == 1 && Number(row, "siblings") == 1 && Number(row, "lost") == 0,
					"spent sites and live neighbour " + label, token);
				context.Read((peer == host ? "host " : "member ") + label, result);
			}
		}

		static bool IsClamped(JsonElement row, bool closed) =>
			row.GetProperty("spent").GetBoolean() && row.GetProperty("closed").GetBoolean() == closed && row.GetProperty("free").GetBoolean();
	}
}
