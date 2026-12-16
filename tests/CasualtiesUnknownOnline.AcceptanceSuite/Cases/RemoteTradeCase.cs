using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Trade while looking at a teammate's docked inventory, in both directions.</summary>
internal sealed class RemoteTradeCase : AcceptanceCase
{
	public override Task PrepareWorldAsync(CaseContext context, CancellationToken cancellationToken) =>
		LayerStaging.EnsureTraderAsync(context, cancellationToken);

	public override string Name => "remote-trade";
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Position | CaseLeftovers.Rules;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var token = cancellationToken;
		var host = context.Session.HostUrl;
		var guest = context.Session.MemberUrl;
		await using var fixture = new RemoteInventoryFixture(context);
		var hostPlaced = await fixture.ReadAsync(host, "trader-use", token, ("mode", "place"));
		Require(Yes(hostPlaced, "ok") && Number(hostPlaced, "distance") < 6, "host could not reach a native trader: " + hostPlaced);
		var guestMode = Yes(hostPlaced, "moved") ? "place-alt" : "place";
		var guestPlaced = await fixture.ReadAsync(guest, "trader-use", token, ("mode", guestMode));
		Require(Yes(guestPlaced, "ok") && Number(guestPlaced, "distance") < 6, "guest could not reach a native trader: " + guestPlaced);
		await fixture.PrepareAsync(Name, token);
		var worn = new Dictionary<string, string>();
		foreach (var url in new[] { host, guest })
		{
			await ResetAsync(url, token);
			await fixture.ClearAsync(url, token);
			worn[url] = await ProvideAsync(url, "earmuffs");
			var equipped = await fixture.ReadAsync(url, Name, token, ("target", "wear"));
			Require(Text(equipped, "item") == worn[url], "earmuffs did not keep their identity");
		}
		foreach (var viewer in new[] { host, guest })
		{
			try
			{
				await CheckAsync(viewer, viewer == host ? guest : host);
			}
			finally
			{
				using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
				await fixture.GestureAsync(viewer, "close", cleanup.Token);
				await ResetAsync(viewer, cleanup.Token);
			}
		}

		Task<JsonElement> ResetAsync(string url, CancellationToken ct) => fixture.ReadAsync(url, "trader-backpack", ct, ("mode", "reset"), ("bag", "0"));
		async Task<string> ProvideAsync(string url, string type)
		{
			var item = await fixture.ReadAsync(url, "item-provide", token, ("mode", "create"), ("type", type));
			Require(Text(item, "onBody") == "True" && Text(item, "instanceId") is not ("" or "0"), "missing " + type + " " + item);
			return Text(item, "instanceId");
		}

