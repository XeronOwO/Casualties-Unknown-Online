using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Restore a partially paid door and an occupied second socket in a generated medical building.</summary>
internal sealed class MachineContinueCase() : SharedMachineCase("rechargingstation")
{
	public override string Name => "machine-continue";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool LeavesTheRunChanged => true;

	protected override async Task ExerciseAsync(CaseContext context, CancellationToken token)
	{
		Require(!string.IsNullOrEmpty(context.SaveRoot), "machine restore needs isolated saves");
		var started = await context.RecipeAsync("stage-layer-descent", token, ("depth", "1"));
		Require(Flag(started, "ok"), "could not descend to medical buildings " + started);
		var sites = await LocateAsync();
		await GroundAsync("generated ground");
		var supports = await BothAsync(context, "supports", "support-drop", SupportArgs("find", "0", "0", "0"), (_, _) => true, token);
		var shared = Cells(supports[0]).Intersect(Cells(supports[1])).Take(2).ToArray();
		Require(shared.Length == 2, "need two common generated support cells");
		var hostDrop = await BreakSupportAsync(shared[0], "0.3125", guest: false);
		var guestDrop = await BreakSupportAsync(shared[1], "0.6875", guest: true);
		var charger = new Station(Text(sites[0], "chargerX"), Text(sites[0], "chargerY"));
		var eater = new Station(Text(sites[0], "eaterX"), Text(sites[0], "eaterY"), "scrapeater");
		var baseline = "";
		var gift = "";
		var door = "";
		var right = "";
		var first = "";
		var before = 0f;
		try
		{
			await MoveAsync(eater);
			await Task.WhenAll(context.RecipeAsync("clear-carried", token, ("slots", "6")), context.MemberRecipeAsync("clear-carried", token, ("slots", "6")));
			await ProgressAsync("unpaid", "", 0);
			first = await UseAsync(context, eater, true, "1", token, bag: true);
			await ProgressAsync("partial payment", first, 1);
			await MoveAsync(charger);
			var empty = await BatteryAsync("unused", "0", "0", 0);
			baseline = Text(empty[0], "players");
			var left = await UseAsync(context, charger, false, "0.1", token);
			var received = await BatteryAsync("first gift", left, "0", 1);
			gift = Text(received[0], "giftId");
			Require(gift != "0" && Text(received[1], "giftId") == gift, "first gift identity differs");
			right = await UseAsync(context, charger, true, "0.2", token);
			await BatteryAsync("two sockets", left, right, 2);
			Require(await UseAsync(context, charger, false, "0", token, mode: "take") == left, "took the wrong battery");
			var remaining = await BatteryAsync("only socket one", "0", right, 3);
			before = remaining[0].GetProperty("committed").GetSingle();
		}
		finally
		{
			await UnpinAsync();
		}
		var ground = await GroundAsync("ground at save");
		var missingBefore = await MissingBatteryCountAsync();
		await SaveContinueCycle.SaveAsync(context, token);
		await RecordAsync(context, "start", token);
		context.Note(await SaveContinueCycle.ContinueWithMemberAtMenuAsync(context, token));
		context.Note(await context.Session.EnsureMemberAsync(token));
		sites = await LocateAsync();
		await CheckDropAsync(shared[0], "0.3125", hostDrop);
		await CheckDropAsync(shared[1], "0.6875", guestDrop);
		await GroundAsync("ground after Continue", ground);
		try
		{
			await MoveAsync(charger);
			var restored = await BatteryAsync("continued second socket", "0", right, 0);
			Require(restored.All(s => s.GetProperty("charge")[1].GetSingle() + 0.01f >= before), "charge lost while restoring");
			var missingAfter = await MissingBatteryCountAsync();
			context.Note($"guest missing battery corrections for {right} during Continue: {missingAfter - missingBefore}");
			Require(missingAfter == missingBefore, "the guest reported a missing socket battery during Continue");
			await MoveAsync(eater);
			await ProgressAsync("continued partial payment", first, 1);
			var next = await UseAsync(context, eater, true, "0.5", token);
			Require(first != next, "continued machine consumed the same item twice");
			await ProgressAsync("paid after Continue", first + "," + next, 2);
		}
		finally
		{
			await UnpinAsync();
		}

		async Task<int> MissingBatteryCountAsync()
		{
			var log = await context.MemberLogTailAsync($"(Instance {right}) not found locally", 1, token);
			return int.TryParse(Text(log, "count"), out var count) && count >= 0
				? count : throw new AssertionException("could not read the guest's item corrections: " + log);
		}

		Task<JsonElement[]> LocateAsync() => BothAsync(context, "medical building", "machine-sites", [], (_, _) => true, token, 65);
		static IEnumerable<string> Cells(JsonElement state) => state.GetProperty("cells").EnumerateArray().Select(c => c.GetString()!).Where(c => c.Length > 0);
		static (string, string)[] SupportArgs(string mode, string x, string y, string condition) => [("mode", mode), ("x", x), ("y", y), ("condition", condition)];

		async Task<string> BreakSupportAsync(string support, string condition, bool guest)
		{
			var cell = support.Split(',');
			await BothAsync(context, "arm " + support, "support-drop", SupportArgs("arm", cell[0], cell[1], condition),
				(s, _) => Flag(s, "standing") && Text(s, "copies") == "0", token);
			await DamageAsync(!guest, "1");
			await BothAsync(context, "partial " + support, "support-drop", SupportArgs("read", cell[0], cell[1], condition),
				(s, _) => Flag(s, "standing") && Flag(s, "damaged") && Text(s, "buildings") == "1" && Text(s, "copies") == "0", token);
			await DamageAsync(guest, "1000");
			return await CheckDropAsync(support, condition, null);

			async Task DamageAsync(bool member, string damage)
			{
				(string, string)[] args = [("x", cell[0]), ("y", cell[1]), ("dmg", damage)];
				var hit = member ? await context.MemberRecipeAsync("block-break-at", token, args) : await context.RecipeAsync("block-break-at", token, args);
				Require(Flag(hit, "ok"), "support damage " + hit);
			}
		}

		async Task<string> CheckDropAsync(string support, string condition, string? expected)
		{
			var cell = support.Split(',');
			var pair = await BothAsync(context, (expected == null ? "broken " : "restored ") + support, "support-drop", SupportArgs("read", cell[0], cell[1], condition),
				(s, _) => !Flag(s, "standing") && Text(s, "buildings") == "0" && Text(s, "copies") == "1" && Text(s, "id") != "0"
					&& (expected == null || Text(s, "id") == expected), token);
			Require(Text(pair[0], "id") == Text(pair[1], "id"), "support loss produced different drops " + support);
			return Text(pair[0], "id");
		}

		async Task<string> GroundAsync(string step, string? expected = null)
		{
			var pair = await BothAsync(context, step, "ground-census", [], (s, _) => s.GetProperty("count").GetInt32() > 0
				&& Text(s, "missing") == "0" && Text(s, "duplicate") == "0" && Text(s, "unknown") == "0"
				&& (expected == null || Text(s, "fingerprint") == expected), token);
			Require(Text(pair[0], "fingerprint") == Text(pair[1], "fingerprint"), "ground identity differs at " + step);
			return Text(pair[0], "fingerprint");
		}

		Task MoveAsync(Station station) => MoveBodiesAsync("place", station.X, station.Y, token);
		async Task UnpinAsync()
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			await MoveBodiesAsync("unpin", "0", "0", cleanup.Token);
		}
		async Task MoveBodiesAsync(string mode, string x, string y, CancellationToken ct)
		{
			var pair = await Task.WhenAll(context.RecipeAsync("drill-pod-body", ct, Args(0)), context.MemberRecipeAsync("drill-pod-body", ct, Args(1)));
			Require(pair.All(s => Flag(s, "ok")), "body placement failed " + mode);
			(string, string)[] Args(int i) => [("mode", mode), ("x", x), ("y", y), ("bodyInstance", Text(sites[i], "body"))];
		}

