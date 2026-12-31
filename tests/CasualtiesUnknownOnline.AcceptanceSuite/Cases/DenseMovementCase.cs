using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class DenseMovementCase : AcceptanceCase
{
	internal const string BaselineName = "dense.fixture";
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
		var path = Path.Combine(context.SaveRoot ?? throw new AssertionException("requires scratch saves"), BaselineName);
		var saved = File.Exists(path)
			? JsonSerializer.Deserialize<DenseMovementBaseline>(await File.ReadAllTextAsync(path, token))
				?? throw new AssertionException("missing saved baseline")
			: null;
		using var launch = JsonDocument.Parse(File.ReadAllText(context.PidsPath ?? throw new AssertionException("requires a launch receipt")));
		var guestRoot = launch.RootElement.GetProperty("guest").GetProperty("root").GetString()!;
		var guestLog = Path.Combine(guestRoot, "BepInEx", "LogOutput.log");
		foreach (var log in new[] { context.HostLogPath, guestLog })
		{
			const string installed = "Game Adapter patches installed and verified";
			context.Note(AcceptanceLog.Find(log, 0, installed) ?? throw new AssertionException("missing patch verification"));
		}
		if (saved != null)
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
		Dictionary<string, string> expected;
		if (saved == null)
		{
			var x = (int)Number(site, "x");
			var y = (int)Number(site, "y");
			var probe = (int)Number(site, "probeY");
			await Command($"/fill {x - 6} {probe - 6} {x + 6} {probe + 6} casualties_unknown:wood");
			await Command($"/fill {x - 12} {y - 5} {x + 12} {y + 5} casualties_unknown:air");
			await Command($"/fill {x - 12} {y - 6} {x + 12} {y - 6} casualties_unknown:wood");
			var seed = await Read(host, "seed");
			context.Read("category", seed);
			Require(DenseMovementBaseline.SeedGroupsReady(seed), "not all three category batches were spawned");
			var kinds = seed.GetProperty("kinds").Deserialize<string[]>()!;
			expected = DenseMovementBaseline.LooseItems(seed);
			Require(DenseMovementBaseline.SeedReady(expected, kinds), "missing or unexpected spawned definitions");
		}
		else
		{
			expected = saved.Items;
		}

		var hostObjects = await UntilAsync(() => Read(host, "freeze"),
			s => DenseMovementBaseline.MatchesPile(s, expected, allowExtra: true), "complete pile on host", token);
		context.Read("host objects", hostObjects);
		var items = DenseMovementBaseline.LooseItems(hostObjects);
		var guestObjects = await UntilAsync(() => Read(guest, "freeze"),
			s => DenseMovementBaseline.MatchesPile(s, items, allowExtra: false), $"all {items.Count} host items on guest", token);
		context.Read("guest objects", guestObjects);
		var member = await run.SingleMemberIdAsync(token) ?? throw new AssertionException("missing guest");
		var owner = Text(await run.ActionAsync(host, "state", token), "steamId");
		Require(owner.Length > 0 && owner != member, "expected two distinct players");
		var baseline = new DenseMovementBaseline(owner, member, items, saved?.Spawned ?? expected.Keys.ToArray());
		if (saved == null)
		{
			await SaveContinueCycle.SaveAsync(context, token);
			await File.WriteAllTextAsync(path, JsonSerializer.Serialize(baseline), token);
			context.Note($"saved {items.Count} central items");
		}
		else
		{
			saved.CheckRestored(baseline);
			baseline = saved;
			context.Note($"same pair continued with all {baseline.Items.Count} saved central items");
		}

		await CheckTerrainAsync(cleared: false);
		// Evaluating a second recipe stalls the game thread. Read only after the pass ends.
		var hostMark = AcceptanceLog.Mark(context.HostLogPath);
		var guestMark = AcceptanceLog.Mark(guestLog);
		await Task.WhenAll(Read(guest, "sample"), Read(host, "sample"));
		const string finished = "CUO density sample finished";
		var budget = TimeSpan.FromSeconds(40);
		var markers = await Task.WhenAll(
			AcceptanceLog.WaitAsync(context.HostLogPath, hostMark, finished, budget, token),
			AcceptanceLog.WaitAsync(guestLog, guestMark, finished, budget, token));
		Require(markers[0] != null, "host movement sample did not finish");
		Require(markers[1] != null, "guest movement sample did not finish");
		var frames = await Task.WhenAll(Read(host, "read"), Read(guest, "read"));
		foreach (var (role, row) in new[] { ("host", frames[0]), ("guest", frames[1]) })
		{
			foreach (var phase in row.GetProperty("result").EnumerateArray())
			{
				context.Read(role + " " + Text(phase, "phase"), phase);
			}
			var stalls = DenseMovementBaseline.CheckSample(row, role == "guest");
			context.Note($"{role} intervals of at least 100 ms during sampling: {stalls}");
		}
		await CheckTerrainAsync(cleared: true);
		foreach (var url in new[] { host, guest })
		{
			var comparison = await Read(url, "compare");
			context.Read(url == host ? "host layout" : "guest layout", comparison);
			Require(Number(comparison, "count") > 0 && Number(comparison, "differences") == 0, "changed layout membership or order");
			var chunk = await Read(url, "chunk");
			context.Read(url == host ? "host chunk" : "guest chunk", chunk);
			DenseMovementBaseline.CheckChunk(chunk);
		}

		await Command($"/tp {member} {Number(site, "x")} {Number(site, "y")}");
		var target = await UntilAsync(() => Read(guest, "near"), s => baseline.ReachableDrop(s) != null, "reaching a spawned item", token);
		var id = baseline.ReachableDrop(target)!;
		Task<JsonElement> Interact(string mode) => fixture.ReadAsync(guest, "category-items", token, ("mode", mode), ("id", id));
		Require((await Interact("pickup")).GetProperty("held").GetBoolean(), "pickup failed");
		await UntilAsync(() => Read(host, "inspect"), s => baseline.InGuestHands(s, id), "host confirmed guest custody", token);
		Require(!(await Interact("drop")).GetProperty("held").GetBoolean(), "release failed");
		await Task.WhenAll(new[] { host, guest }.Select(url =>
			UntilAsync(() => Read(url, "inspect"), s => baseline.Released(s, id), "released item", token)));
		context.Note("guest picked up and released " + baseline.Items[id] + " with its original id on both clients");
		var stationary = baseline.CheckInitialCollisions(hostObjects, restored: saved != null);
		context.Note($"all {baseline.Spawned.Length} host drops matched their prefab collision mode ({stationary} at rest)");

		Task<JsonElement> Read(string url, string mode) => fixture.ReadAsync(url, "dense-movement", token, ("mode", mode));

		async Task CheckTerrainAsync(bool cleared)
		{
			foreach (var (role, url) in new[] { ("host", host), ("guest", guest) })
			{
				var label = role + (cleared ? " after carve" : " before carve");
				var terrain = await UntilAsync(() => Read(url, "terrain"),
					s => DenseMovementBaseline.MatchesCavity(s, cleared), label, token);
				context.Read(label, terrain);
			}
		}

		async Task Command(string line)
		{
			var answer = await fixture.ReadAsync(host, "console-run", token, ("line", line));
			Require(answer.GetProperty("accepted").GetBoolean() && Text(answer, "error") == "", line + " " + answer);
		}
	}
}
