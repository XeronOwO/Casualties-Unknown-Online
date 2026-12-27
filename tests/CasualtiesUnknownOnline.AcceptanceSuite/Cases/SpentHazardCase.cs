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
		await context.RejoinMemberAsync(token);
		await CheckPair("rejoined", false);
		Require(AcceptanceLog.Find(log, mark, "has no entity", "already gone — no BearTrap", "already gone — no CaveTickSpawner",
			"[TrapLayout] cannot restore", "[TrapLayout] unexpected prefab") is null, "guest reported a missing placement during repair");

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