		Task<JsonElement[]> BatteryAsync(string step, string a, string b, int plays) => BothAsync(context, step, "battery-charger-state",
			[("x", charger.X), ("y", charger.Y), ("baseline", baseline), ("tracked", b)], (s, _) =>
				Flag(s, "joints") && s.GetProperty("plays").GetInt32() == plays && Matches(s, "slots", a, b) && Matches(s, "sockets", a, b)
				&& (a == "0" && b == "0" ? Flag(s, "firstTime") : !Flag(s, "firstTime") && Text(s, "gifts") == "1" && (gift == "" || Text(s, "giftId") == gift))
				&& (b == "0" || Text(s, "copies") == "1" && s.GetProperty("committed").GetSingle() >= 0.2f), token);

		async Task ProgressAsync(string step, string payments, int count)
		{
			var expected = count == 2 ? "open" : "closed";
			var pair = await BothAsync(context, step, "scrap-eater-state", [("x", eater.X), ("y", eater.Y), ("payments", payments), ("layout", "generated")],
				(s, _) => Flag(s, "gauge") && Text(s, "percent") == (count == 0 ? "0" : count == 1 ? "67" : "100")
					&& s.GetProperty("terminal").GetInt32() == count && Text(s, "present") == "0" && Text(s, "machine") == expected
					&& Text(s, "door") == expected && Text(s, "plays") == (count == 2 ? "1" : "0"), token);
			var position = Text(pair[0], "doorX") + "," + Text(pair[0], "doorY");
			Require((door == "" || door == position) && position == Text(pair[1], "doorX") + "," + Text(pair[1], "doorY"), "door identity changed");
			door = position;
		}

		static bool Matches(JsonElement s, string key, string a, string b) => s.GetProperty(key)[0].GetString() == a && s.GetProperty(key)[1].GetString() == b;
	}
}
