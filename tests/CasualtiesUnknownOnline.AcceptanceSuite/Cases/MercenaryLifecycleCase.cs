using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.EndingCase;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Change custody before the cut, then exercise both restoration paths on the same pair.</summary>
internal sealed class MercenaryLifecycleCase : AcceptanceCase
{
	public override string Name => "merc-lifecycle";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool LeavesTheRunChanged => true;

	// The rejoining guest is a living observer in the final lab, even when the roster looks playable.
	public override CaseLeftovers Leaves => CaseLeftovers.RequiresNewWorld;

	public override Task PrepareWorldAsync(CaseContext context, CancellationToken cancellationToken) =>
		LayerStaging.LeaveEndingLabAsync(context, cancellationToken);

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await CheckBranchAsync(context, hostScarf: false, guestScarf: true, guestFirst: false, cancellationToken,
			transferAndRace: true).ConfigureAwait(false);

		var member = context.MemberId;
		var original = await Read(context, false, cancellationToken).ConfigureAwait(false);
		var hostId = Unsigned(original, "localSteamId");
		await context.RejoinMemberAsync(cancellationToken).ConfigureAwait(false);
		await context.Session.CloseWindowAsync(context.Session.MemberUrl, cancellationToken).ConfigureAwait(false);
		Require(context.MemberId == member, "the returning wearer received a different identity");
		await UntilAsync(context, true, "wearer rejoined during playback",
			state => Text(state, "route") == "Merc" && Flag(state, "active") && Flag(state, "textVisible")
				&& Number(state, "depth") == 10 && Number(state, "mercRosterCount") == 1, cancellationToken).ConfigureAwait(false);
		var reader = await Read(context, false, cancellationToken).ConfigureAwait(false);
		context.Read("reader after reconnect", reader);
		Require(Flag(reader, "textVisible") && Number(reader, "depth") == 10 && Text(reader, "route") == "SurfaceBreach"
			&& Text(reader, "bodyInstance") == Text(original, "bodyInstance"), "reconnect replaced the host story or body");

		await FinishPersonalRoutesAsync(context, hostMerc: false, guestMerc: true, cancellationToken).ConfigureAwait(false);
		await VerifyLabArrivalAsync(context, hostMerc: false, guestMerc: true, cancellationToken).ConfigureAwait(false);
		await WatchAndStopAsync(context, true, cancellationToken).ConfigureAwait(false);

