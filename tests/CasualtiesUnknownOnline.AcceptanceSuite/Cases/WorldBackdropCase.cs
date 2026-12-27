using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class WorldBackdropCase : AcceptanceCase
{
	public override string Name => "world-backdrop";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		Require(!string.IsNullOrEmpty(context.SaveRoot), "backdrop checks require an isolated world");
		var run = context.Session;
		var fixture = new RemoteInventoryFixture(context);
		context.Note(await run.StartFreshRunAsync(token));
		context.UseMember(await run.SingleMemberIdAsync(token) ?? throw new AssertionException("missing guest"));
		var member = context.MemberId;
		var surfaces = new List<JsonElement>();
		var expected = await Compare("fresh", 0);
		await context.RejoinMemberAsync(token);
		Require(context.MemberId == member, "rejoin changed member identity");
		Require(await Compare("late entry", 0) == expected, "rejoining rerolled the sky");
		var skip = await context.RecipeAsync("native-console-route", token, ("line", "skiplayer"));
		Require(skip is { } state && Text(state, "lastHistory") == "skiplayer", "the host did not descend");
		Require(await Compare("descent", 1) == expected, "a new layer rerolled the sky");
		await SaveContinueCycle.LeaveWorldAsync(context, token);
		await SaveContinueCycle.WaitForSubscribedMemberAtMenuAsync(context, member, token);
		await SaveContinueCycle.ContinueOnlyAsync(context, token);
		context.Note(await run.WaitForMemberToFollowContinueAsync(member, token));
		Require(await Compare("continue", 1) == expected, "Continue rerolled the sky");
		Require(surfaces.All(row => Number(row, "visible") > 0 && Number(row, "covered") > 0), "no sky visible through air on a surface entry");

		async Task<string> Compare(string step, int depth)
		{
			await context.WaitForCustodyAsync(token);
			var host = await Read(run.HostUrl, "-1", "-1");
			var guest = await Read(run.MemberUrl, Text(host, "x"), Text(host, "y"));
			context.Read(step + " host", host);
			context.Read(step + " member", guest);
			Require(Text(host, "sky") == Text(guest, "sky"), step + " sky differs");
			Require(Text(host, "rain") == Text(guest, "rain"), step + " rain differs");
			Require(Text(host, "sprite") == Text(guest, "sprite") && Number(host, "holes") == Number(guest, "holes"),
				step + " backdrop generation differs");
			Require(Text(host, "pose") == Text(guest, "pose"), step + " wall openings do not line up");
			foreach (var row in new[] { host, guest })
			{
				Require(Number(row, "front") == 0 && Text(row, "overlay") == bool.FalseString, step + " expected open air");
				Require(Text(row, "field") == Text(row, "sky") && Text(row, "tint") == Text(row, "local"),
					step + " the sky field or local tint disagrees with the material");
				if (depth == 0)
				{
					surfaces.Add(row);
				}
			}

			return Text(host, "sky") + "/" + Text(host, "rain");

			Task<JsonElement> Read(string url, string x, string y) =>
				UntilAsync(() => fixture.ReadAsync(url, Name, token, ("x", x), ("y", y)),
					row => Text(row, "ready") == bool.TrueString && Number(row, "depth") == depth, step, token);
		}
	}
}
