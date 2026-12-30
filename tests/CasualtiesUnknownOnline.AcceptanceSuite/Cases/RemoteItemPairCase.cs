using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Combine partial stacks and move a starred battery across bodies, then unload and reuse the cell.</summary>
internal sealed class RemoteItemPairCase : AcceptanceCase
{
	public override string Name => "remote-item-pair";
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Position | CaseLeftovers.Rules;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var token = cancellationToken;
		var host = context.Session.HostUrl;
		var guest = context.Session.MemberUrl;
		await using var fixture = new RemoteInventoryFixture(context);
		await fixture.PrepareAsync(Name, token);
		var errors = new List<string>();
		await RunPairAsync(guest, host, "guest");
		await RunPairAsync(host, guest, "host");
		Require(errors.Count == 0, string.Join(", ", errors));

		async Task RunPairAsync(string viewer, string owner, string role)
		{
			var from = viewer == host ? fixture.HostId : fixture.GuestId;
			var to = owner == host ? fixture.HostId : fixture.GuestId;
			string source, target;
			foreach (var kind in new[] { "bandage", "tweezers" })
			{
				var stacks = await StageAsync(kind + "-source", kind + "-target");
				source = Text(stacks[0], "id");
				target = Text(stacks[1], "id");
				await VerifyAsync(kind + " before merge", [source, target], row =>
					Carried(row, source, from, kind, 0.75f, stacks[0]) && Carried(row, target, to, kind, 0.5f, stacks[1]));
				if (kind == "bandage")
				{
					// A local panel opens over the teammate slot after the raycast. Neither
					// body may pay for a merge against a display object. Retry on the same pair.
					var blocked = await fixture.ReleaseAsync(viewer, "local" + Text(stacks[0], "slot"), target, to,
						role + " covered release", token, coverSlot: true);
					Require(Text(blocked, "dragAfter") == "none" && blocked.GetProperty("castItemProxy").GetBoolean(),
						"covered release did not end on the teammate's slot " + blocked);
					await VerifyAsync("covered bandages", [source, target], row =>
						Carried(row, source, from, kind, 0.75f, stacks[0]) && Carried(row, target, to, kind, 0.5f, stacks[1]));
				}
				await ReleaseAsync(kind + " combine", "local" + Text(stacks[0], "slot"));
				await VerifyAsync(kind + " after merge", [source, target], row =>
					Carried(row, source, from, kind, 0.25f, stacks[0]) && Carried(row, target, to, kind, 1f, stacks[1]));
				await SoundsAsync(kind + " combined", "combine", 1);
				await fixture.GestureAsync(viewer, "close", token);
			}

			var pair = await StageAsync("smallbattery", "flashlight");
			source = Text(pair[0], "id");
			target = Text(pair[1], "id");
			await VerifyAsync("empty", [source, target], row => Cell(row, source, from) && Device(row, false));
			await ReleaseAsync("insert", "local" + Text(pair[0], "slot"));
			await VerifyAsync("charged", [source, target], row => Terminal(row, source) && Device(row, true) && Cells(row).Length == 0);
			await SoundsAsync("inserted", "batteryinsert", 1);
			var tool = await ItemAsync(viewer, "wrench");
			var wrench = Text(tool, "id");
			await VerifyAsync("tool ready", [wrench], Tool);
			await ReleaseAsync("remove", "local" + Text(tool, "slot"));
			var unloaded = await UntilAsync(() => ItemAsync(owner, "read", target), row =>
				Device(row, false) && Cells(row) is [not "0"], role + " ejected cell", token);
			var ejected = Cells(unloaded).Single();
			Require(ejected != source, "the consumed battery must not be revived");
			await VerifyAsync("unloaded", [source, target, wrench, ejected], row =>
				Terminal(row, source) && Tool(row) && Device(row, false) && Cell(row, ejected, to));
			await SoundsAsync("removed", "batteryinsert", 2);
			await ReleaseAsync("reinsert", ejected);
			await VerifyAsync("reinserted", [source, target, wrench, ejected], Complete);
			await SoundsAsync("reinserted", "batteryinsert", 3);
			if (owner == guest)
			{
				foreach (var expected in new[] { 1, 2, 3, 0 })
				{
					var toggled = await ItemAsync(owner, "toggle", target);
					Require(Number(toggled, "state") == expected, "flashlight toggle missed " + toggled);
					var labels = await Task.WhenAll(LabelAsync(owner, "owner-label"), LabelAsync(viewer, "remote-label"));
					context.Read("owner flashlight " + expected, labels[0]);
					context.Read("displayed flashlight " + expected, labels[1]);

					Task<JsonElement> LabelAsync(string url, string mode) => UntilAsync(() => ItemAsync(url, mode, target),
						row => Number(row, "state") == expected && row.GetProperty("localized").GetBoolean(), mode + " " + expected, token);
				}
			}
			await fixture.GestureAsync(viewer, "close", token);
			if (owner == guest)
			{
				await ResetSoundsAsync();
				await context.RejoinMemberAsync(token);
				to = fixture.GuestId;
				await VerifyAsync("rejoined", [target, wrench], row => Tool(row) && Device(row, true, true) && Cells(row).Length == 0);
				await SoundsAsync("rejoined", "batteryinsert", 0);
			}

			bool Tool(JsonElement row) => Carried(row, wrench, from, "wrench", 1f, tool);
			bool Complete(JsonElement row) => Terminal(row, source) && Terminal(row, ejected) && Device(row, true) && Tool(row) && Cells(row).Length == 0;
			bool Device(JsonElement row, bool loaded, bool used = false)
			{
				var device = Item(row, target);
				var cell = loaded ? "smallbattery" : "";
				var capacity = loaded ? 50f : 0f;
				var charge = used ? Number(device, "fill") : loaded ? 0.375f : 0f;
				return (!used || charge is > 0.365f and <= 0.375f) && Carried(row, target, to, "flashlight", charge, pair[1])
					&& Text(device, "cell") == cell && Number(device, "capacity") == capacity && device.GetProperty("starred").GetBoolean() == loaded
					&& (!device.GetProperty("local").GetBoolean() || (Text(device, "liveCell") == cell && Number(device, "liveCapacity") == capacity
						&& device.GetProperty("liveStarred").GetBoolean() == loaded));
			}

			async Task<JsonElement[]> StageAsync(string left, string right)
			{
				await Task.WhenAll(fixture.ClearAsync(viewer, token), fixture.ClearAsync(owner, token));
				var start = await Task.WhenAll(ItemAsync(viewer, left), ItemAsync(owner, right));
				await fixture.ReadAsync(viewer, "virtual-input", token, ("mode", "move"), ("x", Text(start[0], "x")), ("y", Text(start[0], "y")), ("button", "0"));
				await ResetSoundsAsync();
				await fixture.GestureAsync(viewer, "open", token);
				return start;
			}

			Task ReleaseAsync(string step, string slot) => fixture.ReleaseAsync(viewer, slot, target, to, role + " " + step, token);

			async Task VerifyAsync(string step, string[] ids, Func<JsonElement, bool> matches)
			{
				var keys = string.Join(',', ids);
				var pairReadings = await Task.WhenAll(ObserveAsync(viewer, from), ObserveAsync(owner, to));
				context.Read(role + " " + step + " operator", pairReadings[0]);
				context.Read(role + " " + step + " receiver", pairReadings[1]);

				Task<JsonElement> ObserveAsync(string url, string peer) => UntilAsync(() => ItemAsync(url, "read", keys),
					row => row.GetProperty("rows").GetArrayLength() == ids.Length && matches(row)
						&& row.GetProperty("rows").EnumerateArray().All(item => item.GetProperty("local").GetBoolean() == (Text(item, "owner") == peer && Text(item, "place") == "Carried")),
					role + " " + step + (url == viewer ? " operator" : " receiver"), token);
			}

			async Task SoundsAsync(string step, string clip, int expected)
			{
				var sounds = await Task.WhenAll(SoundAsync(viewer, "read", clip), SoundAsync(owner, "read", clip));
				for (var i = 0; i < sounds.Length; i++)
				{
					var label = role + " " + step + (i == 0 ? " operator sound" : " receiver sound");
					context.Read(label, sounds[i]);
					var actual = Text(sounds[i], "line").Count(c => c == '@');
					if (actual != expected)
					{
						errors.Add($"{label} heard {actual}, expected {expected}");
					}
				}
			}
		}

