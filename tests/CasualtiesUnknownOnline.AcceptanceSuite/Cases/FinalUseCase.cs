using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class FinalUseCase : AcceptanceCase
{
	public override string Name => "final-use";
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		var fixture = new RemoteInventoryFixture(context);
		var host = context.Session.HostUrl;
		var guest = context.Session.MemberUrl;
		using var launch = JsonDocument.Parse(File.ReadAllText(context.PidsPath ?? throw new AssertionException("requires owned clients")));
		var root = launch.RootElement.GetProperty("guest").GetProperty("root").GetString()!;
		var log = Path.Combine(root, "BepInEx", "logs", "latest.log");
		var start = AcceptanceLog.Mark(context.HostDatedLogPath);
		var memberStart = AcceptanceLog.Mark(log);
		await Consume("geofruit", guest, host, 3.5f);
		await Consume("geofruit", host, guest, 3.5f);
		await Consume("geofruit", guest, null, 7f, rapid: true);
		await Consume("animalflesh", guest, null, 7.5f);
		await Consume("experimentflesh", host, null, 12.5f);
		CheckLog(context.HostDatedLogPath, start);
		CheckLog(log, memberStart);

		static void CheckLog(string path, long offset)
		{
			Require(AcceptanceLog.Find(path, offset, "not found locally", "cannot be destroyed again") is null,
				"late correction or duplicate destruction after final bite");
		}

		async Task Consume(string kind, string first, string? second, float expected, bool rapid = false)
		{
			var id = "0";
			Task<JsonElement> Probe(string peer, string mode) => fixture.ReadAsync(peer, "final-use", token,
				("mode", mode), ("item", kind), ("id", id));
			id = Text(await Probe(host, "place"), "local");
			id = Text(await UntilAsync(() => Probe(host, "bind"), row => Text(row, "id") != "0", "registration", token), "id");
			await CheckPair("whole", row => Number(row, "native") > 0.95f);
			await Bite(first, rapid ? "twice" : "bite");
			if (second != null)
			{
				await CheckPair("half", row => Number(row, "native") is > 0.45f and <= 0.5f);
				await Bite(second, "bite");
			}

			await CheckPair("spent", row => Number(row, "copies") == 0);

			async Task Bite(string peer, string mode)
			{
				var result = await Probe(peer, mode);
				context.Read((peer == host ? "host " : "member ") + mode + " " + kind, result);
				Require(Math.Abs(Number(result, "gained") - expected) < 0.01f, "native hunger gain " + kind);
			}

			async Task CheckPair(string phase, Func<JsonElement, bool> match)
			{
				foreach (var peer in new[] { host, guest })
				{
					var result = await UntilAsync(() => Probe(peer, "read"), row =>
						Text(row, "location") == (phase == "spent" ? "Terminal" : "World") && match(row), phase + " " + kind, token);
					context.Read((peer == host ? "host " : "member ") + phase + " " + kind, result);
				}
			}
		}
	}
}
