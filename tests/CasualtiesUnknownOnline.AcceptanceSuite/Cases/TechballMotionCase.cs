using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class TechballMotionCase : AcceptanceCase
{
	public override string Name => "techball-motion";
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

		var site = await Read(host, "place");
		x = Text(site, "x");
		y = Text(site, "y");
		var initial = await UntilAsync(() => Read(host), Frozen, "host frozen", token);
		var key = Text(initial, "key");
		await UntilAsync(() => Read(guest), r => Frozen(r) && Text(r, "key") == key, "member frozen", token);
		context.Read("frozen capsule", initial);

		await Read(guest, "approach");
		var moving = await UntilAsync(() => Read(host), r => Text(r, "key") == key && Number(r, "distance") > 32
			&& Number(r, "offset") > 1f && !r.GetProperty("frozen").GetBoolean(), "host sees member wake capsule", token);
		context.Read("member only approach", moving);
		var followed = await UntilAsync(() => Read(guest), r => Text(r, "key") == key && Number(r, "offset") > 1f
			&& r.GetProperty("following").GetBoolean(), "member follows same capsule", token);
		context.Read("member in flight", followed);

		var settled = await Read(host, "hold");
		context.Read("host after flight", settled);
		await Read(guest, "skew");
		await CheckPosition("member after displacement");
		await context.RejoinMemberAsync(token);
		await CheckPosition("member rejoined");

		async Task CheckPosition(string label)
		{
			var copy = await UntilAsync(() => Read(guest), r => Text(r, "key") == key && Number(r, "copies") == 1
				&& Math.Abs(Number(r, "x") - Number(settled, "x")) < 0.2f
				&& Math.Abs(Number(r, "y") - Number(settled, "y")) < 0.2f, label, token);
			context.Read(label, copy);
		}

		static bool Frozen(JsonElement r) => Number(r, "copies") == 1 && Text(r, "key").Length > 0
			&& r.GetProperty("frozen").GetBoolean() && Number(r, "offset") < 0.1f;
	}
}
