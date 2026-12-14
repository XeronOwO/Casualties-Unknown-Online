using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class BatteryChargerCase() : SharedMachineCase("rechargingstation")
{
	public override string Name => "battery-charger";

	protected override async Task ExerciseAsync(CaseContext context, CancellationToken token)
	{
		var station = await StageAsync(context, "2", token).ConfigureAwait(false);
		var baseline = "";
		var gift = "";
		var initial = await CheckAsync("empty charger", "0", "0", "0", "0").ConfigureAwait(false);
		baseline = Text(initial[0], "players");
		Require(baseline.Split(',').Order().SequenceEqual(Text(initial[1], "players").Split(',').Order()), "the MP3 baseline differs");
		var left = await UseAsync(context, station, true, "0.1", token).ConfigureAwait(false);
		var first = await CheckAsync("guest insertion", left, "0", left, "1").ConfigureAwait(false);
		gift = Text(first[0], "giftId");
		Require(gift == Text(first[1], "giftId") && gift != "0", "the two clients received different MP3s");
		var race = await CompeteAsync(context, station, "0.2", 1f, token).ConfigureAwait(false);
		var right = race.Winner;
		Require(right != left, "the same battery filled two sockets");
		var full = await CheckAsync("host filled the last socket", left, right, right, "2").ConfigureAwait(false);
		await CheckHandAsync(context, station, race.Retained, context.MemberId, "lost socket race", token).ConfigureAwait(false);
		var third = await UseAsync(context, station, false, "0.3", token).ConfigureAwait(false);
		var host = Text(await context.Session.ActionAsync(context.Session.HostUrl, "state", token).ConfigureAwait(false), "steamId");
		await CheckAsync("full charger refused a third battery", left, right, third, "2", host, full).ConfigureAwait(false);
		var taken = await UseAsync(context, station, true, "0", token, mode: "take").ConfigureAwait(false);
		Require(taken == left, "the guest took a different battery");
		var remaining = await CheckAsync("guest took the first battery", "0", right, left, "3", context.MemberId).ConfigureAwait(false);
		await RejoinAsync(context, token).ConfigureAwait(false);
		var restored = await CheckAsync("rejoined with only the second battery attached", "0", right, left, "0", context.MemberId).ConfigureAwait(false);
		Require(restored.All(s => s.GetProperty("charge")[1].GetSingle() >= remaining[0].GetProperty("charge")[1].GetSingle() - 0.01f),
			"the remaining battery lost charge across the checkpoint");
		var retry = await UseAsync(context, station, false, "0.3", token, mode: "compete").ConfigureAwait(false);
		Require(retry == third, "the host's unused battery changed before reuse");
		await CheckAsync("refilled first socket with the original gift still unique", third, right, third, "1").ConfigureAwait(false);

		Task<JsonElement[]> CheckAsync(string step, string a, string b, string tracked, string plays, string? owner = null, JsonElement[]? previous = null) =>
			BothAsync(context, step, "battery-charger-state", [("x", station.X), ("y", station.Y), ("baseline", baseline), ("tracked", tracked)],
				(s, guest) => Flag(s, "joints") && Text(s, "plays") == plays && Matches(s, "slots", a, b) && Matches(s, "sockets", a, b)
					&& (tracked == "0" ? Flag(s, "firstTime") : !Flag(s, "firstTime") && Text(s, "gifts") == "1"
						&& Text(s, "giftOwner") == context.MemberId && (!guest || Flag(s, "empty")) && (gift == "" || gift == Text(s, "giftId")))
					&& (owner is null || Text(s, "kind") == "Carried" && Text(s, "owner") == owner && Flag(s, "held") == (guest == (owner == context.MemberId)))
					&& (previous is null || Enumerable.Range(0, 2).All(i => s.GetProperty("charge")[i].GetSingle() > previous[guest ? 1 : 0].GetProperty("charge")[i].GetSingle())), token);

		static bool Matches(JsonElement s, string key, string a, string b) => s.GetProperty(key)[0].GetString() == a && s.GetProperty(key)[1].GetString() == b;
	}
}
