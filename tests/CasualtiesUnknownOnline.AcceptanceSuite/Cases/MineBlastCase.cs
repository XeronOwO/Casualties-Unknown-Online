using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Each side makes a real physics contact. Only one world simulation may remove the two known creations.</summary>
internal sealed class MineBlastCase : AcceptanceCase
{
	public override string Name => "mine-blast";
	public override CaseLeftovers Leaves => CaseLeftovers.Body;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		await context.WaitForCustodyAsync(token);
		await Task.WhenAll(DeclareAsync(context.Session.HostUrl), DeclareAsync(context.Session.MemberUrl));
		try
		{
			await ExerciseAsync(false, "36");
			await ExerciseAsync(true, "-36");
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(12));
			await Task.WhenAll(ProbeAsync(false, "stop", cleanup.Token), ProbeAsync(true, "stop", cleanup.Token));
		}

		async Task DeclareAsync(string url)
		{
			var reply = await context.Session.ActionAsync(url, "declare", token, ("-Declare", "mine-contact"));
			Require(Flag(reply, "declared"), "cannot install contact observations " + reply);
		}

		async Task<JsonElement> ProbeAsync(bool guest, string mode, CancellationToken ct, string x = "0", string y = "0")
		{
			(string, string)[] args = [("mode", mode), ("x", x), ("y", y)];
			var row = guest ? await context.MemberRecipeAsync("mine-contact", ct, args) : await context.RecipeAsync("mine-contact", ct, args);
			Require(Flag(row, "ok"), $"contact probe {mode} failed (member={guest}) {row}");
			return row!.Value;
		}

		async Task ExerciseAsync(bool guest, string offset)
		{
			var source = guest ? "guest" : "host";
			var site = await ProbeAsync(false, "choose", token, offset);
			var x = site.GetProperty("x").ToString();
			var y = site.GetProperty("y").ToString();
			await Task.WhenAll(ProbeAsync(false, "arm", token, x, y), ProbeAsync(true, "arm", token, x, y));
			await ProbeAsync(false, "stage", token);
			var before = await ReadUntilAsync(source + " press staged", row => Flag(row, "mineLive") && Flag(row, "crateLive")
				&& Key(row, "mineKey").Length > 0 && Key(row, "crateKey").Length > 0);
			Require(Key(before[0], "mineKey") == Key(before[1], "mineKey") && Key(before[0], "crateKey") == Key(before[1], "crateKey"), "creation keys differ");
			Require(before.All(row => Count(row, "committed") == 0 && Count(row, "pressSounds") == 0 && Count(row, "resultSounds") == 0 && !Flag(row, "pressedSprite")), "contact preceded the action");
			Require(before[guest ? 1 : 0].GetProperty("distance").GetSingle() < 50, "contact outside the native camera range");
			var mark = AcceptanceLog.Mark(context.HostLogPath);
			await ProbeAsync(guest, "touch", token);
			var after = await ReadUntilAsync(source + " press settled", row => !Flag(row, "mineLive") && !Flag(row, "crateLive")
				&& Count(row, "resultSounds") > 0 && Count(row, "committed") == 1);
			for (var i = 0; i < after.Length; i++)
			{
				var row = after[i];
				var contact = (i == 1) == guest;
				Require(Count(row, "presses") == (contact ? 1 : 0) && (Count(row, "collisions") > 0) == contact, "contact reported on the wrong side " + row);
				Require(Count(row, "native") == 1 - i && Count(row, "results") == 1 - i && Count(row, "replay") == i, "world effect ownership " + row);
				Require(Flag(row, "pressedSprite") && Count(row, "pressSounds") == 1 && Count(row, "resultSounds") == 1, "presentation mismatch " + row);
			}
			await GroundCensus.CheckPairAsync(context, source + " contact ground", token);
			var receipt = $"[TrapDropFlush] kind=MineExploded pos=({x},{y})";
			var line = await AcceptanceLog.WaitAsync(context.HostLogPath, mark, receipt, TimeSpan.FromSeconds(6), token);
			var count = AcceptanceLog.Count(context.HostLogPath, mark, receipt);
			var error = AcceptanceLog.Find(context.HostLogPath, mark, "TrapDropUnaccounted", "[TrapEvent] kind=MineExploded");
			context.Note($"{source} press, {count} receipts at ({x},{y}), last receipt {line ?? "missing"}");
			Require(count == 1 && error is null, $"{source} press, {count} receipts, unexpected reports {error ?? "none"}");
		}

		async Task<JsonElement[]> ReadUntilAsync(string step, Func<JsonElement, bool> done)
		{
			var watch = Stopwatch.StartNew();
			using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
			JsonElement[] pair;
			do
			{
				pair = await Task.WhenAll(ProbeAsync(false, "read", token), ProbeAsync(true, "read", token));
				if (pair.All(done))
				{
					break;
				}
			} while (watch.Elapsed < TimeSpan.FromSeconds(12) && await timer.WaitForNextTickAsync(token));
			context.Read("host " + step, pair[0]);
			context.Read("guest " + step, pair[1]);
			Require(pair.All(done), $"{step} did not settle {pair[0]} {pair[1]}");
			return pair;
		}
	}

	private static string Key(JsonElement row, string name) => row.GetProperty(name).GetString() ?? "";
	private static int Count(JsonElement row, string name) => row.GetProperty(name).GetInt32();
	private static bool Flag(JsonElement? row, string name) => row is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(name, out var flag) && flag.ValueKind == JsonValueKind.True;
	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
