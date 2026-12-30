using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Native middle button and right drag, using only the two clients' staged input.</summary>
internal sealed class DirectGestureCase : AcceptanceCase
{
	public override string Name => "direct-gestures";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var host = context.Session.HostUrl;
		var guest = context.Session.MemberUrl;
		await using var fixture = new RemoteInventoryFixture(context);
		await fixture.PrepareAsync(Name, token);
		await context.WaitForCustodyAsync(token);
		await Task.WhenAll(context.Session.CloseWindowAsync(host, token), context.Session.CloseWindowAsync(guest, token));
		await Task.WhenAll(fixture.ClearAsync(host, token), fixture.ClearAsync(guest, token));
		await fixture.ReadAsync(host, "virtual-input", token, ("mode", "move"), ("x", "920"), ("y", "500"), ("button", "0"));
		await Drag(host, "read");

		await context.Session.ActionAsync(host, "open-window", token);
		await Middle("single", "-", false);
		await context.Session.CloseWindowAsync(host, token);
		await Middle("hold", "-", true);
		var received = await UntilAsync(() => Mark(guest, "read"), s => Text(s, "pings").Contains("Circle", StringComparison.Ordinal), "peer marker", token);
		context.Read("one held press reached the peer", received);
		await UntilAsync(() => Mark(host, "read"), s => Text(s, "pings") == "", "marker expiry", token);
		await UntilAsync(() => Mark(guest, "read"), s => Text(s, "pings") == "", "peer marker expiry", token);

		var far = await Source("far");
		Require(!Flag(far, "inReach"), "unavailable item is in reach");
		await Middle("single", Text(far, "id"), false);
		await Wait(host, Text(far, "id"), s => Flag(s, "ground") && Int(s, "count") == 0, "far item stayed put");
		var pickup = Text(await Source("drop"), "id");
		await Middle("hold", pickup, false);
		await Wait(host, pickup, s => Int(s, "count") == 1, "picked up once");
		await Wait(guest, pickup, s => !Flag(s, "ground") && Int(s, "count") == 0, "peer removed pickup");
		var id = Text(await Source("drop"), "id");
		await Drag(host, "start", id);
		var start = await Wait(host, id, s => Text(s, "drag") == id, "dragged ground item");
		Require(Flag(start, "nativeCue"), "the original outline was not visible before targeting");
		await Drag(host, "cross", id);
		var left = await Visit("crossed without opening");
		Require(!Flag(left, "open") && !Flag(left, "wheel") && !Flag(left, "cue"), "leaving the body kept the hover");
		await Drag(host, "away", id);
		await Drag(host, "release", id);
		await Wait(host, id, s => Text(s, "drag") == "0" && Flag(s, "ground") && !Flag(s, "cue"), "cancelled drop");

		await fixture.RuleAsync("deny", token);
		await Drag(host, "start", id);
		await Wait(host, id, s => Text(s, "drag") == id, "second ground drag");
		await Drag(host, "visit", id);
		var neutral = await Visit("centre stayed neutral");
		Require(Flag(neutral, "wheel") && Flag(neutral, "named") && !Flag(neutral, "scrollHint") && !Flag(neutral, "open"), "missing name or unsolicited open " + neutral);
		await Drag(host, "backpack", id);
		var denied = await Wait(host, id, s => Flag(s, "packDisabled") && Flag(s, "wheel") && Number(s, "hoveringFor") >= 0.4f, "disabled backpack kept its place");
		Require(!Flag(denied, "open") && Flag(denied, "ground") && Number(denied, "left") < 0 && Number(denied, "right") > 0,
			"denied segment changed layout or opened");
		await Drag(host, "away", id);
		await fixture.RuleAsync("allow", token);
		await Drag(host, "visit", id);
		var returned = await Visit("returned with the item");
		Require(Flag(returned, "wheel") && !Flag(returned, "open") && !Flag(returned, "packDisabled")
			&& Number(returned, "left") == Number(denied, "left") && Number(returned, "right") == Number(denied, "right"),
			"access change moved or bypassed the wheel");
		await Drag(host, "backpack", id);
		var opened = await Wait(host, id, s => Flag(s, "open") && !Flag(s, "wheel"), "opened selected backpack");
		await Wait(host, id, s => Number(s, "scale") >= 0.98f, "backpack ring ready");
		await Drag(host, "centre", id);
		Require(Flag(opened, "open") && Text(opened, "focus") == Text(opened, "peer"), "wrong backpack " + opened);
		var centre = await Wait(host, id, s => Number(s, "scale") >= 0.98f && Text(s, "label").Length > 0 && !Flag(s, "truncated"),
			"radial expanded");
		var slot = Int(await Drag(guest, "read", id), "free");
		Require(slot >= 0, "recipient has no empty slot");
		var aimed = await UntilAsync(() => Drag(host, "aim", id, slot), s => Int(s, "cast") == slot, "visible destination", token);
		context.Read("requested native slot", aimed);
		// The pointer can move one rendered frame before the centre label changes to the give action.
		await Wait(host, id, s => Int(s, "cast") == slot && Text(s, "label").Length > 0
			&& Text(s, "label") != Text(centre, "label") && !Flag(s, "truncated"), "visible give action and recipient");
		await Drag(host, "release", id);
		await Wait(guest, id, s => Int(s, "owned") == slot && Int(s, "count") == 1, "recipient custody");
		await Wait(host, id, s => Text(s, "drag") == "0" && !Flag(s, "ground") && Int(s, "count") == 0, "former owner clear");
		await fixture.GestureAsync(host, "close", token);

