using System.Diagnostics;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Compare four rates in one local session. These measurements cannot predict a remote player's connection.</summary>
internal sealed class DirectCadenceCase : AcceptanceCase
{
	public override string Name => "direct-cadence";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var driver = context.Session;
		var fixture = new RemoteInventoryFixture(context);
		var host = driver.HostUrl;
		var guest = driver.MemberUrl;
		await context.WaitForCustodyAsync(token);
		context.Note(await driver.BringTheMemberBesideTheHostAsync(Name, token));
		await Task.WhenAll(driver.CloseWindowAsync(host, token), driver.CloseWindowAsync(guest, token));

		try
		{
			var initial = await Sample("read", token);
			var startup = Stopwatch.StartNew();
			using var probes = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
			while (initial.Any(side => Number(side, "effective") < Number(side, "ceiling"))
				&& startup.Elapsed < TimeSpan.FromSeconds(25) && await probes.WaitForNextTickAsync(token))
			{
				initial = await Sample("read", token);
			}

			context.Note($"sender rates after entry, host {Number(initial[0], "effective")} and guest {Number(initial[1], "effective")} Hz");
			await Sample("matrix", token);
			var run = Stopwatch.StartNew();
			using var tick = new PeriodicTimer(TimeSpan.FromSeconds(2));
			var recorded = 0;
			while (await tick.WaitForNextTickAsync(token))
			{
				var pair = await Sample("read", token);
				var completed = pair.Min(s => s.GetProperty("count").GetInt32());
				while (recorded < completed)
				{
					context.Read($"host received {recorded}", pair[0].GetProperty("rows")[recorded]);
					context.Read($"guest received {recorded}", pair[1].GetProperty("rows")[recorded]);
					recorded++;
				}

				if (recorded == 16)
				{
					for (var i = 0; i < pair.Length; i++)
					{
						Require(Text(pair[i], "ceiling") == Text(initial[i], "ceiling"), "the live ceiling did not recover");
						Check(pair[i].GetProperty("rows").EnumerateArray().ToArray(), i == 1);
					}

					return;
				}

				Require(run.Elapsed < TimeSpan.FromSeconds(115), "the timed measurement did not finish");
			}
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(12));
			await Sample("stop", cleanup.Token);
		}

		Task<JsonElement[]> Sample(string mode, CancellationToken ct) => Task.WhenAll(
			fixture.ReadAsync(host, "stream-cadence", ct, ("mode", mode)),
			fixture.ReadAsync(guest, "stream-cadence", ct, ("mode", mode)));
	}

	private static void Check(JsonElement[] rows, bool guest)
	{
		int[] rates = [10, 20, 30, 60];
		for (var i = 0; i < rows.Length; i++)
		{
			var row = rows[i];
			var hz = rates[i % 4];
			Require(Number(row, "hz") == hz && Number(row, "maxRate") <= hz && Number(row, "minRate") > 0,
				"the sender did not respect its configured ceiling " + row);
			Require(Number(row, "statesCount") > 0 && Number(row, "framesCount") > 0 && Number(row, "playerBytes") > 0,
				"missing received state, native frame or encoded length " + row);
			Require(Number(row, "fullFailedCount") + Number(row, "diffFailedCount") == 0,
				"the transport refused a fluid frame");
			if (guest)
			{
				Require(Number(row, "full") + Number(row, "diff") == 0, "guest sent a fluid grid");
			}
		}

		Require(rows[3].GetProperty("statesCount").GetInt32() > rows[0].GetProperty("statesCount").GetInt32(),
			"raising the ceiling did not increase local idle arrivals");
		if (guest)
		{
			Require(rows.Skip(4).Take(4).All(s => Number(s, "x100") > 0 && Number(s, "moved") > 0), "no viewport movement");
			Require(rows.Sum(s => Number(s, "regionBytes")) > 0, "no arriving fluid grid");
		}
		else
		{
			Require(rows.All(s => Number(s, "region") == 0), "host received a guest grid");
			Require(rows.Skip(8).Take(4).Any(s => Number(s, "diffBytes") > 0), "no small fluid delta");
			Require(rows.Skip(12).Any(s => Number(s, "diffBytes") > 0), "no large fluid delta");
			Require(rows.Sum(s => Number(s, "fullBytes")) > 0, "no full-region samples");
			Require(rows[8].GetProperty("writes").GetInt32() > 0 && Number(rows[12], "writes") > Number(rows[8], "writes"),
				"the scene did not admit two burst sizes");
		}
	}
}
