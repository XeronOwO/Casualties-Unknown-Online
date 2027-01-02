using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class CryogenicCoreCase : AcceptanceCase
{
	public override string Name => "cryogenic-core";
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		var host = context.Session.HostUrl;
		var guest = context.Session.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		Task<JsonElement> Read(string peer, string mode = "read") => fixture.ReadAsync(peer, Name, token, ("mode", mode));

		foreach (var mode in new[] { "host", "member", "carried", "lava" })
		{
			await Read(host, "make");
			var first = await UntilAsync(() => Read(host), r => Text(r, "id") != "0", "registered core", token);
			var other = await UntilAsync(() => Read(guest, "near"), r => Text(r, "id") == Text(first, "id"), "same core", token);
			context.Read(mode + " / host before", first);
			context.Read(mode + " / member before", other);
			Require(Number(other, "distance") < 8 && Number(first, "distance") < 8, "core out of range");
			if (mode == "carried")
			{
				await Read(guest, "hold");
				var held = await UntilAsync(() => Read(guest), r => r.GetProperty("held").GetBoolean() &&
					Text(r, "id") == Text(first, "id"), "member holding the same core", token);
				context.Read("member held core", held);
			}
			await Read(mode is "member" or "carried" ? guest : host, mode == "lava" ? "lava" : "heat");
			var outcomes = await Task.WhenAll(After(host), After(guest));
			context.Read(mode + " / host after", outcomes[0]);
			context.Read(mode + " / member after", outcomes[1]);
			Require(Math.Abs(Number(outcomes[0], "temp") - (mode == "host" ? 32.5f : 27f)) < 1f &&
				Math.Abs(Number(outcomes[1], "temp") - (mode is "member" or "carried" ? 32.5f : 27f)) < 1f, "core did not cool both players once");
		}

		Task<JsonElement> After(string peer) => UntilAsync(() => Read(peer),
			r => Text(r, "id") == "0" && Number(r, "temp") < 35, "cooling pulse", token, 5);
	}
}
