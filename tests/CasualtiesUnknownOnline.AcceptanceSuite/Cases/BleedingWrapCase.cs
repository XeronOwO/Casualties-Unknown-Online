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
			Require(Number(await Saved(selected), "bleedAmount") < 0.2f && Number(await Saved(control), "bleedAmount") > 10f,
				"the host did not retain the difference");
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			await Task.WhenAll(roles.Select(url => EndWrapAsync(fixture, url, cleanup.Token)));
		}

		async Task<JsonElement[]> Checkpoint(string label, string mode)
		{
			var readings = await Task.WhenAll(roles.Select(url => Read(url, mode)));
			context.Read("host " + label, readings[0]);
			context.Read("guest " + label, readings[1]);
			var saved = await Saved(selected);
			context.Note($"model bleed {Number(saved, "bleedAmount"):F2} dressing {Number(saved, "bandageSlowAmount"):F2}");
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
