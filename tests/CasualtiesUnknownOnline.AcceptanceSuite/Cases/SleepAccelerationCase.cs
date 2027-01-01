using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class SleepAccelerationCase : AcceptanceCase
{
	public override string Name => "sleep-acceleration";
	public override bool LeavesTheRunChanged => true;
	public override CaseLeftovers Leaves => CaseLeftovers.Rules | CaseLeftovers.Body | CaseLeftovers.Clock;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		var fixture = new RemoteInventoryFixture(context);
		var host = context.Session.HostUrl;
		var guest = context.Session.MemberUrl;
		string[] both = [host, guest];
		const string rule = "sleepAcceleration";
		var baseline = await fixture.ReadAsync(host, "host-rules-read", token);
		var original = Text(baseline, rule);
		var recovery = Text(baseline, "energyRecoveryRate");

		async Task ConfirmRule(string value, CancellationToken ct)
		{
			await Task.WhenAll(both.Select(side => UntilAsync(() => fixture.ReadAsync(side, "host-rules-read", ct),
				row => Text(row, rule) == value && (side == host || row.GetProperty("announced").GetBoolean()), rule + " " + value, ct)));
			context.Note("host and guest confirmed " + rule + "=" + value);
		}

		async Task Change(string value, CancellationToken ct)
		{
			await PlayerRecoveryAndWakeCase.SetRuleAsync(context, rule, value, ct);
			await ConfirmRule(value, ct);
		}

		Task<JsonElement> Read(string side) => fixture.ReadAsync(side, "sleep-clock", token, ("mode", "read"));

		async Task Check(string stage, string local, string remote, float scale)
		{
			var pair = await Task.WhenAll(both.Select(side => UntilAsync(() => Read(side),
				row => Text(row, "state") == (side == host ? local : remote)
					&& (side != host || Text(row, "other") == remote)
					&& Number(row, "scale") == scale, stage + (side == host ? " host" : " guest"), token)));
			context.Read(stage + " host", pair[0]);
			context.Read(stage + " guest", pair[1]);
		}

		async Task Wake(string side, CancellationToken ct)
		{
			await fixture.ReadAsync(side, "native-heal", ct);
			await fixture.ReadAsync(side, "sleep-wake-probe", ct, ("mode", "awake"));
		}

		Task<JsonElement> Sleep(string side) => fixture.ReadAsync(side, "sleep-wake-probe", token, ("mode", "voluntary"));

		try
		{
			await Task.WhenAll(both.Select(side => Wake(side, token)));
			await Check("awake", "awake", "awake", 1);
			await Change("sleeping", token);
			var hits = await Task.WhenAll(both.Select(side => fixture.ReadAsync(side, "sleep-clock", token, ("mode", "hit"))));
			context.Read("host head hit", hits[0]);
			context.Read("guest head hit", hits[1]);
			Require(hits.All(hit => hit.GetProperty("shot").GetBoolean()), "native head shots did not knock out both players");
			await Check("sleep only after head hits", "knockout", "knockout", 1);
			await Change("unconscious", token);
			await Check("include knockouts", "knockout", "knockout", 25);
			await Change("never", token);
			await Check("disable during knockouts", "knockout", "knockout", 1);
			await Wake(host, token);
			await Change("unconscious", token);
			await Check("recovery", "awake", "knockout", 1);
			await Sleep(host);
			await Check("mixed", "sleep", "knockout", 25);
			await Change("sleeping", token);
			await Check("exclude knockout", "sleep", "knockout", 1);
			await Wake(guest, token);
			await Sleep(guest);
			await Check("both sleeping", "sleep", "sleep", 25);
			await Change("never", token);
			await Check("disable during sleep", "sleep", "sleep", 1);
			await Change("sleeping", token);
			await Check("enable during sleep", "sleep", "sleep", 25);
			await Wake(guest, token);
			await Check("guest awake", "sleep", "awake", 1);
			// At 25x a normal nap can finish before the guest loads the same world.
			await PlayerRecoveryAndWakeCase.SetRuleAsync(context, "energyRecoveryRate", "0.1", token);
			await UntilAsync(() => fixture.ReadAsync(host, "host-rules-read", token),
				row => Number(row, "energyRecoveryRate") == 0.1f, "long nap", token);
			await context.RejoinMemberAsync(token, async () =>
			{
				context.Read("last awake player left", await UntilAsync(() => Read(host),
					row => Text(row, "other") == "absent" && Text(row, "state") == "sleep" && Number(row, "scale") == 25,
					"host alone asleep", token));
			});
			await ConfirmRule("sleeping", token);
			await Check("guest rejoined", "sleep", "awake", 1);
			await Wake(host, token);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(25));
			try
			{
				await Task.WhenAll(both.Select(side => Wake(side, cleanup.Token)));
			}
			finally
			{
				await PlayerRecoveryAndWakeCase.SetRuleAsync(context, "energyRecoveryRate", recovery, cleanup.Token);
				await Change(original, cleanup.Token);
			}
		}

		await Task.WhenAll(both.Select(side => UntilAsync(() => fixture.ReadAsync(side, "host-rules-read", token),
			row => Text(row, "energyRecoveryRate") == recovery, "original recovery rate", token)));
		await Check("restored", "awake", "awake", 1);
	}
}
