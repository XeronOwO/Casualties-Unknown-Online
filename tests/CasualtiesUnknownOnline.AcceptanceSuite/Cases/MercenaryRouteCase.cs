using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Use a scanner as a guest, continue the same layer, then descend to the first chip site.</summary>
internal sealed class MercenaryRouteCase : AcceptanceCase
{
	public override string Name => "mercenary-route";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	internal static async Task<JsonElement?> StartAndActivateAsync(CaseContext context, CancellationToken cancellationToken, bool compete = false)
	{
		context.Note(await context.Session.StartFreshRunAsync(cancellationToken).ConfigureAwait(false));
		var member = await context.Session.SingleMemberIdAsync(cancellationToken).ConfigureAwait(false)
			?? throw new AssertionException("the scanner case requires one member");
		context.UseMember(member);
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);
		context.Note(await context.Session.BringTheMemberBesideTheHostAsync("scanner activation", cancellationToken,
			allowCloseWithoutSight: false, requireMemberSight: true).ConfigureAwait(false));
		var clear = await context.MemberRecipeAsync("clear-carried", cancellationToken, ("slots", "6")).ConfigureAwait(false);
		Require(Flag(clear, "ok"), "could not clear member slots: " + clear);
		var item = await context.MemberRecipeAsync("item-provide", cancellationToken,
			("mode", "create"), ("type", "nanotechscanner")).ConfigureAwait(false);
		Require(Flag(item, "onBody"), "could not carry the scanner: " + item);
		var before = await WaitAsync(context, false, "viewing the guest scanner", s => Flag(s, "remote"), cancellationToken).ConfigureAwait(false);
		var guest = await WaitAsync(context, true, "holding the scanner", s => Flag(s, "held") && Flag(s, "indicator"), cancellationToken).ConfigureAwait(false);
		Require(!Flag(before, "indicator") && !Flag(before, "active") && !Flag(guest, "active") && Text(guest, "depth") == "0",
			"a remote scanner controlled the host HUD or the run was already active");
		if (compete)
		{
			return await CompeteAsync(context, guest, cancellationToken);
		}
		var use = await GuestAsync("use").ConfigureAwait(false);
		Require(Flag(use, "ok"), "scanner use failed: " + use);
		var host = await WaitAsync(context, false, "after activation", s => Activated(s, member), cancellationToken).ConfigureAwait(false);
		var winner = await WaitAsync(context, true, "after activation", s => Activated(s, member) && Flag(s, "panel"), cancellationToken).ConfigureAwait(false);
		Require(!Flag(host, "indicator") && !Flag(host, "panel") && !Flag(host, "pinned") && Xp(host) == Xp(before)
			&& Flag(winner, "pinned") && Xp(winner) > Xp(guest), "scanner UI or experience went to the wrong client");
		var repeat = await GuestAsync("use").ConfigureAwait(false);
		Require(Xp(repeat) == Xp(winner), "a repeated scanner use awarded additional experience");
		await GuestAsync("close").ConfigureAwait(false);
		return host;

