using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>The first gift stays in the world when the inserter misses the commit or has no room.</summary>
internal sealed class BatteryChargerGiftCase() : SharedMachineCase("rechargingstation")
{
	public override string Name => "battery-charger-gift";

	protected override async Task ExerciseAsync(CaseContext context, CancellationToken token)
	{
		await CheckGiftAsync("leave", "2");
		context.Note(await context.Session.BringTheMemberBesideTheHostAsync(Name, token,
			allowCloseWithoutSight: false, requireMemberSight: true));
		await CheckGiftAsync("stow", "-2");
		await CheckGiftAsync("fill", "3");

		async Task CheckGiftAsync(string action, string offset)
		{
			var disconnect = action == "leave";
			var station = await StageAsync(context, offset, token);
			var baseline = "";
			var id = "0";
			var initial = await BothAsync(context, "new charger", "battery-charger-state", Arguments(),
				(s, _) => Flag(s, "firstTime") && Text(s, "plays") == "0" && Slots(s, "0"), token);
			baseline = Text(initial[0], "players");
			Require(baseline.Split(',').Order().SequenceEqual(Text(initial[1], "players").Split(',').Order()), "MP3 baseline mismatch");
			id = await UseAsync(context, station, true, "0.2", token, mode: "prepare");
			await CheckHandAsync(context, station, id, context.MemberId, "guest ready", token);
			await context.SetHostDelayAsync(disconnect ? "5000" : "1800", token);
			Require(await UseAsync(context, station, true, "0.2", token, mode: "compete") == id, "inserter changed battery");
			var host = await RemoteInventoryFixture.UntilAsync(async () => await context.RecipeAsync("battery-charger-state", token, Arguments())
				?? throw new AssertionException("missing host charger state"),
				s => Flag(s, "ready") && Landed(s, "1") && Flag(s, "ground"), "committed before guest receipt", token);
			context.Read("host before guest receipt", host);
			var gift = Text(host, "giftId");
			var pending = await context.MemberRecipeAsync("battery-charger-state", token, Arguments());
			context.Read("guest before receipt", pending);
			Require(Flag(pending, "held") && Flag(pending, "firstTime") && Text(pending, "gifts") == "0", "guest already received insertion");
			await context.SetHostDelayAsync("0", token);
			if (disconnect)
			{
				await RejoinAsync(context, token);
			}
			else
			{
				Require(await UseAsync(context, station, true, "0.2", token, mode: action) == id, "wrong battery at " + action);
			}

			var result = await BothAsync(context, "gift after " + action, "battery-charger-state", Arguments(),
				(s, guest) => Landed(s, disconnect ? "0" : "1") && Text(s, "giftId") == gift && Text(s, "copies") == "1"
					&& s.GetProperty("committed").GetSingle() > 0.2f && Math.Abs(Charge(s) - s.GetProperty("committed").GetSingle()) < 0.03f
					&& (action == "stow" ? Text(s, "giftOwner") == context.MemberId && (!guest || Flag(s, "empty"))
						: Flag(s, "ground") && (!guest || disconnect || Flag(s, "full"))), token);
			Require(Math.Abs(Charge(result[0]) - Charge(result[1])) < 0.05f, "charger readings disagree after " + action);

			(string, string)[] Arguments() => [("x", station.X), ("y", station.Y), ("baseline", baseline), ("tracked", id)];
			bool Landed(JsonElement s, string plays) => Slots(s, id) && !Flag(s, "firstTime") && !Flag(s, "held")
				&& Text(s, "kind") == "World" && Text(s, "plays") == plays && Text(s, "gifts") == "1";
		}

		static float Charge(JsonElement s) => s.GetProperty("charge")[0].GetSingle();

		static bool Slots(JsonElement state, string left)
		{
			return Flag(state, "joints") && Matches("slots") && Matches("sockets");
			bool Matches(string field) => state.GetProperty(field)[0].GetString() == left && state.GetProperty(field)[1].GetString() == "0";
		}
	}
}
