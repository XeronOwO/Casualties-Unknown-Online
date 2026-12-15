using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class CoilContactCase : AcceptanceCase
{
	public override string Name => "coil-contact";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Position;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		var sequence = "";
		var stage = await ReadAsync(true, "stage");
		var instance = stage.GetProperty("instance").GetRawText();
		var ready = await ReadyAsync(true, instance);
		sequence = ready.GetProperty("sequence").GetString()!;
		try
		{
			var observer = await ReadyAsync(false, "0");
			context.Read("coil host ready", observer);
			context.Read("coil guest ready", ready);
			var mark = AcceptanceLog.Mark(context.HostLogPath);
			var local = await ReadAsync(true, "shock");
			context.Read("guest two native contacts", local);
			const string receipt = "[TrapEvent] host applied CoilShocked";
			var applied = await AcceptanceLog.WaitAsync(context.HostLogPath, mark, receipt, TimeSpan.FromSeconds(6), token);
			var remote = await ReadAsync(false, "read");
			context.Read("coil host after", remote);
			var hits = AcceptanceLog.Count(context.HostLogPath, mark, receipt);
			var reports = AcceptanceLog.Count(context.HostLogPath, mark, "EntityEventHandler] [TrapEvent] kind=CoilShocked pos=");
			context.Note($"coil host received {reports}, applied {hits}");
			if (applied == null || Number(local, "skin") <= Number(local, "afterFirst") || Number(local, "afterFirst") != Number(local, "afterSecond")
				|| Number(local, "cooldown") != 30 || local.GetProperty("emitting").GetBoolean()
				|| Math.Abs(Number(observer, "skin") - Number(remote, "skin")) > 0.2f
				|| Number(remote, "cooldown") is <= 0 or > 30 || remote.GetProperty("emitting").GetBoolean() || hits != 1 || reports != 1)
			{
				throw new AssertionException($"coil cooldown or owner effects diverged, host received {reports}, applied {hits} {remote}");
			}
			await Task.WhenAll(ReadAsync(false, "away"), ReadAsync(true, "watch"));
			var rearmed = await Task.WhenAll(RearmAsync(false, remote), RearmAsync(true, local));
			context.Read("offscreen host after native interval", rearmed[0]);
			context.Read("visible guest after native interval", rearmed[1]);
			if (rearmed.Any(r => Number(r, "cooldown") > 0 || !r.GetProperty("emitting").GetBoolean())
				|| rearmed[0].GetProperty("visible").GetBoolean() || !rearmed[1].GetProperty("visible").GetBoolean())
			{
				throw new AssertionException("coil failed to rearm with cameras apart");
			}
		}
		finally
		{
			await Task.WhenAll(ReadAsync(true, "cleanup"), ReadAsync(false, "cleanup"));
		}

		async Task<JsonElement> RearmAsync(bool guest, JsonElement start)
		{
			var deadline = Number(start, "clock") + Number(start, "cooldown");
			using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(650));
			var watch = Stopwatch.StartNew();
			var observed = false;
			do
			{
				var row = await ReadAsync(guest, "read");
				var elapsed = Number(row, "clock") - deadline;
				if (elapsed is > -25 and < -5 && row.GetProperty("visible").GetBoolean() == guest && Number(row, "cooldown") > 0)
				{
					observed = true;
				}
				if (elapsed >= 0.5f && observed)
				{
					return row;
				}
			} while (watch.Elapsed < TimeSpan.FromSeconds(70) && await timer.WaitForNextTickAsync(token));
			throw new AssertionException("missing camera or cooldown interval for " + (guest ? "guest" : "host"));
		}

		async Task<JsonElement> ReadyAsync(bool guest, string id)
		{
			using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
			var watch = Stopwatch.StartNew();
			JsonElement row;
			do
			{
				row = await ReadAsync(guest, "read", id);
				if (Number(row, "found") == 1 && Number(row, "cooldown") <= 0 && row.GetProperty("emitting").GetBoolean())
				{
					return row;
				}
			} while (watch.Elapsed < TimeSpan.FromSeconds(6) && await timer.WaitForNextTickAsync(token));
			throw new AssertionException("coil not ready " + row);
		}

		async Task<JsonElement> ReadAsync(bool guest, string mode, string id = "0")
		{
			var args = new[] { ("mode", mode), ("sequence", sequence), ("instance", id) };
			var row = guest ? await context.MemberRecipeAsync(Name, token, args) : await context.RecipeAsync(Name, token, args);
			return row is { } value && value.GetProperty("ok").GetBoolean() ? value : throw new AssertionException(mode + " failed " + row);
		}
	}

	private static float Number(JsonElement row, string name) => row.GetProperty(name).GetSingle();
}