		await SaveContinueCycle.LeaveWorldAsync(context, cancellationToken).ConfigureAwait(false);
		await SaveContinueCycle.WaitForSubscribedMemberAtMenuAsync(context, member, cancellationToken).ConfigureAwait(false);
		await SaveContinueCycle.ContinueOnlyAsync(context, cancellationToken).ConfigureAwait(false);
		context.Note(await context.Session.WaitForMemberToFollowContinueAsync(member, cancellationToken).ConfigureAwait(false));
		await VerifyLabArrivalAsync(context, hostMerc: false, guestMerc: true, cancellationToken).ConfigureAwait(false);
		await CheckReturningObserverAsync(context, hostId, "Continue", cancellationToken).ConfigureAwait(false);
		await context.RejoinMemberAsync(cancellationToken).ConfigureAwait(false);
		await context.Session.CloseWindowAsync(context.Session.MemberUrl, cancellationToken).ConfigureAwait(false);
		Require(context.MemberId == member, "the lab observer received a different identity");
		await CheckReturningObserverAsync(context, hostId, "lab reconnect", cancellationToken).ConfigureAwait(false);
	}

	internal static async Task PassScarfAsync(CaseContext context, CancellationToken token)
	{
		Task<JsonElement?> Item(bool guest, string mode) =>
			Recipe(context, guest, "item-provide", token, ("type", "mercscarf"), ("mode", mode));

		context.Note(await context.Session.BringTheMemberBesideTheHostAsync("the scarf handoff", token).ConfigureAwait(false));
		var grant = await Item(false, "create").ConfigureAwait(false);
		Require(Flag(grant, "onBody"), "could not prepare the holder: " + grant);
		await UntilAsync(context, true, "guest sees the host holding the scarf",
			state => Flag(state, "remoteScarf") && !Flag(state, "scarf"), token).ConfigureAwait(false);
		var held = await Item(false, "find").ConfigureAwait(false);
		var id = Text(held, "instanceId");
		context.Read("original scarf", held);
		Require(ulong.TryParse(id, out var key) && key != 0, "missing committed scarf identity");
		var drop = await Item(false, "drop").ConfigureAwait(false);
		Require(Flag(drop, "dropped"), "the original holder could not drop the scarf: " + drop);
		foreach (var guest in new[] { false, true })
		{
			await UntilAsync(context, guest, guest ? "guest after drop" : "host after drop",
				state => Flag(state, "ok") && !Flag(state, "scarf") && !Flag(state, "remoteScarf"), token).ConfigureAwait(false);
		}

		var pickup = await Item(true, "pickup").ConfigureAwait(false);
		context.Read("guest picked up the same scarf", pickup);
		Require(Flag(pickup, "onBody") && Text(pickup, "instanceId") == id, "the transfer changed the item: " + pickup);
		var worn = await Recipe(context, true, "surface-ending", token, ("mode", "wear")).ConfigureAwait(false);
		context.Read("guest wears the transferred scarf", worn);
		Require(Flag(worn, "scarfWorn"), "the scarf did not move from a hand to a wearable slot: " + worn);
	}

	internal static async Task WatchAndStopAsync(CaseContext context, bool member, CancellationToken token)
	{
		var peer = await Read(context, !member, token).ConfigureAwait(false);
		var target = Unsigned(peer, "localSteamId");
		await UntilAsync(context, member, "readable paper with watch action",
			state => Flag(state, "watchOffered") && Flag(state, "menuReady"), token).ConfigureAwait(false);
		await Recipe(context, member, "surface-ending", token, ("mode", "menu")).ConfigureAwait(false);
		await UntilAsync(context, member, "receipt follows the other player", state => Following(state, target), token).ConfigureAwait(false);
		var side = member ? context.Session.MemberUrl : context.Session.HostUrl;
		await SpectatorRulesCase.ClickHudAsync(new RemoteInventoryFixture(context), side, "Return", "返回自身", token);
		await UntilAsync(context, member, "Stop restores the paper and watch action",
			state => !Flag(state, "attached") && Flag(state, "watchOffered") && Flag(state, "menuReady"), token).ConfigureAwait(false);
	}

	private static async Task CheckReturningObserverAsync(CaseContext context, ulong target, string entry, CancellationToken token)
	{
		await UntilAsync(context, true, entry + " automatically follows",
			state => Following(state, target) && Flag(state, "departed") && !Flag(state, "bodySimulated")
				&& !Flag(state, "bodyVisible") && Number(state, "mercRosterCount") == 1, token).ConfigureAwait(false);
		await Recipe(context, true, "surface-ending", token, ("mode", "stop")).ConfigureAwait(false);
		var stopped = await UntilAsync(context, true, entry + " returns to observer controls",
			state => !Flag(state, "attached") && Flag(state, "observerHint") && !Flag(state, "endScreenActive"), token).ConfigureAwait(false);
		await UntilAsync(context, true, entry + " respects Stop on later frames",
			state => Number(state, "frame") > Number(stopped, "frame") && Flag(state, "observerHint")
				&& Unsigned(state, "watching") == 0, token).ConfigureAwait(false);
		await Recipe(context, true, "surface-ending", token, ("mode", "resume")).ConfigureAwait(false);
		await UntilAsync(context, true, entry + " can follow again", state => Following(state, target), token).ConfigureAwait(false);
	}

	private static bool Following(JsonElement? state, ulong target) =>
		target != 0 && Unsigned(state, "watching") == target && Flag(state, "attached") && Flag(state, "observer")
		&& !Flag(state, "endScreenActive") && Number(state, "depth") == 11;

	internal static async Task ExitWithoutTargetAsync(CaseContext context, CancellationToken token)
	{
		foreach (var guest in new[] { false, true })
		{
			await UntilAsync(context, guest, guest ? "guest has menu exit" : "host has menu exit",
				state => Flag(state, "observer") && Flag(state, "menuReady") && !Flag(state, "watchOffered")
					&& !Flag(state, "attached") && Number(state, "mercRosterCount") == 2, token).ConfigureAwait(false);
		}
		await Recipe(context, false, "surface-ending", token, ("mode", "menu")).ConfigureAwait(false);
	}

	private static async Task<JsonElement?> UntilAsync(CaseContext context, bool guest, string step,
		Func<JsonElement?, bool> condition, CancellationToken token)
	{
		var result = await WaitAsync(() => Read(context, guest, token), condition, TimeSpan.FromSeconds(18), token).ConfigureAwait(false);
		context.Read(step, result);
		Require(condition(result), step + " failed: " + result);
		return result;
	}
}
