using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class ToolSoundsCase : AcceptanceCase
{
	public override string Name => "tool-sounds";
	public override CaseLeftovers Leaves => CaseLeftovers.Hands | CaseLeftovers.Position | CaseLeftovers.Bag;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var run = context.Session;
		var host = run.HostUrl;
		var guest = run.MemberUrl;
		var roles = new[] { host, guest };
		var fixture = new RemoteInventoryFixture(context);
		context.UseMember(await run.SingleMemberIdAsync(token) ?? throw new AssertionException("missing guest"));
		context.Note(await run.BringTheMemberBesideTheHostAsync(Name, token, allowCloseWithoutSight: false, requireMemberSight: true));
		await Task.WhenAll(roles.Select(url => fixture.ReadAsync(url, "empty-hands", token)));
		var kind = "heavydrill";

		await Equip(host, guest);
		await Motor(host, "release");
		await Cooldown(host, guest);
		await Motor(host, "swap");
		await Probe(host, "swap");
		await Motor(host, "drop");
		await Equip(guest, host);
		await Cooldown(guest, host);
		await Motor(guest, "empty");
		await Probe(guest, "drop");

		foreach (var tool in new[] { "minilaserdrill", "plasmacutter", "pickaxe" })
		{
			kind = tool;
			var user = tool == "plasmacutter" ? guest : host;
			var listener = user == guest ? host : guest;
			await Equip(user, listener);
			var match = kind == "pickaxe" ? "BSSwing" : "laser";
			await Task.WhenAll(roles.Select(url => Log(url, "start", match)));
			await Probe(user, "watch");
			await Probe(user, "repeat");
			var hits = await UntilAsync(() => Probe(user, "read"), s => Number(s, "finished") == 1f, kind, token);
			Require(Number(hits, "hits") == 3, kind + " did not run three attacks " + hits);
			await Probe(user, "drop");
			var heard = await UntilAsync(() => Log(listener, "read", match), s => Clips(s) >= 3, kind + " relay", token);
			var logs = await Task.WhenAll(roles.Select(url => Log(url, "stop", match)));
			context.Note($"{tool} host {Clips(logs[0])}, guest {Clips(logs[1])}");
			Require(Clips(heard) == 3 && logs.All(s => Clips(s) == 3), "unexpected repetition");
			await Probe(user, "stop");
		}

		async Task Cooldown(string user, string listener)
		{
			Task<JsonElement> Cost(string peer, string mode) => fixture.ReadAsync(peer, "continuous-cost", token, ("mode", mode));
			await Cost(listener, "listen");
			try
			{
				var result = await Cost(user, "cooldown");
				context.Read(user == host ? "host cooldown" : "guest cooldown", result);
				Require(Number(result, "charge") == Number(result, "final"), "cooldown spent charge");
				Require(Number(result, "frames") == 0 && Number(result, "bytes") == 0, "cooldown sent a redundant state");
			}
			finally
			{
				context.Read("observer", await Cost(listener, "stop"));
			}
		}

		async Task Equip(string user, string listener)
		{
			var command = await fixture.ReadAsync(host, "console-run", token, ("line", $"/summon item {kind} player"));
			Require(Text(command, "error") == "" && Text(command, "accepted") == "True", command.ToString());
			var equipped = await UntilAsync(() => Probe(user, "take"), s => Text(s, "held") == kind, "equip " + kind, token);
			context.Read("equipped " + kind, equipped);
			await UntilAsync(() => Probe(listener, "read"), s => Number(s, "proxies") >= 1f, "visible tool " + kind, token);
		}

		async Task Motor(string user, string end)
		{
			await Task.WhenAll(roles.Select(url => Probe(url, "watch")));
			var idle = await Both(s => Number(s, "frames") >= 12, "idle");
			Require(idle.All(s => Number(s, "voices") == 0), "idle source " + string.Join(" ", idle));
			await Probe(user, end == "empty" ? "hitch" : "press");
			var driving = await Both(s => Number(s, "now") > 0.95f, "motor running");
			Require(Number(driving[user == host ? 0 : 1], "hits") >= 2, "not sustained");
			await Probe(user, end);
			var result = await Both(s => Number(s, "silent") >= 6 && Number(s, "now") == 0f, end);
			context.Read("host " + end, result[0]);
			context.Read("guest " + end, result[1]);
			foreach (var side in result)
			{
				Require(Number(side, "voices") == 1 && Number(side, "starts") == 1
					&& Number(side, "fall") >= 3 && Number(side, "last") < 0.3f, end + " cut or doubled sound " + side);
			}

			if (end == "empty")
			{
				var tool = result[user == host ? 0 : 1];
				Require(Number(tool, "hitch") > 0.26f, "the long frame did not cross the drill cooldown");
				Require(Number(tool, "depletion") == 2 && Number(tool, "charge") == 0, "the last hit did not drain the drill");
				foreach (var peer in roles)
				{
					var row = await UntilAsync(() => fixture.ReadAsync(peer, "final-use", token, ("mode", "read"),
						("item", kind), ("id", Text(tool, "id"))), state => Number(state, "judged") == 0, "empty drill state", token);
					context.Read(peer == host ? "host empty battery" : "guest empty battery", row);
				}
			}

			await Task.WhenAll(roles.Select(url => Probe(url, "stop")));
		}

		Task<JsonElement[]> Both(Func<JsonElement, bool> match, string label) =>
			Task.WhenAll(roles.Select(url => UntilAsync(() => Probe(url, "read"), match, (url == host ? "host " : "guest ") + label, token)));

		Task<JsonElement> Probe(string url, string mode) =>
			fixture.ReadAsync(url, "tool-sounds", token, ("mode", mode), ("kind", kind));

		Task<JsonElement> Log(string url, string mode, string match) =>
			fixture.ReadAsync(url, "sound-log", token, ("mode", mode), ("match", match));

		static int Clips(JsonElement row) => Text(row, "line").Count(c => c == '@');
	}
}
