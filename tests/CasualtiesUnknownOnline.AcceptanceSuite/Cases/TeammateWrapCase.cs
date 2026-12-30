using System.Globalization;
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
		await using var fixture = new RemoteInventoryFixture(context);
		var host = run.HostUrl;
		var guest = run.MemberUrl;
		await fixture.PrepareAsync(Name, token);
		var member = fixture.GuestId;
		var hostId = fixture.HostId;
		await Treat(host, guest, member, "host");
		await Treat(guest, host, hostId, "guest");

		async Task Treat(string doctor, string patient, string id, string role)
		{
			Task<JsonElement> Read(string mode) => fixture.ReadAsync(patient, "bleeding-wrap", token, ("mode", mode));
			var supply = doctor == guest ? patient : doctor;
			Task<JsonElement> Stock() => fixture.ReadAsync(supply, "item-provide", token, ("mode", "find"), ("type", "bandage"));
			Task<JsonElement> Hand(string mode, CancellationToken ct) =>
				fixture.ReadAsync(doctor, "bandage-hand", ct, ("mode", mode), ("radius", "250"), ("step", "12"));
			await fixture.ReadAsync(doctor, "close-wound-view", token);
			await fixture.ReadAsync(doctor, "empty-hands", token);
			var before = await Read("seed");
			var index = Text(before, "index");
			await fixture.ReadAsync(supply, "item-provide", token, ("mode", "create"), ("type", "bandage"));
			var stock = await UntilAsync(Stock, s => Text(s, "instanceId") is not ("" or "0"), "registered dressing", token);
			Task<JsonElement> Inventory() => fixture.ReadAsync(host, "wrap-stock", token,
				("member", supply == host ? "0" : member), ("instance", Text(stock, "instanceId")));
			var instance = ulong.Parse(Text(stock, "instanceId"), CultureInfo.InvariantCulture).ToString("X", CultureInfo.InvariantCulture);
			Task<JsonElement> Drag(string action) => fixture.ReadAsync(doctor, "drag-hover", token,
				("mode", action), ("id", instance), ("slot", index));
			async Task OpenWithDressing()
			{
				await fixture.ReadAsync(doctor, "close-wound-view", token);
				await fixture.ReadAsync(doctor, "virtual-input", token, ("mode", "move"), ("x", "920"), ("y", "500"), ("button", "0"));
				await TeammateBackpack.UseAsync(context, doctor, id, false, token);
				await UntilAsync(() => Drag("take"), s => Text(s, "drag") == instance, "dragged patient's dressing", token);
				await Drag("visit");
				var wheel = await UntilAsync(() => Drag("read"), s => Text(s, "wheel") == "True" && Text(s, "named") == "True"
					&& Text(s, "events").Contains("end", StringComparison.Ordinal) && Text(s, "open") == "False",
					"named teammate wheel", token);
				context.Read(role + " dressing in hand", wheel);
				Require(Text(wheel, "drag") == instance && Text(wheel, "chart") == "False", "neutral centre selected a panel");
				await Drag("medical");
				var chart = await UntilAsync(() => Drag("read"), s => Text(s, "chart") == "True" && Text(s, "open") == "False",
					"patient chart without backpack", token);
				context.Read(role + " opened chart", chart);
				Require(Text(chart, "drag") == instance, "lost dressing on panel change");
			}

			if (supply == patient)
			{
				await OpenWithDressing();
			}
			else
			{
				var open = await fixture.ReadAsync(doctor, "medical-open", token, ("steamId", id), ("name", ""));
				Require(Text(open, "opened") == "True", role + " could not open chart");
			}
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
				Require(Number(stopped, "comparison") == 0 && Number(stopped, "dressing") > 0.5f && Number(stopped, "effect") < 6,
					"interruption completed the wrap instead of preserving its partial state");
				if (supply == patient)
				{
					await OpenWithDressing();
				}

				// A partial dose may run out while the doctor returns to the pack. Compare the
				// two actual wraps separately so time with no dressing cannot count as healing.
				var resumed = await Read("read");
				context.Read(role + " before resuming", resumed);
				Require(Number(resumed, "effect") >= Number(stopped, "effect") - 0.1f, "reopening the chart rewound recovery");
				await Begin("full");
				await UntilAsync(Stock, s => Text(s, "found") == "False", "roll consumption", token);
				await Hand("stop", token);
				await UntilAsync(Inventory, s => Text(s, "kind") == "missing", "spent roll on host", token);
				var after = await Read("read");
				context.Read(role + " patient after use", after);
				var accrued = Number(after, "dressing") + Number(after, "effect");
				Require(accrued is > 42 and < 47, "wrong dose in patient");
				var activeSeconds = Number(after, "seconds") - Number(resumed, "seconds");
				Require(activeSeconds > 2 && Number(after, "effect") - Number(resumed, "effect") > (activeSeconds - 2) * 1.2f,
					"wrap rewound the patient's recovery");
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
				if (supply == patient)
				{
					await UntilAsync(() => Drag("limb"), s => Text(s, "limb") == index, "visible wounded limb", token);
					await Drag("release");
				}
				else
				{
					var release = await fixture.ReadAsync(doctor, "remote-medical-release", token, ("item", "bandage"), ("limb", index));
					Require(Text(release, "calls") == "none" && Text(release, "limbLookingAt") == index, "native release missed " + release);
				}

				await UntilAsync(() => fixture.ReadAsync(doctor, "minigame-live", token),
					s => Text(s, "kind") == "BandageMinigame", "wrap started", token);
				await Hand(mode, token);
			}
		}
	}
}
