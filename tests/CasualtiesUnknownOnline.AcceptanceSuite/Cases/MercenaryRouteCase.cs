using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Use a scanner as a guest, continue the same layer, then descend to the first chip site.</summary>
internal sealed class MercenaryRouteCase : AcceptanceCase
{
	public override string Name => "mercenary-route";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		Require(!string.IsNullOrWhiteSpace(context.SaveRoot), "an isolated save root is required");
		var member = await context.Session.SingleMemberIdAsync(cancellationToken).ConfigureAwait(false)
			?? throw new AssertionException("the scanner case requires one member");
		context.UseMember(member);
		context.Note(await context.Session.RestartRunAsync(cancellationToken).ConfigureAwait(false));
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);
		context.Note(await context.Session.BringTheMemberBesideTheHostAsync(Name, cancellationToken,
			allowCloseWithoutSight: false, requireMemberSight: true).ConfigureAwait(false));
		var clear = await context.MemberRecipeAsync("clear-carried", cancellationToken, ("slots", "6")).ConfigureAwait(false);
		Require(Flag(clear, "ok"), "could not clear member slots: " + clear);
		var item = await context.MemberRecipeAsync("item-provide", cancellationToken,
			("mode", "create"), ("type", "nanotechscanner")).ConfigureAwait(false);
		Require(Flag(item, "onBody"), "could not carry the scanner: " + item);
		var before = await WaitAsync(false, "viewing the guest scanner", s => Flag(s, "remote")).ConfigureAwait(false);
		var guest = await WaitAsync(true, "holding the scanner", s => Flag(s, "held") && Flag(s, "indicator")).ConfigureAwait(false);
		Require(!Flag(before, "indicator") && !Flag(before, "active") && !Flag(guest, "active") && Text(guest, "depth") == "0",
			"a remote scanner controlled the host HUD or the run was already active");
		var use = await ProbeAsync(true, "use").ConfigureAwait(false);
		Require(Flag(use, "ok"), "scanner use failed: " + use);
		var host = await WaitAsync(false, "after activation", Activated).ConfigureAwait(false);
		var winner = await WaitAsync(true, "after activation", s => Activated(s) && Flag(s, "panel")).ConfigureAwait(false);
		Require(!Flag(host, "indicator") && !Flag(host, "panel") && !Flag(host, "pinned") && Xp(host) == Xp(before)
			&& Flag(winner, "pinned") && Xp(winner) > Xp(guest), "scanner UI or experience went to the wrong client");
		var repeat = await ProbeAsync(true, "use").ConfigureAwait(false);
		Require(Xp(repeat) == Xp(winner), "a repeated scanner use awarded additional experience");
		await ProbeAsync(true, "close").ConfigureAwait(false);

		await SaveContinueCycle.SaveAsync(context, cancellationToken).ConfigureAwait(false);
		context.Note(await SaveContinueCycle.ContinueWithMemberAtMenuAsync(context, cancellationToken).ConfigureAwait(false));
		context.Note(await context.Session.EnsureMemberAsync(cancellationToken).ConfigureAwait(false));
		foreach (var remote in new[] { false, true })
		{
			var restored = await WaitAsync(remote, "same layer after Continue", Activated).ConfigureAwait(false);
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

		var placed = await context.RecipeAsync("drill-pod-body", cancellationToken, ("mode", "place"),
			("x", Text(chips[0], "chipX")), ("y", Text(chips[0], "chipY")), ("bodyInstance", Text(chips[0], "bodyInstance"))).ConfigureAwait(false);
		Require(Flag(placed, "ok"), "the host could not reach the shared chip using the scenario's native pickup path: " + placed);
		JsonElement? pickup;
		try
		{
			pickup = await context.RecipeAsync("item-provide", cancellationToken, ("type", "regenerationchip"), ("mode", "pickup")).ConfigureAwait(false);
			context.Read("host-picked-chip", pickup);
			Require(Flag(pickup, "ok") && Flag(pickup, "picked") && Text(pickup, "instanceId") == Text(chips[0], "chipId"),
				"the host did not pick up the exact shared chip through the game's pickup rules: " + pickup);
		}
		finally
		{
			var restored = await context.RecipeAsync("drill-pod-body", cancellationToken, ("mode", "unpin"),
				("x", "0"), ("y", "0"), ("bodyInstance", Text(chips[0], "bodyInstance"))).ConfigureAwait(false);
			Require(Flag(restored, "ok"), "the host body did not return to its own simulation");
		}
		var markers = await Task.WhenAll(WaitForMarkerClear(false), WaitForMarkerClear(true)).ConfigureAwait(false);
		Require(markers.All(state => !Flag(state, "marker") && !Flag(state, "pointed") && !Flag(state, "tracked")),
			"one client retained the native scanner target after the shared chip was picked up: " + string.Join(" | ", markers.Select(s => s!.Value.ToString())));

		Task<JsonElement?> WaitForMarkerClear(bool remote) => WaitAsync(remote, "scanner marker clear", s => Text(s, "depth") == "1" && Text(s, "chipCount") == "0" && !Flag(s, "marker") && !Flag(s, "pointed") && !Flag(s, "tracked"));

		Task<JsonElement?> ChipAsync(bool remote) => WaitAsync(remote, "first chip layer", s => Text(s, "depth") == "1" && Flag(s, "baseline")
			&& Flag(s, "active") && Flag(s, "known") && Text(s, "winner") == "" && Text(s, "chipCount") == "1"
			&& Text(s, "chipId") is not ("0" or "") && Flag(s, "pointed"));

		bool Activated(JsonElement? state) => Flag(state, "active") && !Flag(state, "baseline") && Flag(state, "known")
			&& Text(state, "depth") == "0" && Text(state, "cost") == "18" && Text(state, "winner") == member;

		Task<JsonElement?> ProbeAsync(bool remote, string mode) => remote
			? context.MemberRecipeAsync("mercenary-route", cancellationToken, ("mode", mode))
			: context.RecipeAsync("mercenary-route", cancellationToken, ("mode", mode));

		async Task<JsonElement?> WaitAsync(bool remote, string step, Func<JsonElement?, bool> ready)
		{
			var elapsed = Stopwatch.StartNew();
			using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
			JsonElement? state;
			do
			{
				state = await ProbeAsync(remote, "read").ConfigureAwait(false);
				if (Flag(state, "ok") && ready(state))
				{
					context.Read((remote ? "guest " : "host ") + step, state);
					return state;
				}
			} while (elapsed.Elapsed < TimeSpan.FromSeconds(40) && await tick.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
			throw new AssertionException(step + " did not settle: " + state);
		}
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
