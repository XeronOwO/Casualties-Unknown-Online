using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class CrystalBurnCase : AcceptanceCase
{
	public override string Name => "crystal-burn";
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		var host = context.Session.HostUrl;
		var guest = context.Session.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		var x = "0";
		var y = "0";
		Task<JsonElement> Read(string peer, string mode) =>
			fixture.ReadAsync(peer, Name, token, ("mode", mode), ("x", x), ("y", y));

		var origin = await Read(host, "origin");
		x = Text(origin, "x");
		y = Text(origin, "y");
		await Task.WhenAll(Read(host, "place"), Read(guest, "place"));
		await Check(guest, host, 40, "member");
		await Check(host, guest, 10, "host");

		async Task Check(string source, string remote, int expected, string actor)
		{
			var hit = await Read(source, "touch");
			context.Read(actor + " double contact", hit);
			Require(Number(hit, "health") == expected, "native cooldown " + hit);
			var other = await UntilAsync(() => Read(remote, "read"), r => Number(r, "health") == expected,
				actor + " crystal damage on other client", token);
			context.Read(actor + " peer", other);
			Require(Number(await Read(source, "read"), "health") == expected, "damage echoed to " + actor);
		}
	}
}
