using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class GunMineCase : AcceptanceCase
{
	public override string Name => "gun-mine";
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
		Task<JsonElement> Read(string peer, string mode = "read") =>
			fixture.ReadAsync(peer, Name, token, ("mode", mode), ("x", x), ("y", y));

		var site = await Read(guest, "origin");
		x = Text(site, "x");
		y = Text(site, "y");
		await Task.WhenAll(Read(host, "place"), Read(guest, "place"));
		var shot = await Read(guest, "touch");
		context.Read("member triggered", shot);
		Require(Number(shot, "cooldown") > 5f, "gun mine did not fire " + shot);
		var seen = await UntilAsync(() => Read(host), r => Number(r, "cooldown") > 0f, "host reload", token, 4);
		context.Read("host gun mine", seen);
		Require(!seen.GetProperty("reloaded").GetBoolean(), "gun mine reload latch missing");
	}
}
