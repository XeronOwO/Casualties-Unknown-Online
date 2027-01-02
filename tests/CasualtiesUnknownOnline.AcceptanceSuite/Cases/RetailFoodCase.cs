using System.Collections.Concurrent;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class RetailFoodCase : AcceptanceCase
{
	public override string Name => "retail-food";
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Body | CaseLeftovers.Position | CaseLeftovers.Rules;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var host = context.Session.HostUrl;
		var guest = context.Session.MemberUrl;
		var id = "0";
		var armed = new ConcurrentBag<string>();
		await using var fixture = new RemoteInventoryFixture(context);
		await fixture.PrepareAsync(Name, token);
		await context.WaitForCustodyAsync(token);
		try
		{
			await Task.WhenAll(ArmAsync(host), ArmAsync(guest));
			await Task.WhenAll(fixture.ClearAsync(host, token), fixture.ClearAsync(guest, token));
			var bottle = await StageAsync(guest, "mix");
			await CheckAsync("full", 0, 150f, 0);
			await FeedAsync(guest, bottle);
			await CheckAsync("first drink", 1, 50f, 0);
			await FeedAsync(guest, bottle);
			await CheckAsync("last drink", 2, 0, 0);
			await fixture.GestureAsync(guest, "close", token);
			var meat = await StageAsync(host, "meat");
			await CheckAsync("before meal", 2, -1, 0);
			await FeedAsync(host, meat);
			await CheckAsync("after meal", 2, -1, 1);
			await fixture.GestureAsync(host, "close", token);
			var fruit = await StageAsync(host, "fruit");
			await FruitAsync("stonefruitclosed");
			await FeedAsync(host, fruit);
			await FruitAsync("stonefruitopen");
			await fixture.GestureAsync(host, "close", token);
			await fixture.ClearAsync(host, token);
			var can = await StageAsync(host, "can");
			await CanAsync(false);
			await FeedAsync(host, can);
			await CanAsync(true);

			async Task CanAsync(bool eaten)
			{
				var phase = eaten ? "after can" : "before can";
				var rows = await Task.WhenAll(ReadCanAsync(host), ReadCanAsync(guest));
				context.Read("host " + phase, rows[0]);
				context.Read("guest " + phase, rows[1]);

				Task<JsonElement> ReadCanAsync(string url) => UntilAsync(() => ProbeAsync(url, "read", token), r =>
				{
					var hostSide = url == host;
					var consumed = eaten && !hostSide;
					return Text(r, "kind") == "Carried" && Text(r, "owner") == fixture.HostId
						&& Text(r, "type") == "nondescriptcan" && r.GetProperty("held").GetBoolean() == hostSide
						&& Near("fill", eaten ? 0.799f : 1f)
						&& Near("heated", hostSide || consumed ? 2 : 0) && Near("cooled", hostSide ? 2 : consumed ? 1 : 0)
						&& Near("hot", hostSide ? 7.5f : consumed ? (25.25f + 138.125f) * 0.25f : 0f)
						&& Near("cold", hostSide ? 18f : consumed ? 70f * 0.15f : 0f);

					bool Near(string key, float value) => Math.Abs(Number(r, key) - value) < 0.01f;
				}, (url == host ? "host " : "guest ") + phase, token);
			}

			async Task FruitAsync(string kind)
			{
				var rows = await Task.WhenAll(ReadFruitAsync(host), ReadFruitAsync(guest));
				context.Read("host " + kind, rows[0]);
				context.Read("guest " + kind, rows[1]);
				Task<JsonElement> ReadFruitAsync(string url) => UntilAsync(() => ProbeAsync(url, "read", token), r =>
					Text(r, "kind") == "Carried" && Text(r, "owner") == fixture.HostId && Text(r, "type") == kind
					&& Number(r, "fill") > 0.9f && (url == host
						? Text(r, "localType") == kind && Text(r, "slot") == Text(fruit, "slot")
						: !r.GetProperty("held").GetBoolean() && !r.GetProperty("disfigured").GetBoolean()
							&& (kind == "stonefruitopen" || Number(r, "stamina") > 30f) && Number(r, "meals") == 1), kind, token);
			}
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
			await Task.WhenAll(armed.Select(url => ProbeAsync(url, "stop", cleanup.Token)));
		}

		async Task ArmAsync(string url)
		{
			var reply = await context.Session.ActionAsync(url, "declare", token, ("-Declare", Name));
			Require(reply.TryGetProperty("declared", out var flag) && flag.GetBoolean(), "food observations failed " + reply);
			armed.Add(url);
			await ProbeAsync(url, "arm", token);
		}

		Task<JsonElement> ProbeAsync(string url, string mode, CancellationToken ct) => fixture.ReadAsync(url, Name, ct, ("mode", mode), ("id", id));

		async Task<JsonElement> StageAsync(string url, string mode)
		{
			var item = await ProbeAsync(url, mode, token);
			id = Text(item, "id");
			await fixture.ReadAsync(url, "virtual-input", token, ("mode", "move"), ("x", Text(item, "x")), ("y", Text(item, "y")), ("button", "0"));
			await fixture.GestureAsync(url, "open", token);
			return item;
		}

		async Task FeedAsync(string url, JsonElement item)
		{
			var release = await fixture.GestureAsync(url, "release", token, "local" + Text(item, "slot"), "-2");
			context.Read("release " + id, release);
			Require(Text(release, "castKind") == "center" && Text(release, "calls") == "none", "missed radial center " + release);
		}

		async Task CheckAsync(string step, int drinks, float volume, int meals)
		{
			var rows = await Task.WhenAll(ReadAsync(host), ReadAsync(guest));
			context.Read("host " + step, rows[0]);
			context.Read("guest " + step, rows[1]);
			Task<JsonElement> ReadAsync(string url) => UntilAsync(() => ProbeAsync(url, "read", token), r =>
			{
				var bottle = volume >= 0;
				var owner = bottle ? guest : host;
				var held = url == owner && meals == 0;
				var fraction = url != host || drinks == 0 ? 0f : drinks == 1 ? 1f : 1.5f;
				return Text(r, "kind") == (meals == 1 ? "Terminal" : "Carried")
					&& (meals == 1 || Text(r, "owner") == (bottle ? fixture.GuestId : fixture.HostId))
					&& r.GetProperty("held").GetBoolean() == held && (!held || Near("live", volume))
					&& (!bottle || (Near("a", volume * 0.2f) && Near("b", volume * 0.8f)))
					&& Near("hot", 5 * fraction) && Near("cold", 12 * fraction)
					&& Near("heated", url == host ? drinks : 0) && Near("cooled", url == host ? drinks : 0)
					&& Near("meals", url == guest ? meals : 0);

				bool Near(string key, float value) => Math.Abs(Number(r, key) - value) < 0.01f;
			}, (url == host ? "host " : "guest ") + step, token);
		}
	}
}
