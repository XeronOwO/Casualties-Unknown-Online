using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class TeammateWrapCase : AcceptanceCase
{
	public override string Name => "teammate-wrap";
	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Position;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var run = context.Session;
		var fixture = new RemoteInventoryFixture(context);
		var host = run.HostUrl;
		var guest = run.MemberUrl;
		var member = await run.SingleMemberIdAsync(token) ?? throw new AssertionException("missing guest");
		context.UseMember(member);
		var hostId = Text(await run.ActionAsync(host, "state", token), "steamId");
		context.Note(await run.BringTheMemberBesideTheHostAsync(Name, token, allowCloseWithoutSight: false, requireMemberSight: true));
		await Treat(host, guest, member, "host");
		await Treat(guest, host, hostId, "guest");

		async Task Treat(string doctor, string patient, string id, string role)
		{
			Task<JsonElement> Read(string mode) => fixture.ReadAsync(patient, "bleeding-wrap", token, ("mode", mode));
			Task<JsonElement> Stock() => fixture.ReadAsync(doctor, "item-provide", token, ("mode", "find"), ("type", "bandage"));
			Task<JsonElement> Hand(string mode, CancellationToken ct) =>
				fixture.ReadAsync(doctor, "bandage-hand", ct, ("mode", mode), ("radius", "250"), ("step", "12"));
			await fixture.ReadAsync(doctor, "close-wound-view", token);
			await fixture.ReadAsync(doctor, "empty-hands", token);
			var before = await Read("seed");
			var index = Text(before, "index");
			await fixture.ReadAsync(doctor, "item-provide", token, ("mode", "create"), ("type", "bandage"));
			var stock = await UntilAsync(Stock, s => Text(s, "instanceId") is not ("" or "0"), "registered dressing", token);
			Task<JsonElement> Inventory() => fixture.ReadAsync(host, "wrap-stock", token,
				("member", doctor == host ? "0" : member), ("instance", Text(stock, "instanceId")));
			var open = await fixture.ReadAsync(doctor, "medical-open", token, ("steamId", id), ("name", ""));
			Require(Text(open, "opened") == "True", role + " could not open chart");
			Task<JsonElement> Chart() => fixture.ReadAsync(doctor, "limb-read", token,
				("source", "display"), ("limb", index), ("target", id));
			await UntilAsync(Chart, s => Number(s, "bleedAmount") >= 16, "wound on chart", token);
			await Read("start");

			try
			{
				await Begin("start");
				var partial = await UntilAsync(() => Read("read"), s => Number(s, "dressing") >= 1f, "partial dose", token);
				context.Read(role + " partial", partial);
				await Hand("stop", token);
				await fixture.ReadAsync(doctor, "minigame-end", token);
				await UntilAsync(Stock, s => Text(s, "found") == "True" && Number(s, "condition") is > 0.8f and < 1f, "partial stock", token);
				var stopped = await UntilAsync(() => Read("read"), s => Number(s, "seconds") > Number(partial, "seconds") + 1.2f, "interrupted", token);
				context.Read(role + " stopped", stopped);
				Require(Number(stopped, "comparison") == 0 && Number(stopped, "effect") + Number(stopped, "dressing") < 6, "interruption awarded a full dose");
				await Begin("full");
				await UntilAsync(Stock, s => Text(s, "found") == "False", "roll consumption", token);
				await Hand("stop", token);
				await UntilAsync(Inventory, s => Text(s, "kind") == "missing", "spent roll on host", token);
				var after = await Read("read");
				context.Read(role + " patient after use", after);
				var accrued = Number(after, "dressing") + Number(after, "effect");
				Require(accrued is > 42 and < 47, "wrong dose in patient");
				Require(Number(after, "effect") > (Number(after, "seconds") - 2) * 1.2f, "wrap rewound the patient's recovery");
				using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
				do
				{
					after = await Read("read");
					if (Number(after, "wound") < 0.2f)
					{
						break;
					}
				} while (Number(after, "seconds") < 32 && await timer.WaitForNextTickAsync(token));

				context.Read(role + " patient settled", after);
				Require(Number(after, "wound") < 0.2f && Number(after, "untreated") > 10 && Number(after, "comparison") == 0,
					"remote wrap did not stop the selected wound");
				await UntilAsync(Chart, s => Number(s, "bleedAmount") < 0.2f, "settled caregiver chart", token);
			}
			finally
			{
				using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
				await BleedingWrapCase.EndWrapAsync(fixture, doctor, cleanup.Token);
			}

			async Task Begin(string mode)
			{
				var release = await fixture.ReadAsync(doctor, "remote-medical-release", token, ("item", "bandage"), ("limb", index));
				Require(Text(release, "calls") == "none" && Text(release, "limbLookingAt") == index, "native release missed " + release);
				await UntilAsync(() => fixture.ReadAsync(doctor, "minigame-live", token),
					s => Text(s, "kind") == "BandageMinigame", "wrap started", token);
				await Hand(mode, token);
			}
		}
	}
}