		Task<JsonElement?> GuestAsync(string mode) => context.MemberRecipeAsync("mercenary-route", cancellationToken, ("mode", mode));
	}

	private static async Task<JsonElement?> CompeteAsync(CaseContext context, JsonElement? guest, CancellationToken token)
	{
		var hostId = Text(await context.Session.ActionAsync(context.Session.HostUrl, "state", token), "steamId");
		var clear = await context.RecipeAsync("clear-carried", token, ("slots", "6"));
		Require(Flag(clear, "ok"), "cannot clear host slots");
		var item = await context.RecipeAsync("item-provide", token, ("mode", "create"), ("type", "nanotechscanner"));
		Require(Flag(item, "onBody"), "cannot carry host scanner");
		var before = await WaitAsync(context, false, "holding both scanners", s => Flag(s, "held") && Flag(s, "indicator"), token);
		try
		{
			await context.SetHostDelayAsync("1800", token);
			var first = await context.RecipeAsync("mercenary-route", token, ("mode", "use"));
			var second = await context.MemberRecipeAsync("mercenary-route", token, ("mode", "use"));
			context.Read("host scanner use", first);
			context.Read("guest scanner use before host decision arrived", second);
			Require(Flag(first, "ok") && Flag(second, "ok") && !Flag(second, "active") && !Flag(second, "known")
				&& Xp(second) == Xp(guest), "both scanner activations must start on the locked route");
			await context.SetHostDelayAsync("0", token);
			var host = await WaitAsync(context, false, "won scanner race", s => Activated(s, hostId) && Flag(s, "panel"), token);
			var other = await WaitAsync(context, true, "shared scanner unlock", s => Activated(s, hostId), token);
			Require(Flag(host, "pinned") && Xp(host) > Xp(before) && !Flag(other, "panel") && !Flag(other, "pinned")
				&& Xp(other) == Xp(guest), "scanner competition awarded the wrong player");
			var repeat = await context.MemberRecipeAsync("mercenary-route", token, ("mode", "use"));
			Require(Activated(repeat, hostId) && Xp(repeat) == Xp(guest) && !Flag(repeat, "panel"), "second scanner repeated the unlock");
			return host;
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(12));
			await context.SetHostDelayAsync(null, cleanup.Token);
			await context.RecipeAsync("mercenary-route", cleanup.Token, ("mode", "close"));
		}
	}

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		Require(!string.IsNullOrWhiteSpace(context.SaveRoot), "an isolated save root is required");
		var host = await StartAndActivateAsync(context, cancellationToken).ConfigureAwait(false);
		await SaveContinueCycle.SaveAsync(context, cancellationToken).ConfigureAwait(false);
		context.Note(await SaveContinueCycle.ContinueWithMemberAtMenuAsync(context, cancellationToken).ConfigureAwait(false));
		context.Note(await context.Session.EnsureMemberAsync(cancellationToken).ConfigureAwait(false));
		foreach (var remote in new[] { false, true })
		{
			var restored = await WaitAsync(context, remote, "same layer after Continue", s => Activated(s, context.MemberId), cancellationToken).ConfigureAwait(false);
			Require(Text(restored, "modifier") == Text(host, "modifier") && !Flag(restored, "panel"),
				"Continue changed the modifier or replayed scanner UI");
		}
		var descent = await context.RecipeAsync("stage-layer-descent", cancellationToken, ("depth", "0")).ConfigureAwait(false);
		Require(Flag(descent, "ok"), "descent did not start: " + descent);
		var chips = await Task.WhenAll(ChipAsync(false), ChipAsync(true)).ConfigureAwait(false);
		Require(Text(chips[0], "chipId") == Text(chips[1], "chipId") && Text(chips[0], "chipX") == Text(chips[1], "chipX")
			&& Text(chips[0], "chipY") == Text(chips[1], "chipY")
			&& Flag(chips[0], "marker") && Flag(chips[1], "marker") && Flag(chips[0], "tracked") && Flag(chips[1], "tracked")
			&& Flag(chips[0], "locked") && Flag(chips[1], "locked"), "the two clients disagree on the shared chip or native scanner target");
		await CheckScannerIconsAsync(context, cancellationToken).ConfigureAwait(false);

		var ids = Text(chips[0], "chipIds").Split(',');
		Require(ids.Length == 2 && chips.All(s => Text(s, "positions") == "1")
			&& Text(chips[0], "chipIds") == Text(chips[1], "chipIds"),
			"the host and guest did not see the same two distinct site chips");
		var pile = await context.RecipeAsync("mercenary-route", cancellationToken, ("mode", "pile")).ConfigureAwait(false);
		context.Read("frozen chip stack", pile);
		Require(Flag(pile, "ok") && Text(pile, "checkedCount") == "32", "a buried chip had overlapping or missing hits: " + pile);
		await CollectAsync(context, false, chips[0], cancellationToken).ConfigureAwait(false);
		var remainingId = ids.Single(id => id != Text(chips[0], "chipId"));
		await Task.WhenAll(OneLeft(false), OneLeft(true)).ConfigureAwait(false);
		await SaveContinueCycle.SaveAsync(context, cancellationToken).ConfigureAwait(false);
		context.Note(await SaveContinueCycle.ContinueWithMemberAtMenuAsync(context, cancellationToken).ConfigureAwait(false));
		context.Note(await context.Session.EnsureMemberAsync(cancellationToken).ConfigureAwait(false));
		var remaining = await Task.WhenAll(OneLeft(false), OneLeft(true)).ConfigureAwait(false);
		await CollectAsync(context, true, remaining[1], cancellationToken).ConfigureAwait(false);
		var markers = await Task.WhenAll(WaitForMarkerClear(false), WaitForMarkerClear(true)).ConfigureAwait(false);
		Require(markers.All(state => !Flag(state, "marker") && !Flag(state, "pointed") && !Flag(state, "tracked")),
			"one client retained the native scanner target after the shared chip was picked up: " + string.Join(" | ", markers.Select(s => s!.Value.ToString())));

		Task<JsonElement?> WaitForMarkerClear(bool remote) => WaitAsync(context, remote, "scanner marker clear", s => Text(s, "depth") == "1" && Text(s, "chipCount") == "0" && !Flag(s, "marker") && !Flag(s, "pointed") && !Flag(s, "tracked") && !Flag(s, "icon"), cancellationToken);

		Task<JsonElement?> OneLeft(bool remote) => WaitAsync(context, remote, "one unclaimed site chip",
			s => Text(s, "depth") == "1" && Text(s, "chipCount") == "1" && Text(s, "chipId") == remainingId
				&& SinglePickup(s, "1") && Flag(s, "locked") && Flag(s, "pointed") && Flag(s, "tracked") && Flag(s, "icon") == remote, cancellationToken);
		static bool SinglePickup(JsonElement? state, string count) =>
			Text(state, "exposed") == "1" && Text(state, "visible") == "1" && Text(state, "frozen") == count;
		Task<JsonElement?> ChipAsync(bool remote) => WaitAsync(context, remote, "first chip layer", s => Text(s, "depth") == "1" && Flag(s, "baseline")
			&& Flag(s, "active") && Flag(s, "known") && Text(s, "winner") == "" && Text(s, "chipCount") == "2" && SinglePickup(s, "2")
			&& Text(s, "chipId") is not ("0" or "") && Flag(s, "pointed") && Flag(s, "held") == remote && Flag(s, "icon") == remote, cancellationToken);
	}

	private static async Task CollectAsync(CaseContext context, bool guest, JsonElement? chip, CancellationToken token)
	{
		var url = guest ? context.Session.MemberUrl : context.Session.HostUrl;
		Task<JsonElement?> Place(string mode, CancellationToken ct) => context.Session.RecipeAtAsync(url, "drill-pod-body",
			new Dictionary<string, string>
			{
				["mode"] = mode,
				["x"] = Text(chip, "chipX"),
				["y"] = Text(chip, "chipY"),
				["bodyInstance"] = Text(chip, "bodyInstance"),
			}, ct);

		var placed = await Place("place", token).ConfigureAwait(false);
		Require(Flag(placed, "ok"), "could not reach the site chip: " + placed);
		try
		{
			await WaitAsync(context, guest, "site within active physics range",
				s => Text(s, "chipId") == Text(chip, "chipId") && Flag(s, "inRange"), token).ConfigureAwait(false);
			var pickup = await context.Session.RecipeAtAsync(url, "item-provide", new Dictionary<string, string>
			{
				["type"] = "regenerationchip",
				["mode"] = "pickup-chip",
			}, token).ConfigureAwait(false);
			context.Read(guest ? "guest-picked-chip" : "host-picked-chip", pickup);
			Require(Flag(pickup, "ok") && Flag(pickup, "picked") && Text(pickup, "instanceId") == Text(chip, "chipId"),
				"the native pickup did not take the pointed chip: " + pickup);
		}
		finally
		{
			var restored = await Place("unpin", CancellationToken.None).ConfigureAwait(false);
			Require(Flag(restored, "ok"), "the body did not return to its own simulation");
		}
	}

	private static async Task CheckScannerIconsAsync(CaseContext context, CancellationToken token)
	{
		var second = await context.RecipeAsync("item-provide", token, ("mode", "create"), ("type", "nanotechscanner"));
		Require(Flag(second, "onBody"), "host could not carry a second scanner: " + second);
		await Task.WhenAll(BothHeld(false), BothHeld(true));
		var drop = await context.RecipeAsync("item-provide", token, ("mode", "drop"), ("type", "nanotechscanner"));
		Require(Flag(drop, "dropped"), "host could not drop the second scanner: " + drop);
		await Task.WhenAll(HostDropped(false), HostDropped(true));

		Task<JsonElement?> BothHeld(bool guest) => WaitAsync(context, guest, "both scanner icons visible",
			s => Flag(s, "held") && Flag(s, "remote") && Flag(s, "pointed") && Flag(s, "icon"), token);
		Task<JsonElement?> HostDropped(bool guest) => WaitAsync(context, guest, "host scanner on ground",
			s => Text(s, "loose") is not ("0" or "") && Flag(s, "pointed") && Flag(s, "remote") == !guest
				&& Flag(s, "held") == guest && Flag(s, "icon") == guest, token);
	}

	private static bool Activated(JsonElement? state, string member) => Flag(state, "active") && !Flag(state, "baseline") && Flag(state, "known")
		&& Text(state, "depth") == "0" && Text(state, "cost") == "18" && Text(state, "winner") == member;

	private static async Task<JsonElement?> WaitAsync(CaseContext context, bool remote, string step, Func<JsonElement?, bool> ready, CancellationToken cancellationToken)
	{
		var elapsed = Stopwatch.StartNew();
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
		JsonElement? state;
		do
		{
			state = await (remote ? context.MemberRecipeAsync("mercenary-route", cancellationToken, ("mode", "read"))
				: context.RecipeAsync("mercenary-route", cancellationToken, ("mode", "read"))).ConfigureAwait(false);
			if (Flag(state, "ok") && ready(state))
			{
				context.Read((remote ? "guest " : "host ") + step, state);
				return state;
			}
		} while (elapsed.Elapsed < TimeSpan.FromSeconds(40) && await tick.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
		throw new AssertionException(step + " did not settle: " + state);
	}

	private static string Text(JsonElement? state, string key) => state is { ValueKind: JsonValueKind.Object } row
		&& row.TryGetProperty(key, out var value) ? value.ToString() : "";

	private static bool Flag(JsonElement? state, string key) => Text(state, key) == bool.TrueString;
	private static float Xp(JsonElement? state) => state!.Value.GetProperty("xp").GetSingle();

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