		var self = Text(await Source("drop"), "id");
		await Drag(host, "start", self);
		await Wait(host, self, s => Text(s, "drag") == self, "self ground drag");
		await Drag(host, "self", self);
		await Wait(host, self, s => Flag(s, "open") && Text(s, "focus") == "0" && Number(s, "scale") >= 0.98f, "native local ring");
		await Drag(host, "away", self);
		await Drag(host, "release", self);
		await Wait(host, self, s => Text(s, "drag") == "0", "self release");
		await fixture.GestureAsync(host, "close", token);

		for (var i = 0; i < 8 && Int(await Drag(host, "read"), "free") >= 0; i++)
		{
			await fixture.ReadAsync(host, "item-provide", token, ("mode", "create"), ("type", "bandage"));
		}

		var full = await Drag(host, "read", self);
		Require(Int(full, "free") == -1 && Flag(full, "ground") && Flag(full, "inReach"), "full inventory setup failed");
		await Middle("hold", Text(full, "id"), false);
		await Wait(host, Text(full, "id"), s => Flag(s, "ground") && Int(s, "count") == 0, "full inventory retained item");

		Task<JsonElement> Drag(string url, string mode, string item = "0", int index = -1) =>
			fixture.ReadAsync(url, "drag-hover", token, ("mode", mode), ("id", item), ("slot", index.ToString(CultureInfo.InvariantCulture)));

		async Task<JsonElement> Visit(string label)
		{
			var visit = await Wait(host, id, s => Text(s, "events").Contains("end", StringComparison.Ordinal), label);
			Require(Text(visit, "events").Contains("outline", StringComparison.Ordinal), "no remote preview during " + label + " " + visit);
			return visit;
		}

		async Task<JsonElement> Source(string mode)
		{
			await Drag(host, mode);
			var source = await UntilAsync(() => Drag(host, "source"), s => Text(s, "id") != "0" && Number(s, "y") > 0f && Flag(s, "ground"), "registered item", token);
			await Wait(guest, Text(source, "id"), s => Flag(s, "ground"), "peer received source");
			return source;
		}

		async Task<JsonElement> Wait(string url, string item, Func<JsonElement, bool> ready, string label)
		{
			var row = await UntilAsync(() => Drag(url, "read", item), ready, label, token);
			context.Read(label, row);
			return row;
		}

		Task<JsonElement> Mark(string url, string mode, string item = "-") =>
			fixture.ReadAsync(url, "marker-gesture", token, ("mode", mode), ("x", "920"), ("y", "500"), ("item", item));

		async Task Middle(string mode, string item, bool marker)
		{
			var before = await Mark(host, mode, item);
			context.Read(mode + " over " + item, before);
			var after = await UntilAsync(() => Mark(host, "read"), s => Text(s, "events").Contains(" up", StringComparison.Ordinal), "button up", token);
			context.Read("middle result", after);
			Require(marker ? Text(after, "pings").Split(',').Length == 1 && Text(after, "pings").Contains("Circle", StringComparison.Ordinal)
				: Text(after, "pings") == "" && !Text(after, "events").Contains("Circle", StringComparison.Ordinal), "unexpected marker result " + after);
		}

		static bool Flag(JsonElement row, string key) => row.GetProperty(key).GetBoolean();
		static int Int(JsonElement row, string key) => row.GetProperty(key).GetInt32();
	}
}