		async Task CheckAsync(string viewer, string owner)
		{
			var role = viewer == host ? "host " : "guest ";
			var ownerId = owner == host ? fixture.HostId : fixture.GuestId;
			var viewerId = viewer == host ? fixture.HostId : fixture.GuestId;
			await Task.WhenAll(fixture.ClearAsync(host, token), fixture.ClearAsync(guest, token));
			var bag = await fixture.ReadAsync(owner, "remote-bag", token, ("mode", "fill"), ("count", "1"), ("ids", ""));
			var parent = Text(bag, "id");
			var child = bag.GetProperty("children")[0].GetString()!;
			var local = await ProvideAsync(viewer, "bandage");
			var other = await ProvideAsync(owner, "bandage");
			var opened = await fixture.ReadAsync(viewer, "trader-use", token, ("mode", "open"));
			Require(Yes(opened, "menuOpen"), role + "could not trade " + opened);
			var start = await WaitAsync("local wearables", s => Focus(s, "0", worn[viewer]));
			var credit = Number(start, "credit");
			await CheckItemsAsync("before");
			await fixture.ReadAsync(viewer, "sound-log", token, ("mode", "start"), ("match", ""));
			var denials = 0;
			foreach (var target in new[] { "empty", worn[owner], child })
			{
				await AimAsync(local);
				await HoldAsync("iteminteract", async () =>
				{
					await WaitAsync("local press", s => Text(s, "drag") == local);
					await OpenAsync();
					if (target == child)
					{
						await fixture.ReadAsync(viewer, "remote-view-items", token, ("mode", "open"), ("target", ownerId), ("container", parent), ("item", "0"));
					}
					await AimAsync(target, s => Text(s, "cue") == "Unavailable" && Text(s, "recipient") == ownerId && Text(s, "drag") == local);
				});
				denials++;
				var result = await WaitAsync("blocked release " + target, s => Text(s, "drag") == "0" && Number(s, "denials") == denials);
				context.Read(role + "blocked release " + target, result);
				Require(Number(result, "credit") == credit, "blocked release sold the item");
				await CheckItemsAsync(target);
				await fixture.GestureAsync(viewer, "close", token);
				await WaitAsync("return to local ring", s => Focus(s, "0", worn[viewer]) && !Yes(s, "panel"));
			}

			await OpenAsync();
			var original = await AimAsync(parent);
			var owned = await fixture.ReadAsync(owner, Name, token, ("target", "owned:" + parent));
			await HoldAsync("favourite", async () =>
			{
				var marked = await AimAsync(parent, s => Yes(s, "favourite") != Yes(original, "favourite"));
				Require(Number(marked, "swatch") == Number(original, "swatch"), "local mark recoloured a teammate's bag");
				context.Read(role + "local favourite", marked);
			});
			await HoldAsync("iteminteract", () => WaitAsync("bag press", s => Text(s, "drag") == parent));
			var panel = await AimAsync(child, s => Text(s, "bag") == parent && Yes(s, "panel") && Text(s, "drag") == "0");
			context.Read(role + "clicked docked bag", panel);
			await fixture.RuleAsync("deny", token);
			var closed = await WaitAsync("access revoked", s => Focus(s, "0", worn[viewer]) && !Yes(s, "panel") && Text(s, "bag") == "0");
			context.Read(role + "local ring after revocation", closed);
			var after = await fixture.ReadAsync(owner, Name, token, ("target", "owned:" + parent));
			Require(Yes(after, "favourite") == Yes(owned, "favourite") && Number(after, "swatch") == Number(owned, "swatch"),
				"local favourite changed the owner's bag " + after);
			await fixture.RuleAsync("allow", token);
			await OpenAsync();
			await SellAsync(other);
			await fixture.GestureAsync(viewer, "close", token);
			await WaitAsync("local trade", s => Focus(s, "0", worn[viewer]));
			await SellAsync(local);

			async Task OpenAsync()
			{
				await fixture.GestureAsync(viewer, "open", token);
				await WaitAsync("teammate wearables", s => Focus(s, ownerId, worn[owner]));
			}

			async Task SellAsync(string id)
			{
				var offer = await AimAsync(id);
				Require(Number(offer, "value") > 0, "valueless trade fixture");
				await HoldAsync("iteminteract", async () =>
				{
					await WaitAsync("sale press", s => Text(s, "drag") == id);
					await AimAsync("trader", s => Text(s, "cue") == "" && Text(s, "drag") == id);
				});
				credit += Number(offer, "value");
				var result = await WaitAsync("trader accepted " + id, s => Number(s, "credit") == credit && Text(s, "drag") == "0");
				Require(Number(result, "denials") == denials, "trade produced a denial");
				context.Read(role + "sale " + id, result);
				await UntilAsync(() => fixture.ReadAsync(owner, "trade-drive", token, ("mode", "list"), ("index", "0"), ("type", "")),
					s => Number(s, "totalValueGiven") == credit, "shared credit", token);
			}

			async Task CheckItemsAsync(string step)
			{
				var keys = string.Join(',', local, other, parent, child);
				await Task.WhenAll(CheckSide(viewer), CheckSide(owner));

				Task<JsonElement> CheckSide(string url) => UntilAsync(() => fixture.ReadAsync(url, "remote-bag", token,
					("mode", "read"), ("count", "0"), ("ids", keys)), s =>
				{
					var rows = s.GetProperty("rows").EnumerateArray().ToDictionary(r => Text(r, "id"));
					return rows.Count == 4 && Matches(local, viewerId) && Matches(other, ownerId) && Matches(parent, ownerId)
						&& Text(rows[child], "parent") == parent && Text(rows[child], "place") == "Contained";

					bool Matches(string id, string actor) => Text(rows[id], "owner") == actor && Text(rows[id], "place") == "Carried"
						&& Yes(rows[id], "local") == (url == viewer ? actor == viewerId : actor == ownerId);
				}, role + step + " custody", token);
			}

			async Task HoldAsync(string bind, Func<Task> whileDown)
			{
				try
				{
					await fixture.ReadAsync(viewer, "stage-bind", token, ("bind", bind), ("action", "down"));
					await whileDown();
				}
				finally
				{
					using var up = new CancellationTokenSource(TimeSpan.FromSeconds(5));
					await fixture.ReadAsync(viewer, "stage-bind", up.Token, ("bind", bind), ("action", "up"));
				}
			}

			Task<JsonElement> AimAsync(string target, Func<JsonElement, bool>? match = null) => UntilAsync(async () =>
			{
				var row = await ProbeAsync(target);
				if (!Yes(row, "hit") && Number(row, "x") > 0)
				{
					await fixture.ReadAsync(viewer, "virtual-input", token, ("mode", "move"), ("x", Text(row, "x")), ("y", Text(row, "y")), ("button", "0"));
				}
				return row;
			}, s => Yes(s, "trade") && Yes(s, "hit") && (match == null || match(s)), role + "aim " + target, token);

			Task<JsonElement> WaitAsync(string step, Func<JsonElement, bool> match) => UntilAsync(() => ProbeAsync("read"),
				s => Yes(s, "trade") && match(s), role + step, token);
			Task<JsonElement> ProbeAsync(string target) => fixture.ReadAsync(viewer, Name, token, ("target", target));
		}
	}

	private static bool Yes(JsonElement row, string field) => row.GetProperty(field).GetBoolean();
	private static bool Focus(JsonElement row, string id, string wearable) => Text(row, "focus") == id &&
		row.GetProperty("worn").EnumerateArray().Any(entry => entry.GetString() == wearable);
}
