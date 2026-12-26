using System.Diagnostics;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class DenseMovementCase : AcceptanceCase
{
	public override string Name => "dense-movement";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var run = context.Session;
		var host = run.HostUrl;
		var guest = run.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		var restored = File.Exists(Path.Combine(context.SaveRoot!, "dense.fixture"));
		if (restored)
		{
			context.Note(await run.EnsureHostSessionAsync(token));
			context.Note(await run.EnsureMemberSessionAsync(token));
			await SaveContinueCycle.ContinueOnlyAsync(context, token);
			await run.WaitForMemberInCurrentRunAsync(token);
		}
		else
		{
			await run.EnsurePairAsync(token);
		}
		await Task.WhenAll(context.WaitForHostBodyAsync(token), context.WaitForMemberBodyAsync(token));
		await context.WaitForCustodyAsync(token);
		await Task.WhenAll(run.CloseWindowAsync(host, token), run.CloseWindowAsync(guest, token));
		var site = await Read(host, "site");
		context.Read("site", site);
		if (!restored)
		{
			var x = (int)Number(site, "x");
			var y = (int)Number(site, "y");
			foreach (var center in new[] { x, x - 72, x + 72 })
			{
				await Command($"/fill {center - 7} {y - 5} {center + 7} {y + 5} casualties_unknown:air");
				await Command($"/fill {center - 7} {y - 6} {center + 7} {y - 6} casualties_unknown:wood");
			}
			context.Read("category", await Read(host, "seed"));
		}

		var before = await Task.WhenAll(Ready(host), Ready(guest));
		context.Read("host objects", before[0]);
		context.Read("guest objects", before[1]);
		var ids = Ids(before[0]);
		Require(ids.SetEquals(Ids(before[1])), "different dense area");
		if (!restored)
		{
			Require((await SaveContinueCycle.SaveAndNameAsync(context, token)).Length > 0, "no command cut");
			await File.WriteAllLinesAsync(Path.Combine(context.SaveRoot!, "dense.fixture"), ids, token);
		}
		else
		{
			var original = await File.ReadAllLinesAsync(Path.Combine(context.SaveRoot!, "dense.fixture"), token);
			Require(ids.IsSupersetOf(original), "missing saved objects");
		}

		// Evaluating a second recipe stalls the game thread. Read only after the pass ends.
		var mark = AcceptanceLog.Mark(context.HostLogPath);
		await Read(guest, "sample");
		await Read(host, "sample");
		await AcceptanceLog.WaitAsync(context.HostLogPath, mark, "CUO density sample finished", TimeSpan.FromSeconds(26), token);
		using var tick = new PeriodicTimer(TimeSpan.FromSeconds(2));
		var watch = Stopwatch.StartNew();
		do
		{
			var frames = await Task.WhenAll(Read(host, "read"), Read(guest, "read"));
			if (frames.All(row => row.GetProperty("finished").GetBoolean()))
			{
				foreach (var (role, row) in new[] { ("host", frames[0]), ("guest", frames[1]) })
				{
					foreach (var phase in row.GetProperty("result").EnumerateArray())
					{
						context.Read(role + " " + Text(phase, "phase"), phase);
					}
				}
				foreach (var url in new[] { host, guest })
				{
					var comparison = await Read(url, "compare");
					context.Read(url == host ? "host layout" : "guest layout", comparison);
					Require(Number(comparison, "count") > 0 && Number(comparison, "differences") == 0, "changed layout membership or order");
				}
				var member = await run.SingleMemberIdAsync(token) ?? throw new AssertionException("missing guest after movement");
				await Command($"/tp {member} {Number(site, "x")} {Number(site, "y")}");
				var target = await UntilAsync(() => Read(guest, "near"), s => ids.Contains(Text(s, "target")), "moving back to the pile", token);
				var id = Text(target, "target");
				Task<JsonElement> Interact(string mode) => fixture.ReadAsync(guest, "category-items", token, ("mode", mode), ("id", id));
				Require((await Interact("pickup")).GetProperty("held").GetBoolean(), "pickup failed");
				await UntilAsync(() => Read(host, "inspect"), s => !Ids(s).Contains(id), "host pickup", token);
				Require(!(await Interact("drop")).GetProperty("held").GetBoolean(), "release failed");
				await UntilAsync(() => Read(host, "inspect"), s => Ids(s).Contains(id), "host release", token);
				context.Note("guest picked up and released " + Text(target, "kind") + " with its original id");
				return;
			}
		} while (watch.Elapsed.TotalSeconds < 40 && await tick.WaitForNextTickAsync(token));
		throw new AssertionException("the movement sample did not finish");

		Task<JsonElement> Read(string url, string mode) => fixture.ReadAsync(url, "dense-movement", token, ("mode", mode));
		Task<JsonElement> Ready(string url) => UntilAsync(() => Read(url, "freeze"), s => Number(s, "items") >= 50, "dense scene", token);
		static HashSet<string> Ids(JsonElement row) => row.GetProperty("ids").EnumerateArray().Select(x => x.ToString()).ToHashSet();

		async Task Command(string line)
		{
			var answer = await fixture.ReadAsync(host, "console-run", token, ("line", line));
			Require(answer.GetProperty("accepted").GetBoolean() && Text(answer, "error") == "", line + " " + answer);
		}
	}
}
