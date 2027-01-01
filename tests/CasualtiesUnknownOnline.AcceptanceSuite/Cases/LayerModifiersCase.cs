using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class LayerModifiersCase : AcceptanceCase
{
	public override string Name => "layer-modifiers";
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		var host = context.Session.HostUrl;
		var member = context.Session.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		Task<JsonElement> Read(string peer) => fixture.ReadAsync(peer, "layer-effects", token);
		static bool Flag(JsonElement row, string key) => row.GetProperty(key).GetBoolean();
		static bool Active(JsonElement row, int index) => (row.GetProperty("active").GetInt32() & (1 << index)) != 0;
		static bool Near(JsonElement row, string key, float value) => Math.Abs(Number(row, key) - value) < 0.01f;
		async Task<JsonElement[]> Check(string stage, Func<JsonElement, bool> verify)
		{
			var pair = await Task.WhenAll(new[] { host, member }.Select(peer =>
				UntilAsync(() => Read(peer), verify, stage + (peer == host ? " host" : " guest"), token)));
			context.Read(stage + " host", pair[0]);
			context.Read(stage + " guest", pair[1]);
			return pair;
		}
		async Task<JsonElement[]> Change(int index, bool enabled, Func<JsonElement, bool>? effect = null)
		{
			var line = "/applylayermodifier " + index + (enabled ? "" : " false");
			var reply = await fixture.ReadAsync(host, "console-run", token, ("line", line));
			Require(Text(reply, "key") == (enabled ? "native.modifier_on" : "native.modifier_off"), line + " refused " + reply);
			return await Check(line, row => Active(row, index) == enabled && (effect?.Invoke(row) ?? true));
		}

		await Change(10, false);
		var initial = await Read(host);
		var former = await Read(member);
		static bool Below(JsonElement row) => Number(row, "offset") < 0 && Number(row, "y") is > 0 and < 0.48f;
		var solar = await Change(10, true, row => Flag(row, "chipsOff") && Below(row));
		var again = await Change(10, true);
		Require(Number(solar[0], "revision") == Number(again[0], "revision"), "second activation reapplied solar flare");
		var off = await Change(10, false, Below);
		Require(Flag(off[0], "chipsOff") == Flag(initial, "chipsOff") && Flag(off[1], "chipsOff") == Flag(former, "chipsOff"),
			"solar flare lost a personal chip setting");

		await Change(1, true, row => Near(row, "heat", 4));
		await Change(2, true, row => !Active(row, 1) && Near(row, "heat", 8));
		await Change(3, true, row => !Active(row, 2) && Near(row, "heat", -4));
		await Change(4, true, row => !Active(row, 3) && Near(row, "heat", -10));
		await Change(2, false, row => Near(row, "heat", -10));
		await Change(4, false, row => Near(row, "heat", 0));
		await Change(0, true, row => Near(row, "fog", 1));
		await Change(7, true, row => Flag(row, "rain") && Near(row, "fog", 1));
		await Change(0, false, row => Flag(row, "rain") && Near(row, "fog", 0.8f));
		await Change(7, false, row => !Flag(row, "rain") && Near(row, "fog", 0));
		await Change(12, true, row => Flag(row, "light"));
		await Change(12, false, row => !Flag(row, "light"));
		await Change(13, true, row => Near(row, "oxygen", 2));
		await Change(13, false, row => Near(row, "oxygen", 1));
		await Change(14, true, row => Near(row, "infection", 0.2f));
		await Change(14, false, row => Near(row, "infection", 1));
		await Change(15, true, row => !Flag(row, "quakes"));
		await Change(15, false, row => Flag(row, "quakes"));
		await Change(16, true, row => Near(row, "mood", 10));
		await Change(17, true, row => Near(row, "mood", -10) && !Active(row, 16));
		await Change(17, false, row => Near(row, "mood", 0));
		var gravity = await Change(11, true, row => Number(row, "gravity") is >= -45 and <= -30);
		var value = Number(gravity[0], "gravity");
		Require(Near(gravity[1], "gravity", value), "gravity differs");
		await Change(10, true, row => Flag(row, "chipsOff"));
		await Change(5, false);
		var water = await Change(5, true, row => Number(row, "added") > 0);
		var mask = Text(water[0], "footprint");
		Require(mask.Length > 0 && Text(water[1], "footprint") == mask, "water placement differs");
		await context.RejoinMemberAsync(token);
		await Check("rejoin", row => Text(row, "footprint") == mask && Active(row, 5) && Active(row, 10)
			&& Flag(row, "chipsOff") && Near(row, "gravity", value));
		await Change(10, false);
		await Change(11, false, row => Near(row, "gravity", -55));
		await Change(5, false);
		await Change(6, true);
		await Change(6, false);
		Task<JsonElement> Census(string peer) => fixture.ReadAsync(peer, "layer-placements", token);
		var baseline = await Census(host);
		foreach (var index in new[] { 8, 9, 18 })
		{
			await Change(index, true);
			await Change(index, false);
		}
		var counts = new[] { "barrels", "medicine", "crawlers", "ore" };
		var placed = await UntilAsync(() => Census(host), now => counts.All(key => Number(now, key) > Number(baseline, key)),
			"placed hazards, medicine and ore", token);
		var received = await UntilAsync(() => Census(member), now => counts.All(key => Number(now, key) == Number(placed, key)),
			"replicated hazards, medicine and ore", token);
		context.Read("before placement", baseline);
		context.Read("host after disabling", placed);
		context.Read("guest after disabling", received);
	}
}
