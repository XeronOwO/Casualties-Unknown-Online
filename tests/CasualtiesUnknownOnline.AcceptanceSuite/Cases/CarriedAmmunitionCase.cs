using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Keep a teammate's backpack open while they load four rounds.</summary>
internal sealed class CarriedAmmunitionCase : AcceptanceCase
{
	public override string Name => "carried-ammunition";
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var run = context.Session;
		var host = run.HostUrl;
		var guest = run.MemberUrl;
		await using var fixture = new RemoteInventoryFixture(context);
		await fixture.PrepareAsync(Name, token);
		await fixture.ClearAsync(host, token);
		await fixture.GestureAsync(guest, "open", token, owner: fixture.HostId);
		var consumed = new HashSet<string>();
		foreach (var (weapon, round, quantity) in new[] { ("shotgun", "12gauge", 2), ("smallmagazine", "9mmround", 1), ("riflemagazine", "556round", 1) })
		{
			await Grant(weapon);
			for (var i = 0; i < quantity; i++)
			{
				await Grant(round);
				var before = await Read("read");
				var target = Text(before, "target");
				var source = Text(before, "source");
				Require(Number(before, "count") == 1 && source is not ("" or "0") && consumed.Add(source), "missing or duplicate ammunition");
				await CheckPanel(1);
				var load = await Read("load");
				context.Read("combine " + round, load);
				var after = await UntilAsync(() => Read("read"), s => Number(s, "count") == 0, "spent " + round, token);
				Require(Number(after, "loaded") == Number(before, "loaded") + 1 && Text(after, "target") == target, "wrong round count or weapon");
				await CheckPanel(0);

				Task<JsonElement> Read(string mode) => fixture.ReadAsync(host, "ammo-load", token, ("mode", mode), ("weapon", weapon), ("round", round));
				async Task CheckPanel(int expected)
				{
					var panel = await UntilAsync(() => fixture.GestureAsync(guest, "list", token), s =>
						Text(s, "viewOpen") == "True" && Count(s, target) == 1 && Count(s, source) == expected, "displayed " + round, token);
					Require(!consumed.Any(id => id != source && Count(panel, id) != 0), "an earlier round reappeared");
				}
			}
		}

		var logs = await run.LogTailAsync(guest, "[CharSync] divergence for", 80, token);
		var logText = logs?.GetRawText() ?? throw new AssertionException("could not read the observer comparison log");
		foreach (var id in consumed)
		{
			Require(!logText.Contains("(id " + id + ")", StringComparison.Ordinal), "the observer saw a retired round in a later snapshot");
		}
		context.Note("Four unique rounds consumed with the same backpack open throughout.");

		async Task Grant(string type)
		{
			var answer = await fixture.ReadAsync(host, "console-run", token, ("line", "/give @s " + type));
			Require(Text(answer, "accepted") == "True", "grant failed for " + type);
		}

		int Count(JsonElement panel, string id) => panel.GetProperty("buttons").EnumerateArray().Count(b =>
			Text(b, "active") == "True" && Text(b, "itemOwner") == fixture.HostId && Text(b, "itemId") == id);
	}
}
