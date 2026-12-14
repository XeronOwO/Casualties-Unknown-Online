namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class ScrapEaterCase() : SharedMachineCase("scrapeater")
{
	public override string Name => "scrap-eater";
	public override bool LeavesTheRunChanged => true;

	protected override async Task ExerciseAsync(CaseContext context, CancellationToken token)
	{
		foreach (var guestFirst in new[] { true, false })
		{
			var station = await StageAsync(context, guestFirst ? "-4" : "4", token).ConfigureAwait(false);
			await CheckAsync("unpaid", "", 0f, 0, 0).ConfigureAwait(false);
			var first = await UseAsync(context, station, guestFirst, guestFirst ? "1" : "0.5", token, bag: true).ConfigureAwait(false);
			await CheckAsync("partial", first, guestFirst ? 1f : 0.5f, guestFirst ? 67 : 33, 1).ConfigureAwait(false);
			if (guestFirst)
			{
				await RejoinAsync(context, token).ConfigureAwait(false);
				await CheckAsync("restored partial", first, 1f, 67, 1).ConfigureAwait(false);
			}
			var race = guestFirst ? await CompeteAsync(context, station, "0.5", 0.5f, token).ConfigureAwait(false) : null;
			var second = race?.Winner ?? await UseAsync(context, station, true, "1", token).ConfigureAwait(false);
			Require(first != second, "two payments used the same scrap instance");
			await CheckAsync("paid", first + "," + second, 1.5f, 100, 2, "1").ConfigureAwait(false);
			if (race is not null)
			{
				await CheckHandAsync(context, station, race.Retained, context.MemberId, "lost payment race", token).ConfigureAwait(false);
			}
			else
			{
				await RejoinAsync(context, token).ConfigureAwait(false);
				await CheckAsync("restored paid", first + "," + second, 1.5f, 100, 2).ConfigureAwait(false);
			}

			Task CheckAsync(string step, string ids, float amount, int percent, int count, string plays = "0")
			{
				var state = count == 2 ? "open" : "closed";
				return BothAsync(context, (guestFirst ? "guest first " : "host first ") + step, "scrap-eater-state",
					[("x", station.X), ("y", station.Y), ("payments", ids), ("layout", "adjacent")],
					(s, _) => s.GetProperty("amount").GetSingle() == amount && s.GetProperty("sibling").GetSingle() == 0f
						&& Flag(s, "gauge") && s.GetProperty("percent").GetInt32() == percent && s.GetProperty("terminal").GetInt32() == count
						&& Text(s, "present") == "0" && Text(s, "machine") == state && Text(s, "door") == state && Text(s, "otherMachine") == "closed"
						&& Text(s, "plays") == plays, token);
			}
		}
	}
}
