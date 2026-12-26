using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class EnemyOpeningCase : AcceptanceCase
{
	public override string Name => "enemy-opening";
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		var fixture = new RemoteInventoryFixture(context);
		// Observe the guest outside Unity so querying the log cannot delay its first frame.
		using var launch = JsonDocument.Parse(File.ReadAllText(context.PidsPath ?? throw new AssertionException("requires owned clients")));
		var root = launch.RootElement.GetProperty("guest").GetProperty("root").GetString()!;
		var log = Path.Combine(root, "BepInEx", "logs", "latest.log");
		var mark = AcceptanceLog.Mark(log);
		foreach (var prefab in new[] { "cavetick", "crystalenemy" })
		{
			Task<JsonElement> Send(string key) =>
				fixture.ReadAsync(context.Session.HostUrl, "enemy-opening", token, ("prefab", prefab), ("id", key));

			var first = await Send("new");
			var id = Text(first, "id");
			context.Read("host opening " + prefab, first);
			await Check($"waiting for binding {id} #1 ");
			await Verdict(1);
			var second = await Send(id);
			Require(Text(first, "instance") == Text(second, "instance"), "the host replaced the attacker");
			await Verdict(prefab == "cavetick" ? 3 : 2);
			await Verdict(1);
			context.Note(prefab + " opening and bound actions each reached one local judgment.");

			async Task Verdict(int seq)
			{
				if (prefab == "cavetick")
				{
					await Check($"playing chase {id} #{seq} ");
					await Check($"spider bite {id} #{seq + 1} judged a miss");
				}
				else
				{
					await Check($"crystal lunge {id} #{seq} judged a miss");
				}
			}
		}

		async Task Check(string match)
		{
			var verdict = await AcceptanceLog.WaitAsync(log, mark, match, TimeSpan.FromSeconds(5), token);
			Require(verdict is not null && AcceptanceLog.Count(log, mark, match) == 1, "missing or duplicate action " + match);
		}
	}
}
