using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class TwoMemberDepartureCase : TwoMemberCase
{
	public override string Name => "two-member-departure";
	public override bool LeavesTheRunChanged => true;

	protected override async Task RunWithSecondMemberAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		var host = session.HostUrl;
		var fixture = new RemoteInventoryFixture(context);
		await session.EnsureMemberAsync(token);
		context.Note(await session.EnsureSecondMemberAsync(token));
		var leaving = Text(await session.ActionAsync(session.AltUrl, "state", token), "steamId");
		var staying = context.MemberId;
		Require(leaving.Length > 0 && leaving != "0" && leaving != staying, "two distinct members required");
		var since = "0";
		var id = "0";
		Task<JsonElement> Traffic() => fixture.ReadAsync(host, "departure-traffic", token,
			("leaving", leaving), ("staying", staying), ("since", since));
		Task<JsonElement> Item(string peer, string mode) => fixture.ReadAsync(peer, "final-use", token,
			("item", "geofruit"), ("mode", mode), ("id", id));
		var active = await Traffic();
		Require(Flag(active, "open") && Flag(active, "listed") && Flag(active, "live"), "two live links required");
		await session.ClearMemberSessionAsync(token, session.AltUrl);
		var closed = await UntilAsync(Traffic, row => !Flag(row, "open"), "closed socket", token);
		Require(Flag(closed, "listed") && Flag(closed, "live"), "missed the grace period");
		since = Text(closed, "start");
		context.Read("link closed", closed);
		id = Text(await Item(host, "place"), "local");
		id = Text(await UntilAsync(() => Item(host, "bind"), row => Text(row, "id") != "0", "bind", token), "id");
		await UntilAsync(() => Item(session.MemberUrl, "read"), row => Number(row, "copies") == 1, "remaining member spawn", token);
		await Item(host, "bite");
		await VerifyPortion(session.MemberUrl, "remaining member");
		Require(Flag(await Traffic(), "listed"), "lost the roster entry before updating the fruit");
		var removed = await session.WaitForMemberRemovedAsync(leaving, token);
		Require(removed is { Length: 1 } && removed[0] == staying, "wrong roster after departure");
		var end = await Traffic();
		context.Read("roster settled", end);
		Require(Number(end, "goneSent") == Number(closed, "goneSent") && Number(end, "goneFailed") == Number(closed, "goneFailed")
			&& Number(end, "liveSent") > Number(closed, "liveSent") && Number(end, "liveFailed") == Number(closed, "liveFailed"),
			"host kept sending to the departed member or failed to serve the remaining one");
		context.Note(await session.EnsureSecondMemberAsync(token));
		Require(Text(await session.ActionAsync(session.AltUrl, "state", token), "steamId") == leaving, "unexpected returning identity");
		await VerifyPortion(session.AltUrl, "returning member");
		await Item(session.AltUrl, "bite");
		foreach (var peer in new[] { host, session.MemberUrl, session.AltUrl })
		{
			await UntilAsync(() => Item(peer, "read"), row => Text(row, "location") == "Terminal" && Number(row, "copies") == 0,
				"removal by returning member", token);
		}

		async Task VerifyPortion(string peer, string label)
		{
			var portion = await UntilAsync(() => Item(peer, "read"), row => Text(row, "location") == "World"
				&& Number(row, "copies") == 1 && Number(row, "native") is > 0.4f and <= 0.5f, label, token);
			context.Read(label, portion);
		}

		static bool Flag(JsonElement row, string key) => row.GetProperty(key).GetBoolean();
	}
}
