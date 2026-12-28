using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class LocationPingCase : AcceptanceCase
{
	public override string Name => "location-pings";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		var host = session.HostUrl;
		var guest = session.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		await context.WaitForCustodyAsync(token);
		await Task.WhenAll(session.CloseWindowAsync(host, token), session.CloseWindowAsync(guest, token));
		var site = await fixture.ReadAsync(guest, "world-commands", token, ("mode", "stage"), ("x", "0"), ("y", "0"));
		var x = site.GetProperty("x").GetInt32();
		var y = site.GetProperty("y").GetInt32();
		var clients = new[] { host, guest };
		// An empty cell in a clamped camera can still be in darkness above or below
		// both players. Stand next to the prop so native visibility and names matter.
		await Command($"/fill {x - 1} {y} {x + 7} {y + 5} casualties_unknown:air");
		await Command($"/fill {x - 1} {y} {x + 7} {y} casualties_unknown:wood");
		await Command($"/tp @a {x + 4} {y + 2}");
		await Command(FormattableString.Invariant($"/summon item casualties_unknown:bandage {x + 1.5f},{y + 1.5f} {{Condition:0.5f}}"));
		await Command(FormattableString.Invariant($"/spawn casualties_unknown:spikestabber {x + 0.5f},{y + 1.5f}"));
		foreach (var url in clients)
		{
			await UntilAsync(() => fixture.ReadAsync(url, "spawn-entities", token,
				("mode", "read"), ("x", Invariant(x)), ("y", Invariant(y)), ("tracked", "")),
				row => Number(row, "spikeCount") == 1 && row.GetProperty("items").GetArrayLength() > 0, "spike and bandage", token);
		}

		try
		{
			await Pointer("move");
			foreach (var url in clients)
			{
				await UntilAsync(() => Mark(url, "read", 0.5f),
					row => Number(row, "viewerDistance") < 5, "standing beside the marked object", token);
			}
			await Exercise("single", "Circle", 2.22f);
			await Exercise("retarget", "Exclamation", 0.5f);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(8));
			await Pointer("uninstall", cleanup.Token);
		}

		async Task Exercise(string mode, string kind, float offset)
		{
			await Mark(host, mode, offset);
			await Task.WhenAll(clients.Select(async url =>
			{
				var role = url == host ? "host" : "guest";
				var label = role + " " + kind;
				var seen = await UntilAsync(() => Mark(url, "read", offset),
					row => Text(row, "kind") == kind && Number(row, "count") == 1 && row.GetProperty("visible").GetBoolean()
						&& Number(row, "distance") < 0.15f, label, token);
				var picture = await Mark(url, "capture", offset);
				context.Read(label, picture);
				Require(picture.GetProperty("visible").GetBoolean() && Number(picture, "coveringNames") == 0,
					label + " obscured by a name or missing");
				var peak = Number(seen, "tint");
				var faded = await UntilAsync(() => Mark(url, "read", offset),
					row => Number(row, "tint") > 0 && Number(row, "tint") < peak * 0.9f, label + " fade", token);
				context.Read(label + " fade", faded);
				await UntilAsync(() => Mark(url, "read", offset), row => Number(row, "count") == 0, label + " expiry", token);
			}));
		}

		Task<JsonElement> Pointer(string action, CancellationToken? cleanup = null) =>
			fixture.ReadAsync(host, "virtual-input", cleanup ?? token, ("mode", action), ("x", "920"), ("y", "500"), ("button", "0"));

		Task<JsonElement> Mark(string url, string mode, float offset) =>
			fixture.ReadAsync(url, "marker-gesture", token, ("mode", mode), ("x", Invariant(x + offset)),
				("y", Invariant(y + 1.5f)), ("item", "world"));

		async Task Command(string command)
		{
			var reply = await fixture.ReadAsync(host, "console-run", token, ("line", command));
			Require(Text(reply, "error").Length == 0, command + " failed " + reply);
		}

		static string Invariant(float number) => number.ToString("R", CultureInfo.InvariantCulture);
	}
}
