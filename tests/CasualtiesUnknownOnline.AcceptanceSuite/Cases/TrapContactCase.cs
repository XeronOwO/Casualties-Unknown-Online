using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class TrapContactCase(string prefab, string kind, bool looseObject = false) : AcceptanceCase
{
	public override string Name => looseObject ? "jumppad-object" : prefab == "crystalsmall" ? "electric-crystal-contact" : prefab + "-contact";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Position;

	public override async Task PrepareWorldAsync(CaseContext context, CancellationToken cancellationToken)
	{
		if (prefab != "cactus")
		{
			return;
		}
		// The sawblade case leaves a Desolate world. Only the retail spine test needs a different rule.
		var mode = await context.RecipeAsync("run-setting-read", cancellationToken, ("key", "cuocactusknockdown"));
		if (mode?.GetProperty("value").GetString() == bool.TrueString)
		{
			context.Note(await context.Session.StartFreshRunAsync(cancellationToken));
		}
	}

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		if (prefab != "crystalsmall")
		{
			await CheckAsync(context, false, token);
			return;
		}

		const string fixture = "electric-crystal";
		var peers = new[] { context.Session.HostUrl, context.Session.MemberUrl };
		await Task.WhenAll(peers.Select(async url =>
		{
			var reply = await context.Session.ActionAsync(url, "declare", token, ("-Declare", fixture));
			Require(reply.TryGetProperty("declared", out var declared) && declared.GetBoolean(), "cannot prepare crystal", reply);
		}));
		try
		{
			await ConfigureAsync("arm", token);
			await CheckAsync(context, false, token);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			await ConfigureAsync("stop", cleanup.Token);
		}

		Task ConfigureAsync(string mode, CancellationToken ct) => Task.WhenAll(peers.Select(async url =>
		{
			var reply = await context.Session.RecipeAtAsync(url, fixture, new Dictionary<string, string> { ["mode"] = mode }, ct);
			if (reply is not { } row || !row.GetProperty("ok").GetBoolean())
			{
				throw new AssertionException("electric crystal " + mode + " failed " + reply);
			}
		}));
	}

	internal static Task CheckKnockdownAsync(CaseContext context, CancellationToken token) =>
		new TrapContactCase("cactus", "CactusHit").CheckAsync(context, true, token);

	private async Task CheckAsync(CaseContext context, bool knockdown, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		if (prefab == "cactus")
		{
			var mode = await context.MemberRecipeAsync("run-setting-read", token, ("key", "cuocactusknockdown"));
			if (mode?.GetProperty("value").GetString() != knockdown.ToString())
			{
				throw new AssertionException("wrong cactus rule " + mode);
			}
		}
		if (prefab == "cactus" && !knockdown)
		{
			var reply = await context.Session.ActionAsync(context.Session.MemberUrl, "declare", token, ("-Declare", "cactus-departure"));
			if (!reply.TryGetProperty("declared", out var declared) || !declared.GetBoolean())
			{
				throw new AssertionException("cannot arm cactus departure " + reply);
			}
		}
		var key = "";
		var instance = "0";
		var stage = await ProbeAsync(true, "stage");
		instance = stage.GetProperty("instance").GetRawText();
		var before = await UntilAsync(true, row => Number(row, "cooldown") <= 0);
		key = before.GetProperty("key").GetString()!;
		instance = "0";
		try
		{
			var peer = await UntilAsync(false, row => Number(row, "cooldown") <= 0);
			context.Read(prefab + " guest ready", before);
			context.Read(prefab + " host ready", peer);
			Require(Number(before, "pieces") == 0 && Number(before, "health") == Number(peer, "health"), "initial state", before);
			if (prefab == "jumppad")
			{
				await CheckPadAsync(context, key, looseObject ? null : () => ContactAsync(before, peer), token);
				return;
			}
			await ContactAsync(before, peer);
			if (prefab == "cactus" && !knockdown)
			{
				await ProbeAsync(true, "extract");
				var lift = await context.MemberRecipeAsync("medical-shrapnel", token, ("mode", "self-lift"));
				if (lift is not { } row || !row.GetProperty("ok").GetBoolean() || Number(row, "count") != 0)
				{
					throw new AssertionException("native cactus spine removal failed " + lift);
				}
				var rearmed = await UntilAsync(true, r => Number(r, "pieces") == 0 && Number(r, "cooldown") <= 0);
				context.Read("guest after extraction", rearmed);
				await ContactAsync(rearmed, await ProbeAsync(false, "read"));
			}
		}
		finally
		{
			await Task.WhenAll(ProbeAsync(true, "cleanup"), ProbeAsync(false, "cleanup"));
		}

		async Task ContactAsync(JsonElement local, JsonElement observer)
		{
			var mark = AcceptanceLog.Mark(context.HostLogPath);
			var action = await ProbeAsync(true, knockdown ? "knock" : "touch");
			context.Read(prefab + " guest touch", action);
			var result = prefab switch
			{
				"cactus" when knockdown => await UntilAsync(true, row => !row.GetProperty("standing").GetBoolean()
					&& Number(row, "health") < Number(local, "health")),
				"cactus" => await UntilAsync(true, row => Number(row, "pieces") > 0 && Math.Abs(Number(row, "x") - Number(row, "bx")) > 4f),
				"jumppad" => await UntilAsync(true, row => Number(row, "cooldown") > 0),
				_ => action,
			};
			context.Read(prefab + " guest after", result);
			var receipt = "EntityEventHandler] [TrapEvent] kind=" + kind + " pos=";
			var received = await AcceptanceLog.WaitAsync(context.HostLogPath, mark, receipt, TimeSpan.FromSeconds(6), token);
			Require(received != null, "missing host receipt", result);
			if (knockdown)
			{
				// Observe beyond the native Stay cooldown without pulling the body off the cactus.
				var later = await UntilAsync(true, row => Number(row, "time") > Number(result, "time") + 0.55f);
				context.Read("guest after knockdown", later);
				Require(Number(later, "pieces") == 0 && Number(later, "health") == Number(result, "health"), "stacked injury", later);
			}
			var remote = prefab == "crystalsmall" ? await ProbeAsync(false, "touch") : await UntilAsync(false, row => prefab == "cactus"
				? Number(row, "health") == Number(observer, "health") - (knockdown ? 30 : 10) : Number(row, "cooldown") > 0);
			context.Read(prefab + " host after", remote);
			var reports = AcceptanceLog.Count(context.HostLogPath, mark, receipt);
			var applied = AcceptanceLog.Count(context.HostLogPath, mark, "[TrapEvent] host applied " + kind);
			context.Note($"{kind} host received {reports}, applied {applied}");
			Require(reports == 1 && applied == 1, "expected a single shared effect", remote);
			Require(Math.Abs(Number(observer, "skin") - Number(remote, "skin")) < 0.2f && Number(observer, "pieces") == Number(remote, "pieces")
				&& observer.GetProperty("standing").GetBoolean() == remote.GetProperty("standing").GetBoolean(), "observer affected", remote);
			var skinLoss = Number(local, "skin") - Number(result, "skin");
			switch (prefab)
			{
				case "crystalsmall":
					Require(skinLoss > 0 && Number(result, "cooldown") == 30 && Number(remote, "cooldown") is > 0 and <= 30,
						"electric crystal cooldown", result);
					break;
				case "cactus" when knockdown:
					Require(local.GetProperty("standing").GetBoolean() && Number(result, "shock") > 10
						&& Number(result, "health") == Number(remote, "health") && Number(result, "pieces") == 0
						&& Math.Abs(skinLoss - 10f) < 0.2f, "cactus knockdown", result);
					break;
				case "cactus":
					Require(Number(result, "health") == Number(remote, "health") && Number(result, "pieces") == 1
						&& Math.Abs(skinLoss - 10f) < 0.2f && result.GetProperty("standing").GetBoolean(), "cactus injury", result);
					break;
				case "barbedwirefence":
					Require(Number(result, "cooldown") == 10 && Number(remote, "cooldown") <= 10 && skinLoss > 0 && Number(result, "footHits") == 2
						&& result.GetProperty("hitSprite").GetBoolean() && remote.GetProperty("hitSprite").GetBoolean(), "fence injury or sprite", result);
					break;
				case "jumppad":
					Require(Number(result, "cooldown") <= 15 && Number(remote, "cooldown") <= 15, "limb cooldown", result);
					break;
			}
		}

		async Task<JsonElement> ProbeAsync(bool guest, string mode)
		{
			var args = new[] { ("mode", mode), ("prefab", prefab), ("key", key), ("instance", instance) };
			var row = guest ? await context.MemberRecipeAsync("trap-contact", token, args) : await context.RecipeAsync("trap-contact", token, args);
			return row is { } result && result.GetProperty("ok").GetBoolean() ? result : throw new AssertionException(prefab + " " + mode + " failed " + row);
		}

		async Task<JsonElement> UntilAsync(bool guest, Func<JsonElement, bool> matches)
		{
			var watch = Stopwatch.StartNew();
			using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
			JsonElement row;
			do
			{
				row = await ProbeAsync(guest, "read");
				if (Number(row, "found") == 1 && matches(row))
				{
					return row;
				}
			} while (watch.Elapsed < TimeSpan.FromSeconds(6) && await timer.WaitForNextTickAsync(token));
			throw new AssertionException($"{prefab} {(guest ? "guest" : "host")} state timeout {row}");
		}
	}

	private static async Task CheckPadAsync(CaseContext context, string key, Func<Task>? touch, CancellationToken token)
	{
		const string probe = "jumppad-object";
		var id = "";
		await Task.WhenAll(DeclareAsync(context.Session.HostUrl), DeclareAsync(context.Session.MemberUrl));
		try
		{
			var arm = touch is null ? "arm-item" : "arm";
			await Task.WhenAll(ReadAsync(false, arm, token), ReadAsync(true, arm, token));
			if (touch is not null)
			{
				await touch();
				var limbs = await Task.WhenAll(ReadAsync(false, "read", token), ReadAsync(true, "read", token));
				context.Read("host limb replay", limbs[0]);
				context.Read("guest limb contact", limbs[1]);
				Require(Number(limbs[1], "limbLaunches") == 1 && Number(limbs[1], "launched") == 1
					&& Number(limbs[1], "minLaunchVelocity") == 65, "native limb launch", limbs[1]);
				Require(Number(limbs[0], "limbLaunches") == 0 && Number(limbs[0], "launched") == 0, "observer launch", limbs[0]);
				foreach (var side in limbs)
				{
					Require(Number(side, "plays") == 1 && Number(side, "shakes") == 1 && Number(side, "impulses") == 0,
						"limb presentation", side);
				}
				return;
			}

			await ReadAsync(false, "drop", token);
			var watch = Stopwatch.StartNew();
			using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
			JsonElement[] pair;
			do
			{
				pair = await Task.WhenAll(ReadAsync(false, "read", token), ReadAsync(true, "read", token));
				id = pair[0].GetProperty("identity").GetString()!;
				if (pair.All(r => Number(r, "cooldown") > 0 && Number(r, "peakHeight") > 1 && Number(r, "plays") > 0))
				{
					break;
				}
			} while (watch.Elapsed < TimeSpan.FromSeconds(6) && await timer.WaitForNextTickAsync(token));
			context.Read("host item contact", pair[0]);
			context.Read("guest item replay", pair[1]);
			Require(id is not ("" or "0") && pair[1].GetProperty("identity").GetString() == id
				&& Number(pair[0], "readyContacts") == 1 && Number(pair[0], "impulses") == 1 && Number(pair[0], "launched") == 1,
				"host launch", pair[0]);
			Require(Number(pair[1], "launched") == 0 && Number(pair[1], "readyContacts") == 0 && Number(pair[1], "impulses") == 0,
				"guest item launch", pair[1]);
			foreach (var side in pair)
			{
				Require(Number(side, "cooldown") is > 0 and <= 15 && Number(side, "limbLaunches") == 0
					&& Number(side, "plays") == 1 && Number(side, "shakes") == 0 && Number(side, "peakHeight") > 1, "pad replay or motion", side);
			}
			await GroundCensus.CheckPairAsync(context, "after loose launch", token);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			await Task.WhenAll(ReadAsync(false, "stop", cleanup.Token), ReadAsync(true, "stop", cleanup.Token));
		}

		async Task DeclareAsync(string url)
		{
			var reply = await context.Session.ActionAsync(url, "declare", token, ("-Declare", probe));
			if (!reply.TryGetProperty("declared", out var declared) || !declared.GetBoolean())
			{
				throw new AssertionException("cannot observe launch " + reply);
			}
		}

		async Task<JsonElement> ReadAsync(bool guest, string mode, CancellationToken ct)
		{
			var args = new[] { ("mode", mode), ("key", key), ("id", id) };
			var row = guest ? await context.MemberRecipeAsync(probe, ct, args) : await context.RecipeAsync(probe, ct, args);
			return row is { } value && value.GetProperty("ok").GetBoolean() ? value : throw new AssertionException(mode + " failed " + row);
		}
	}

	private static float Number(JsonElement row, string name) => row.GetProperty(name).GetSingle();

	private static void Require(bool check, string detail, JsonElement state)
	{
		if (!check)
		{
			throw new AssertionException(detail + " " + state);
		}
	}
}
