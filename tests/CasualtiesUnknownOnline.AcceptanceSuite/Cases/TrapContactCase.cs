using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class TrapContactCase(string prefab, string kind) : AcceptanceCase
{
	public override string Name => prefab == "crystalsmall" ? "electric-crystal-contact" : prefab + "-contact";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Position;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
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
			await ContactAsync(before, peer);
			if (prefab == "cactus")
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
			var action = await ProbeAsync(true, "touch");
			context.Read(prefab + " guest touch", action);
			var result = prefab switch
			{
				"cactus" => await UntilAsync(true, row => Number(row, "pieces") > 0, "leave-on-hit"),
				"jumppad" => await UntilAsync(true, row => Number(row, "cooldown") > 0),
				_ => action,
			};
			context.Read(prefab + " guest after", result);
			var receipt = "EntityEventHandler] [TrapEvent] kind=" + kind + " pos=";
			var received = await AcceptanceLog.WaitAsync(context.HostLogPath, mark, receipt, TimeSpan.FromSeconds(6), token);
			Require(received != null, "missing host receipt", result);
			var remote = prefab == "crystalsmall" ? await ProbeAsync(false, "touch") : await UntilAsync(false, row => prefab == "cactus"
				? Number(row, "health") == Number(observer, "health") - 10 : Number(row, "cooldown") > 0);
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
				case "cactus":
					Require(Number(result, "health") == Number(remote, "health") && Number(result, "pieces") == 1
						&& Math.Abs(skinLoss - 10f) < 0.2f && result.GetProperty("standing").GetBoolean(), "cactus injury", result);
					break;
				case "barbedwirefence":
					Require(Number(result, "cooldown") == 10 && Number(remote, "cooldown") <= 10 && skinLoss > 0 && Number(result, "footHits") == 2
						&& result.GetProperty("hitSprite").GetBoolean() && remote.GetProperty("hitSprite").GetBoolean(), "fence injury or sprite", result);
					break;
				case "jumppad":
					Require(Number(result, "cooldown") <= 15 && Number(remote, "cooldown") <= 15 && Number(result, "velocity") > 0,
						"limb launch", result);
					break;
			}
		}

		async Task<JsonElement> ProbeAsync(bool guest, string mode)
		{
			var args = new[] { ("mode", mode), ("prefab", prefab), ("key", key), ("instance", instance) };
			var row = guest ? await context.MemberRecipeAsync("trap-contact", token, args) : await context.RecipeAsync("trap-contact", token, args);
			return row is { } result && result.GetProperty("ok").GetBoolean() ? result : throw new AssertionException(prefab + " " + mode + " failed " + row);
		}

		async Task<JsonElement> UntilAsync(bool guest, Func<JsonElement, bool> matches, string mode = "read")
		{
			var watch = Stopwatch.StartNew();
			using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
			JsonElement row;
			do
			{
				row = await ProbeAsync(guest, mode);
				if (Number(row, "found") == 1 && matches(row))
				{
					return row;
				}
			} while (watch.Elapsed < TimeSpan.FromSeconds(6) && await timer.WaitForNextTickAsync(token));
			throw new AssertionException($"{prefab} {(guest ? "guest" : "host")} state timeout {row}");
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
