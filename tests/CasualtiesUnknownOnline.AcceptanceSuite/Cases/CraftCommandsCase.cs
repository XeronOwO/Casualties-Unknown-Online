using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class CraftCommandsCase : AcceptanceCase
{
	public override string Name => "craft-commands";
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		var host = context.Session.HostUrl;
		var guest = context.Session.MemberUrl;
		var member = context.MemberId;
		var fixture = new RemoteInventoryFixture(context);
		Task<JsonElement> Run(string peer, string line, CancellationToken ct) => fixture.ReadAsync(peer, "console-run", ct, ("line", line));
		Task<JsonElement> State(string peer) => fixture.ReadAsync(peer, "craft-surgery", token, ("mode", "read"));
		Task<JsonElement> Registry(string peer, CancellationToken ct) => fixture.ReadAsync(peer, "console-registry", ct);
		Task<JsonElement> Rules(CancellationToken ct) => fixture.ReadAsync(host, "host-rules-read", ct);
		static bool Flag(JsonElement state, string key) => state.GetProperty(key).GetBoolean();
		static bool Has(JsonElement state, string cmd) => Text(state, "names").Split(',').Contains(cmd);
		static bool HasItem(JsonElement state, string item) => state.GetProperty("items").EnumerateArray().Any(v => v.GetString() == item);
		async Task Pair(string label, Func<JsonElement, bool> matches)
		{
			var sides = await Task.WhenAll(new[] { host, guest }.Select(peer => UntilAsync(() => State(peer), matches,
				label + (peer == host ? " host" : " guest"), token)));
			context.Read(label + " host", sides[0]);
			context.Read(label + " guest", sides[1]);
		}

		var commands = await Registry(host, token);
		if (!Has(commands, "blueblood") && !Has(commands, "casualties_craft_blueblood"))
		{
			context.Read("Casualties Craft is absent from this edition", commands);
			return;
		}
		foreach (var action in new[] { "locate_lime_lifepod", "blueblood", "unlock_brainsurgery", "brainsurgery_prepared",
			"level_18", "level_21", "level_25", "oploots" })
		{
			Require(Has(commands, action) && !Has(commands, "casualties_craft_" + action), "registration for " + action);
		}
		var enabled = Flag(await Rules(token), "allowMemberCheatVerbs");
		var granted = Flag(await Registry(guest, token), "canGive");
		try
		{
			if (!enabled)
			{
				await Run(host, "/gamerule allowMemberCheatVerbs true", token);
				await UntilAsync(() => Rules(token), r => Flag(r, "allowMemberCheatVerbs"), "member cheat policy", token);
			}
			if (!granted)
			{
				await Run(host, "/op " + member, token);
			}
			await UntilAsync(() => Registry(guest, token), r => Has(r, "blueblood"), "guest grant", token);
			await Run(guest, "/blueblood setvolume 275", token);
			await UntilAsync(() => State(guest), r => Number(r, "blood") is > 250 and <= 275, "guest self", token);
			Require(Number(await State(host), "blood") == 0, "guest default changed the host");
			await Run(host, "/blueblood addvolume 350 @a", token);
			await Pair("both infused", r => Number(r, "blood") > 300);
			await Run(guest, "/blueblood query @a", token);
			var query = await UntilAsync(() => Registry(guest, token), r => Text(r, "key") == "casualties_craft.command.volume",
				"query reply", token);
			context.Read("guest query", query);
			var recent = await fixture.ReadAsync(guest, "console-read", token, ("count", "2"));
			var rows = recent.GetProperty("lines").EnumerateArray().Select(r => r.GetString()!).ToArray();
			var hostName = Text(commands, "actor");
			var guestName = Text(query, "actor");
			Require(rows.Length == 2 && rows[0] != rows[1] && rows.Any(row => row.Contains(hostName, StringComparison.Ordinal))
				&& rows.Any(row => row.Contains(guestName, StringComparison.Ordinal)), "query did not identify both players");
			await Run(guest, "/blueblood remove @a", token);
			await Pair("both cleared", r => Number(r, "blood") == 0);
			await Run(host, "/unlock_brainsurgery @a", token);
			await Pair("recipes known", r => Flag(r, "known"));
			foreach (var level in new[] { 18, 21, 25 })
			{
				await Run(guest, "/level_" + level + " @a", token);
				await Pair("level " + level, r => Number(r, "intelligence") == level);
			}
			var p = await State(host);
			var x = Number(p, "x");
			var y = Number(p, "y");
			await Run(host, FormattableString.Invariant($"/tp {member} {x + 5} {y}"), token);
			await UntilAsync(() => State(guest), r => Math.Abs(Number(r, "x") - x) > 3, "separate patients", token);
			await Run(host, "/brainsurgery_prepared @a", token);
			await Pair("surgical equipment", r => Number(r, "intelligence") == 21 && Number(r, "blood") > 0 && HasItem(r, "chipjammer")
				&& HasItem(r, "nutrientsupplydevice") && HasItem(r, "extracorporealcirculationdevice"));
			foreach (var peer in new[] { host, guest })
			{
				var sites = await UntilAsync(() => fixture.ReadAsync(peer, "craft-structures", token, ("mode", "read"),
					("type", "asepticoperatingtable_building")), s => Number(s, "count") == 2, "two operating tables", token);
				var xs = sites.GetProperty("rows").EnumerateArray().Select(row => Number(row, "x")).ToArray();
				Require(xs.Max() - xs.Min() > 3, "both tables appeared at a stale position");
				context.Read(peer == host ? "host tables" : "guest tables", sites);
			}
			Task<JsonElement> Gear(string side) => fixture.ReadAsync(side, "craft-loadout", token);
			var original = (await Gear(host)).GetProperty("roots").EnumerateArray().Select(x => Text(x, "id")).ToHashSet();
			async Task<int> Unclaimed()
			{
				var result = await context.Session.LogTailAsync(guest, "ItemContainerSync refused", 1, token);
				return result is { } log && int.TryParse(Text(log, "count"), out var count) && count >= 0
					? count : throw new AssertionException("missing guest log");
			}
			var refusals = await Unclaimed();
			await Run(guest, "/oploots @a", token);
			await Pair("expedition equipment", r => Number(r, "intelligence") == 25 && HasItem(r, "materialpouch")
				&& HasItem(r, "brainsurgerykit"));
			var hostGear = await UntilAsync(() => Gear(host), row => Complete(row, original), "host packed gear", token);
			var guestGear = await UntilAsync(() => Gear(guest), row => Complete(row, original), "guest packed gear", token);
			Require(Facts(hostGear, original).SequenceEqual(Facts(guestGear, original)), "gear ownership or contents differ");
			Require(await Unclaimed() == refusals, "the host refused a new container before later inventory repair");
			context.Read("host loadout", hostGear);
			context.Read("guest loadout", guestGear);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(20));
			if (!granted && Flag(await Registry(guest, cleanup.Token), "canGive"))
			{
				await Run(host, "/deop " + member, cleanup.Token);
			}
			if (!enabled && Flag(await Rules(cleanup.Token), "allowMemberCheatVerbs"))
			{
				await Run(host, "/gamerule allowMemberCheatVerbs false", cleanup.Token);
			}
		}
	}

	private static IEnumerable<JsonElement> Added(JsonElement state, HashSet<string> original) =>
		state.GetProperty("roots").EnumerateArray().Where(row => !original.Contains(Text(row, "id")));

	private static IEnumerable<string> Facts(JsonElement state, HashSet<string> original) =>
		Added(state, original).Select(row => row.GetRawText()).Order(StringComparer.Ordinal);

	private static bool Complete(JsonElement state, HashSet<string> original)
	{
		// Starting slots may be full. A loose pack and a worn pack have different custody,
		// but both must have every child in the scene as well as in the replicated state.
		if (state.GetProperty("mismatches").EnumerateArray().Any(x => !original.Contains(x.GetString()!.Split('/')[0])))
		{
			return false;
		}
		var gear = Added(state, original).ToArray();
		var expected = new[] { 1, 6, 7, 9, 9, 10, 16, 21, 38, 60 };
		return gear.Select(row => row.GetProperty("children").GetArrayLength()).Order()
				.SequenceEqual(expected.Concat(expected).Order())
			&& gear.Count(row => Text(row, "name") == "largegravbag") == 6
			&& new[] { "host", "guest" }.All(owner => gear.Any(row => Text(row, "name") == "materialpouch"
				&& Text(row, "owner") == owner && row.GetProperty("children").GetArrayLength() == 38));
	}
}
