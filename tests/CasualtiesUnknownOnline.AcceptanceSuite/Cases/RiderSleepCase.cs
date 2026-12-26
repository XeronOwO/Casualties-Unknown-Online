using System.Diagnostics;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.DirectBodyCarryCase;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.PlayerRecoveryAndWakeCase;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Use the native rest action and the real wake button on both sides of a moving pair.</summary>
internal sealed class RiderSleepCase : AcceptanceCase
{
	public override string Name => "rider-sleep";

	public override CaseLeftovers Leaves => CaseLeftovers.Rules | CaseLeftovers.Body | CaseLeftovers.Position | CaseLeftovers.Bag;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.Session.EnsureMemberAsync(cancellationToken).ConfigureAwait(false);
		var initial = await context.RecipeAsync("host-rules-read", cancellationToken).ConfigureAwait(false);
		try
		{
			await StopAsync(context, cancellationToken).ConfigureAwait(false);
			await RestoreHealthyBodiesAsync(context).ConfigureAwait(false);
			await SetRuleAsync(context, "allowVoluntaryWake", "true", cancellationToken).ConfigureAwait(false);
			await SetRiderRuleAsync(context, false, cancellationToken).ConfigureAwait(false);
			await RestAsync(context, true, cancellationToken).ConfigureAwait(false);
			await RestAsync(context, false, cancellationToken).ConfigureAwait(false);
			await CheckRescueAsync(context, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(20));
			await StopAsync(context, cleanup.Token).ConfigureAwait(false);
			foreach (var rule in new[] { "allowSleepWhileRiding", "allowVoluntaryWake" })
			{
				await SetRuleAsync(context, rule, Flag(initial, rule) ? "true" : "false", cleanup.Token).ConfigureAwait(false);
			}

			await context.MemberRecipeAsync("sleep-wake-probe", cleanup.Token, ("mode", "clear")).ConfigureAwait(false);
			await context.RecipeAsync("sleep-wake-probe", cleanup.Token, ("mode", "clear")).ConfigureAwait(false);
			await RestoreHealthyBodiesAsync(context).ConfigureAwait(false);
		}
	}

	private static async Task SetRiderRuleAsync(CaseContext context, bool allowed, CancellationToken token)
	{
		await SetRuleAsync(context, "allowSleepWhileRiding", allowed ? "true" : "false", token).ConfigureAwait(false);
		var clock = Stopwatch.StartNew();
		do
		{
			var pair = await Task.WhenAll(context.RecipeAsync("host-rules-read", token),
				context.MemberRecipeAsync("host-rules-read", token)).ConfigureAwait(false);
			if (pair.All(state => Flag(state, "allowSleepWhileRiding") == allowed && Flag(state, "allowVoluntaryWake")))
			{
				return;
			}
		}
		while (clock.Elapsed < TimeSpan.FromSeconds(6));

		throw new AssertionException("rider and wake rules did not reach both peers");
	}

	private static async Task StartAsync(CaseContext context, string actor, string mode, CancellationToken token)
	{
		var request = await context.Session.RecipeAtAsync(actor, "carry-start",
			new Dictionary<string, string> { ["mode"] = mode, ["target"] = "auto" }, token).ConfigureAwait(false);
		Check(Flag(request, "ok"), mode + " request failed", request);
		await WaitRelationAsync(context, true, token).ConfigureAwait(false);
	}

	private static async Task RestAsync(CaseContext context, bool member, CancellationToken token)
	{
		var url = member ? context.Session.MemberUrl : context.Session.HostUrl;
		var label = member ? "member-rider" : "host-rider";
		Task<JsonElement?> Probe(string mode) => context.Session.RecipeAtAsync(url, "sleep-wake-probe",
			new Dictionary<string, string> { ["mode"] = mode }, token);

		await PlacePairAsync(context, token).ConfigureAwait(false);
		var ready = await Probe("prepare-nap").ConfigureAwait(false);
		Check(Flag(ready, "canTakeNap"), label + " not eligible on foot", ready);
		await StartAsync(context, url, "piggyback", token).ConfigureAwait(false);
		var blocked = await Probe("nap").ConfigureAwait(false);
		context.Read(label + " denied", blocked);
		Check(Flag(blocked, "ok") && !Flag(blocked, "canTakeNap") && !Flag(blocked, "voluntaryNap")
			&& !Flag(blocked, "sleeping"), label + " could start a disabled nap", blocked);
		await SetRiderRuleAsync(context, true, token).ConfigureAwait(false);
		var allowed = await Probe("nap").ConfigureAwait(false);
		Check(Flag(allowed, "voluntaryNap"), label + " lost the native nap source", allowed);

		var hud = await WaitForSleepHudAsync(context, url, token).ConfigureAwait(false);
		context.Read(label + " voluntary HUD", hud);
		Check(Flag(hud, "wakeButton") && Flag(hud, "interactable"), label + " lacks wake action", hud);
		await SetRiderRuleAsync(context, false, token).ConfigureAwait(false);
		await ObserveRideAsync(context, label, member, true, token).ConfigureAwait(false);
		await BodyMovement.FaceAndWalkAsync(context, !member, true, label + "-walk", null, token, shortStep: true).ConfigureAwait(false);
		await BodyMovement.JumpAsync(context, !member, label + "-jump", token).ConfigureAwait(false);

		var riding = await WaitRelationAsync(context, true, token).ConfigureAwait(false);
		var body = riding.Rider.GetProperty("localBody");
		context.Read(label + " sleeping", body);
		context.Read(label + " passenger on carrier", riding.RiderClone);
		Check(Flag(body, "sleeping") && !Flag(body, "simulated") && !Flag(body, "limbsSimulated"),
			label + " sleep or support lost", body);
		Check(Flag(riding.RiderClone, "sleeping") && Flag(riding.RiderClone, "pinnedToLocalCarrier")
			&& !Flag(riding.RiderClone, "ragdollPoseActive"), label + " was not supported on carrier", riding.RiderClone);
		hud = await WaitForSleepHudAsync(context, url, token).ConfigureAwait(false);
		await ClickWakeButtonAsync(context, url, hud, token).ConfigureAwait(false);
		await WaitForRecoveryAsync(context, label, token).ConfigureAwait(false);
		await BodyDetail.CaptureAsync(context, label + "-awake", null, token).ConfigureAwait(false);
		await ObserveRideAsync(context, label, member, false, token).ConfigureAwait(false);
		var released = await ReleaseAsync(context, token).ConfigureAwait(false);
		var free = (member ? released.MemberRead : released.HostRead).GetProperty("localBody");
		context.Read(label + " released", free);
		Check(Math.Abs(free.GetProperty("torsoAngle").GetDouble()) < 90, label + " inverted on release", free);
		Check(Flag(free, "standing") && Flag(free, "collider") && Flag(free, "simulated") && !Flag(free, "limbsSimulated"),
			label + " released as a ragdoll", free);
		await BodyMovement.FaceAndWalkAsync(context, member, false, label + "-free", null, token, shortStep: true).ConfigureAwait(false);
		await BodyDetail.CaptureAsync(context, label + "-free", null, token).ConfigureAwait(false);
	}

	private static async Task ObserveRideAsync(CaseContext context, string label, bool member, bool start, CancellationToken token)
	{
		var owner = start ? "local" : "stop";
		var observer = start ? "peer" : "stop";
		var pair = await Task.WhenAll(
			context.RecipeAsync("rider-motion", token, ("mode", member ? observer : owner)),
			context.MemberRecipeAsync("rider-motion", token, ("mode", member ? owner : observer))).ConfigureAwait(false);
		for (var i = 0; i < pair.Length; i++)
		{
			var sample = pair[i];
			Check(Flag(sample, "ok"), label + " missing rider measurements", sample);
			if (!start && sample is { } data)
			{
				context.Read(label + (i == 0 ? " host motion" : " member motion"), data);
				Check(data.GetProperty("asleep").GetDouble() > 0 && data.GetProperty("awake").GetDouble() > 0
					&& data.GetProperty("maxSleepTilt").GetDouble() < 90 && data.GetProperty("maxWakeTilt").GetDouble() < 90,
					label + " missing samples or inverted rider", data);
			}
		}
	}

	private static async Task WaitForRecoveryAsync(CaseContext context, string label, CancellationToken token)
	{
		var clock = Stopwatch.StartNew();
		JsonElement body;
		do
		{
			var mounted = await WaitRelationAsync(context, true, token).ConfigureAwait(false);
			body = mounted.Rider.GetProperty("localBody");
			if (!Flag(body, "sleeping") && Flag(body, "conscious") && Flag(body, "standing")
				&& Flag(body, "collider") && body.GetProperty("mass").GetDouble() > 0.01
				&& !Flag(body, "limbsSimulated") && !Flag(body, "simulated"))
			{
				context.Read(label + " recovered in place", body);
				return;
			}
		}
		while (clock.Elapsed < TimeSpan.FromSeconds(12));

		throw new AssertionException(label + " failed to recover on back " + body);
	}

	private static async Task CheckRescueAsync(CaseContext context, CancellationToken token)
	{
		await PlacePairAsync(context, token).ConfigureAwait(false);
		await StartAsync(context, context.Session.MemberUrl, "piggyback", token).ConfigureAwait(false);
		var item = await context.MemberRecipeAsync("item-provide", token, ("type", "mushtail"), ("mode", "create")).ConfigureAwait(false);
		Check(Flag(item, "onBody"), "missing medication", item);
		var use = await context.MemberRecipeAsync("item-use", token, ("type", "mushtail"), ("aim-x", "0"), ("aim-y", "0")).ConfigureAwait(false);
		Check(Flag(use, "ok"), "medication was not used", use);
		var refused = await context.MemberRecipeAsync("sleep-wake-probe", token, ("mode", "wake")).ConfigureAwait(false);
		context.Read("forced sleep on back", refused);
		Check(Flag(refused, "sleeping") && refused?.GetProperty("wakeResult").GetString() == "ForcedSleep",
			"forced sleep lost its source", refused);
		await ReleaseAsync(context, token).ConfigureAwait(false);
		await StartAsync(context, context.Session.HostUrl, "carry", token).ConfigureAwait(false);
		var rescued = await WaitRelationAsync(context, true, token).ConfigureAwait(false);
		context.Read("rescued sleeper", rescued.Rider.GetProperty("localBody"));
		Check(Flag(rescued.Rider.GetProperty("localBody"), "sleeping"), "rescue woke the sleeper", rescued.Rider);
		await ReleaseAsync(context, token).ConfigureAwait(false);
	}

	private static bool Flag(JsonElement? state, string key) =>
		state is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(key, out var flag) && flag.ValueKind == JsonValueKind.True;

	private static void Check(bool pass, string reason, JsonElement? state)
	{
		if (!pass)
		{
			throw new AssertionException(reason + " " + state);
		}
	}
}