		Task ResetSoundsAsync() => Task.WhenAll(SoundAsync(host, "start", ""), SoundAsync(guest, "start", ""));
		Task<JsonElement> SoundAsync(string url, string mode, string clip) => fixture.ReadAsync(url, "sound-log", token, ("mode", mode), ("match", clip));
		Task<JsonElement> ItemAsync(string url, string mode, string ids = "") => fixture.ReadAsync(url, "remote-pair", token, ("mode", mode), ("ids", ids));
	}

	private static string[] Cells(JsonElement row) => [.. row.GetProperty("cells").EnumerateArray().Select(cell => cell.GetString()!)];
	private static JsonElement Item(JsonElement row, string key) => row.GetProperty("rows").EnumerateArray().Single(item => Text(item, "id") == key);
	private static bool Terminal(JsonElement row, string key) => Text(Item(row, key), "place") == "Terminal";

	private static bool Carried(JsonElement row, string key, string owner, string type, float condition, JsonElement? before = null)
	{
		var item = Item(row, key);
		return Text(item, "place") == "Carried" && Text(item, "owner") == owner && Text(item, "type") == type
			&& Math.Abs(Number(item, "fill") - condition) < 0.001f && (!item.GetProperty("local").GetBoolean()
				|| (Math.Abs(Number(item, "liveFill") - condition) < 0.001f && (before == null || Text(item, "at") == Text(before.Value, "slot"))));
	}

	private static bool Cell(JsonElement row, string key, string owner)
	{
		var item = Item(row, key);
		return Carried(row, key, owner, "smallbattery", 0.375f) && item.GetProperty("favourite").GetBoolean()
			&& (item.GetProperty("local").GetBoolean() ? item.GetProperty("liveFavourite").GetBoolean() && Cells(row).SequenceEqual([key]) : Cells(row).Length == 0);
	}
}
