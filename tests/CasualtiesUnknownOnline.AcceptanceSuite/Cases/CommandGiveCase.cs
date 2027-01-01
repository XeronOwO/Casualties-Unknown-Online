using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class CommandGiveCase : AcceptanceCase
{
	public override string Name => "command-give";
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		var host = context.Session.HostUrl;
		var guest = context.Session.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		var member = context.MemberId;
		Task<JsonElement> Read(string peer, string id) => fixture.ReadAsync(peer, "grant-census", token, ("id", id), ("member", member));
		Task<JsonElement> Command(string peer, string line, CancellationToken ct) => fixture.ReadAsync(peer, "console-run", ct, ("line", line));
		Task<JsonElement> Registry(CancellationToken ct) => fixture.ReadAsync(guest, "console-registry", ct);
		Task<JsonElement> Rules(CancellationToken ct) => fixture.ReadAsync(host, "host-rules-read", ct);
		static string[] Set(JsonElement state, string key) => [.. state.GetProperty(key).EnumerateArray().Select(id => id.GetString()!).Order()];
		static bool Flag(JsonElement state, string key) => state.GetProperty(key).GetBoolean();

		const string type = "plasmacutter";
		await Task.WhenAll(fixture.ClearAsync(host, token), fixture.ClearAsync(guest, token));
		var baseline = await UntilAsync(() => Read(host, type), state => Flag(state, "empty"), "empty recipient snapshot", token);
		var original = Set(baseline, "ids").ToHashSet();
		string[] New(JsonElement state, string key) => [.. Set(state, key).Where(id => !original.Contains(id))];
		var size = (int)Number(baseline, "slots");
		Require(size > 0 && size == Number(await Read(guest, type), "slots"), "different hand capacity");
		var count = size + 2;
		var enabled = Flag(await Rules(token), "allowMemberCheatVerbs");
		var granted = Flag(await Registry(token), "canGive");
		const string grant = "/give @a casualties_unknown:plasmacutter ";
		var bad = await Command(host, grant + "slot 1", token);
		Require(Text(bad, "key") == "console.hint.usage", "obsolete slot argument accepted");
		await Command(host, grant + "0", token);
		await Command(host, "/give @a[id=0] casualties_unknown:plasmacutter 2", token);
		Require(New(await Read(host, type), "ids").Length == 0, "rejected command created items");

		await Command(host, grant + count, token);
		var first = await CheckPair("host group grant", count);
		Require(New(first, "nearby").Length == 4, "overflow did not appear at the recipients");
		Require(Flag(first, "localized") && Text(first, "label") != type, "raw native item ID in the host answer");
		// Model a stale prediction without delaying the network or changing either live inventory.
		var race = await fixture.ReadAsync(host, "grant-stale-hand", token, ("member", member), ("line", grant + "1"));
		Require(Flag(race, "accepted"), "stale slot setup");
		var settled = await CheckPair("recipient lost the predicted hand", count + 1);
		var expected = New(settled, "ids");
		Require(New(first, "ids").All(expected.Contains), "changed an earlier grant");
		await context.RejoinMemberAsync(token);
		var second = await CheckPair("after rejoin", count + 1);
		Require(expected.SequenceEqual(New(second, "ids")), "a grant changed identity after rejoin");

		try
		{
			if (!enabled)
			{
				await Command(host, "/gamerule allowMemberCheatVerbs true", token);
				await UntilAsync(() => Rules(token), row => Flag(row, "allowMemberCheatVerbs"), "rule", token);
			}
			if (!granted)
			{
				await Command(host, "/op " + member, token);
				await UntilAsync(() => Registry(token), row => Flag(row, "canGive"), "guest grant", token);
			}
			var mod = await Read(guest, "chipjammer");
			var withMod = Text(mod, "label").Length > 0;
			var item = withMod ? "chipjammer" : "bandage";
			var address = withMod ? "casualties_craft:chipjammer" : "casualties_unknown:bandage";
			var before = Set(await Read(host, item), "ids");
			await Command(guest, "/give @a " + address + " 2", token);
			foreach (var peer in new[] { guest, host })
			{
				var row = await UntilAsync(() => Read(peer, item), state => Set(state, "ids").Except(before).Count() == 4
					&& (peer != guest || Flag(state, "localized")), "guest group grant " + item, token);
				context.Read(peer == host ? "host after guest grant" : "member after guest grant", row);
				Require(!withMod || Text(row, "label") != item, "raw mod item ID");
			}
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(20));
			if (!granted && Flag(await Registry(cleanup.Token), "canGive"))
			{
				await Command(host, "/deop " + member, cleanup.Token);
			}
			if (!enabled && Flag(await Rules(cleanup.Token), "allowMemberCheatVerbs"))
			{
				await Command(host, "/gamerule allowMemberCheatVerbs false", cleanup.Token);
			}
		}

		async Task<JsonElement> CheckPair(string label, int each)
		{
			var received = new HashSet<string>();
			var rows = new List<JsonElement>();
			foreach (var peer in new[] { host, guest })
			{
				var row = await UntilAsync(() => Read(peer, type), state => New(state, "ids").Length == each * 2
					&& New(state, "held").Length == size && New(state, "loose").Length == (each - size) * 2
					&& New(state, "mine").SequenceEqual(New(state, "held")), label, token);
				context.Read((peer == host ? "host " : "member ") + label, row);
				Require(New(row, "held").All(received.Add), "duplicate carried identity");
				rows.Add(row);
			}
			Require(New(rows[0], "ids").SequenceEqual(New(rows[1], "ids")), "different item sets");
			Require(New(rows[0], "loose").SequenceEqual(New(rows[1], "loose")) && New(rows[0], "loose").All(received.Add), "overflow mismatch");
			Require(New(rows[0], "ids").All(received.Contains), "unplaced grant");
			return rows[0];
		}
	}
}
