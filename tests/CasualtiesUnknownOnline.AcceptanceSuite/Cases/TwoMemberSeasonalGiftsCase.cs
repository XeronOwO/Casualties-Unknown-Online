using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class TwoMemberSeasonalGiftsCase : TwoMemberCase
{
	public override string Name => "two-member-seasonal-gifts";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override CaseLeftovers Leaves => CaseLeftovers.RequiresNewWorld;
	public override bool LeavesTheRunChanged => true;

	protected override async Task RunWithSecondMemberAsync(CaseContext context, CancellationToken token)
	{
		var fixture = new RemoteInventoryFixture(context);
		var session = context.Session;
		var host = session.HostUrl;
		var guest = session.MemberUrl;
		await session.EnsureMemberAsync(token);
		var member = context.MemberId;

		Task<JsonElement> Probe(string url, string action = "read") =>
			fixture.ReadAsync(url, "seasonal-gift", token, ("action", action));

		async Task<JsonElement> Check(string url, string label, int count, int available, int opened)
		{
			var row = await UntilAsync(() => Probe(url), state =>
				Number(state, "ground") == count && Number(state, "frozen") == count
				&& state.GetProperty("same").GetBoolean() && state.GetProperty("aligned").GetBoolean()
				&& Number(state, "visible") == available && Number(state, "clickable") == available
				&& (Text(state, "target") != "0") == (available == 1)
				&& Number(state, "held") == 0 && Number(state, "hats") == opened
				&& Number(state, "toys") == opened && (opened == 0 || (Number(state, "variant") >= 0
					&& Number(state, "recorded") == Number(state, "variant"))), label, token);
			context.Read(label, row);
			return row;
		}

		async Task Open(string url, string label, string target)
		{
			var pickup = await Probe(url, "take");
			Require(Text(pickup, "target") == target && Number(pickup, "held") == 1, label + " picked up a different gift");
			await Probe(url, "open");
		}

		if (!(await Probe(host)).GetProperty("holiday").GetBoolean())
		{
			await Check(host, "host outside the holiday", 0, 0, 0);
			await Check(guest, "member outside the holiday", 0, 0, 0);
			context.Note("The native holiday is inactive. Only the absence of seasonal gifts was exercised.");
			return;
		}

		var original = Text(await Check(host, "host at start", 2, 1, 0), "target");
		var second = Text(await Check(guest, "member at start", 2, 1, 0), "target");
		Require(original != second, "both views selected the same gift");
		await Open(guest, "member", second);
		var before = await Check(guest, "member opened", 1, 0, 1);
		var toy = Number(before, "variant");
		var carried = Text(before, "carried");
		Require(!carried.Contains("/0", StringComparison.Ordinal), "member still has unnamed items");
		Require(Text(await Check(host, "host still has a gift", 1, 1, 0), "target") == original, "taking one box replaced the other");

		context.Note(await SaveContinueCycle.LeaveWorldAsync(context, token));
		await SaveContinueCycle.WaitForSubscribedMemberAtMenuAsync(context, member, token);
		context.Note(await SaveContinueCycle.ContinueOnlyAsync(context, token));
		context.Note(await session.WaitForMemberToFollowContinueAsync(member, token));
		await Task.WhenAll(context.WaitForHostBodyAsync(token), context.WaitForMemberBodyAsync(token));
		Require(Text(await Check(host, "host after Continue", 1, 1, 0), "target") == original, "Continue changed the reserved box");
		var restored = await Check(guest, "member after Continue", 1, 0, 1);
		Require(Number(restored, "variant") == toy, "Continue rerolled the toy");
		Require(Text(restored, "carried") == carried, "Continue changed the carried set");
		await context.RejoinMemberAsync(token);
		var rejoined = await Check(guest, "member rejoined", 1, 0, 1);
		Require(Number(rejoined, "variant") == toy, "rejoining rerolled the toy");
		Require(Text(rejoined, "carried") == carried, "rejoining changed the carried set");
		await Open(host, "host", original);
		await Check(host, "host opened", 0, 0, 1);
		await Check(guest, "both opened", 0, 0, 1);

		context.Note(await session.EnsureSecondMemberAsync(token));
		var late = Text(await Check(session.AltUrl, "late entrant", 1, 1, 0), "target");
		Require(late != original && late != second, "late entrant reused a collected identity");
		await Check(host, "host cannot take late gift", 1, 0, 1);
		await Check(guest, "member cannot take late gift", 1, 0, 1);
		await Open(session.AltUrl, "late entrant", late);
		await Check(session.AltUrl, "late entrant opened", 0, 0, 1);
		await Check(host, "final host view", 0, 0, 1);
		await Check(guest, "final member view", 0, 0, 1);
	}
}
