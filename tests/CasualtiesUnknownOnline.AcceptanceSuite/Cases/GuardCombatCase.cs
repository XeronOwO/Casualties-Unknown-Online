using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class GuardCombatCase : AcceptanceCase
{
	public override string Name => "guard-combat";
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
		var gun = "";
		Task<JsonElement> Read(string peer, string mode = "read") =>
			fixture.ReadAsync(peer, Name, token, ("mode", mode), ("x", x), ("y", y), ("gun", gun));

		context.Read("guard created", await Read(host, "place"));
		var peer = await UntilAsync(() => Read(guest), v => Number(v, "count") == 1, "member guard", token);
		context.Read("member guard", peer);
		var drift = await Read(guest, "arm");
		context.Read("member timer", drift);
		var placed = await Read(guest, "line");
		var target = await UntilAsync(() => Read(guest),
			v => Number(v, "frame") > Number(placed, "frame") && v.GetProperty("overlap").GetBoolean(),
			"native body collider at rest", token, 4);
		x = Text(target, "targetX");
		y = Text(target, "targetY");
		var before = Number(target, "skin");
		context.Read("member in line", target);
		var fired = await Read(host, "fire");
		context.Read("host fire", fired);
		// Native spawn protection divides skin damage by 11 for five seconds.
		var other = await UntilAsync(() => Read(guest),
			r => Number(r, "ammo") == 16 && Number(r, "skin") < before &&
				Number(r, "fragments") == Number(target, "fragments") + 2,
			"host shot on member", token);
		context.Read("member after shot", other);
		await Read(guest, "close");
		await Read(host, "swing");
		var swing = await UntilAsync(() => Read(guest), r => r.GetProperty("melee").GetBoolean(), "member sees guard swing", token, 4);
		context.Read("swing start", swing);
		var contact = await UntilAsync(() => Read(guest), r => Number(r, "skin") < Number(swing, "skin") - 4f,
			"member local swing contact", token, 3);
		context.Read("member melee contact", contact);
		context.Read("member hit", await Read(guest, "hit"));
		var hurt = await UntilAsync(() => Read(host), r => Number(r, "health") == 150 && Number(r, "stun") > 1,
			"host guard stunned by member", token, 3);
		context.Read("host stun", hurt);
		context.Read("host lethal hit", await Read(host, "kill"));
		var results = await Task.WhenAll(ReadDefeat(host), ReadDefeat(guest));
		context.Read("host death", results[0]);
		context.Read("member death", results[1]);
		Require(results.All(r => Number(r, "pistols") == 1), "guard dropped extra guns");
		gun = Text(results[0], "pistolId");
		Require(Text(results[1], "pistolId") == gun, "member received a different pistol");
		Require(Number(drift, "ammo") == 17 && Number(other, "ammo") == 16, "independent guard shots");
		await context.RejoinMemberAsync(token);
		var after = await Task.WhenAll(ReadDefeat(host), ReadDefeat(guest));
		context.Read("host after reconnect", after[0]);
		Require(Text(after[0], "pistolId") == gun, "host lost the pistol");
		var restored = after[1];
		context.Read("member rejoined", restored);
		Require(Number(restored, "count") == 1 && Number(restored, "pistols") == 1 && Text(restored, "pistolId") == gun, "guard replayed its drop");

		Task<JsonElement> ReadDefeat(string url) => UntilAsync(() => Read(url),
			r => Number(r, "pistols") > 0 && r.GetProperty("dead").GetBoolean() &&
				(Number(r, "pistols") > 1 || Text(r, "pistolId") != "0"), "guard loot", token, 5);
	}
}
