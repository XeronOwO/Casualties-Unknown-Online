using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class BleedingWrapCase : AcceptanceCase
{
	public override string Name => "bleeding-wrap";
	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Bag | CaseLeftovers.Hands;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var run = context.Session;
		var fixture = new RemoteInventoryFixture(context);
		var host = run.HostUrl;
		var guest = run.MemberUrl;
		var roles = new[] { host, guest };
		var member = await run.SingleMemberIdAsync(token) ?? throw new AssertionException("missing guest");
		context.UseMember(member);
		context.Note(await run.BringTheMemberBesideTheHostAsync(Name, token, allowCloseWithoutSight: false, requireMemberSight: true));
		var wounds = await Task.WhenAll(roles.Select(Prepare));
		var selected = Text(wounds[1], "index");
		var control = Text(wounds[1], "controlIndex");
		await UntilAsync(() => Saved(selected), s => Number(s, "bleedAmount") >= 16, "authority injury", token);
		try
		{
			await Task.WhenAll(roles.Select((url, i) => Begin(url, Text(wounds[i], "index"))));
			var start = await Checkpoint("start", "start");
			Require(start.All(s => Number(s, "roll") > 0.999f && Text(s, "active") == "True"), "missing full dressing");
			await Task.WhenAll(roles.Select(url => Hand(url, "full", token)));
			using var samples = new PeriodicTimer(TimeSpan.FromSeconds(2));
			JsonElement[] rows;
			do
			{
				rows = await Checkpoint("winding", "read");
				Require(rows.All(s => Number(s, "seconds") < 65), "the roll stalled");
			} while (rows.Any(s => Text(s, "active") == "True") && await samples.WaitForNextTickAsync(token));

			Require(rows.All(s => Number(s, "held") == 0), "a dressing remained after the full wrap");
			var end = await UntilAsync(() => Read(guest, "read"), s => Number(s, "seconds") > Number(rows[1], "seconds") + 2f, "follow-up", token);
			var final = await Checkpoint("settled", "read");
			Require(Number(end, "wound") < 0.2f && final.All(s => Number(s, "wound") < 0.2f && Number(s, "untreated") > 10f
				&& Number(s, "comparison") == 0f), "a full roll did not stop bleeding relative to control");
			for (var i = 0; i < roles.Length; i++)
			{
				Require(Number(final[i], "blood") < Number(start[i], "blood") && Number(final[i], "rate") < Number(start[i], "rate"),
					"the untreated wound must still cost blood at a reduced total rate on " + (i == 0 ? "host" : "guest"));
			}
			Require(Number(await Saved(selected), "bleedAmount") < 0.2f && Number(await Saved(control), "bleedAmount") > 10f,
				"the host did not retain the difference");
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			await Task.WhenAll(roles.Select(url => EndWrapAsync(fixture, url, cleanup.Token)));
		}

		try
		{
			var view = await fixture.ReadAsync(host, "medical-open", token, ("steamId", member), ("name", ""));
			Require(Text(view, "opened") == "True" && Text(view, "nativeOpen") == "True", "the host could not examine the patient");
			var visible = await UntilAsync(() => Limb(host, "display", control), s => Number(s, "bleedAmount") > 10f, "visible control", token);
			var wrapped = await Limb(host, "display", selected);
			context.Read("chart untreated", visible);
			context.Read("chart treated", wrapped);
			Require(Number(wrapped, "bleedAmount") < 0.2f, "the chart still showed the treated wound bleeding");
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			await fixture.ReadAsync(host, "close-wound-view", cleanup.Token);
		}

		var before = await Saved(selected);
		await context.RejoinMemberAsync(token);
		member = context.MemberId;
		var untreated = await UntilAsync(() => Limb(guest, "local", control), s => Number(s, "bleedAmount") > 5f, "restored control", token);
		var restored = await Limb(guest, "local", selected);
		var archived = await Saved(selected);
		context.Read("restored untreated", untreated);
		context.Read("restored treated", restored);
		context.Read("restored model", archived);
		Require(Number(restored, "bleedAmount") < 0.2f && Number(archived, "bleedAmount") < 0.2f,
			"the treated wound reopened on rejoin");
		Require(Math.Abs(Number(archived, "bloodVolume") - Number(restored, "bloodVolume")) < 0.5f
			&& Number(restored, "bloodVolume") <= Number(before, "bloodVolume") + 0.5f, "the blood volume reset on rejoin");

		Task<JsonElement> Limb(string url, string source, string index) => fixture.ReadAsync(url, "limb-read", token,
			("source", source), ("limb", index), ("target", member));

		async Task<JsonElement[]> Checkpoint(string label, string mode)
		{
			var readings = await Task.WhenAll(roles.Select(url => Read(url, mode)));
			context.Read("host " + label, readings[0]);
			context.Read("guest " + label, readings[1]);
			var saved = await Saved(selected);
			context.Note($"model blood {Number(saved, "bloodVolume"):F2} bleed {Number(saved, "bleedAmount"):F2} dressing {Number(saved, "bandageSlowAmount"):F2}");
			return readings;
		}

		Task<JsonElement> Saved(string index) => fixture.ReadAsync(host, "limb-read", token,
			("source", "saved"), ("limb", index), ("target", member));

		Task<JsonElement> Read(string url, string mode) => fixture.ReadAsync(url, "bleeding-wrap", token, ("mode", mode));
		Task<JsonElement> Hand(string url, string mode, CancellationToken ct) =>
			fixture.ReadAsync(url, "bandage-hand", ct, ("mode", mode), ("radius", "250"), ("step", "1.7"));

		async Task<JsonElement> Prepare(string url)
		{
			await run.CloseWindowAsync(url, token);
			await fixture.ReadAsync(url, "empty-hands", token);
			await fixture.ReadAsync(url, "item-provide", token, ("mode", "create"), ("type", "bandage"));
			return await Read(url, "seed");
		}

		async Task Begin(string url, string index)
		{
			await fixture.ReadAsync(url, "select-limb", token, ("limb", index));
			await fixture.ReadAsync(url, "limb-use", token, ("mode", "use"), ("type", "bandage"));
		}
	}

	internal static async Task EndWrapAsync(RemoteInventoryFixture fixture, string url, CancellationToken token)
	{
		try
		{
			await fixture.ReadAsync(url, "bandage-hand", token, ("mode", "stop"), ("radius", "0"), ("step", "0"));
			if (Text(await fixture.ReadAsync(url, "minigame-live", token), "kind") == "BandageMinigame")
			{
				await fixture.ReadAsync(url, "minigame-end", token);
			}

			await fixture.ReadAsync(url, "close-wound-view", token);
		}
		finally
		{
			await fixture.ReadAsync(url, "virtual-input", token, ("mode", "uninstall"), ("x", "0"), ("y", "0"), ("button", "0"));
		}
	}
}
