using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Shift-drag two direct children onto a teammate's empty, nearly full and full duffel.</summary>
internal sealed class RemoteContainerTransferCase : AcceptanceCase
{
	public override string Name => "remote-container-transfer";
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Position | CaseLeftovers.Rules;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var token = cancellationToken;
		var host = context.Session.HostUrl;
		var guest = context.Session.MemberUrl;
		await using var fixture = new RemoteInventoryFixture(context);
		await fixture.PrepareAsync(Name, token);
		var transfer = new ContainerTransfer(context, fixture, token);
		foreach (var viewer in new[] { guest, host })
		{
			var owner = viewer == host ? guest : host;
			await transfer.TransferAsync(viewer, owner, 0, 2);
			await transfer.TransferAsync(viewer, owner, 4, 1);
		}
	}
}

internal sealed class ContainerTransfer(CaseContext context, RemoteInventoryFixture fixture, CancellationToken token)
{
	internal async Task TransferAsync(string viewer, string owner, int filled, int moved, ContainerObserver? observer = null)
	{
		var host = context.Session.HostUrl;
		var role = viewer == host ? "host" : "guest";
		var from = viewer == host ? fixture.HostId : fixture.GuestId;
		var to = owner == host ? fixture.HostId : owner == context.Session.MemberUrl ? fixture.GuestId
			: Text(await context.Session.ActionAsync(owner, "state", token), "steamId");
		await Task.WhenAll(fixture.ClearAsync(viewer, token), fixture.ClearAsync(owner, token));
		var pair = await Task.WhenAll(BagAsync(viewer, "fill", 2), BagAsync(owner, "fill", filled));
		var source = Text(pair[0], "id");
		var target = Text(pair[1], "id");
		var children = Ids(pair[0], "children");
		var initial = Ids(pair[1], "children");
		string[] ids = [source, target, .. children, .. initial];
		Require(children.Length == 2 && initial.Length == filled && ids.Distinct().Count() == ids.Length, "invalid bag setup");
		await fixture.ReadAsync(viewer, "virtual-input", token, ("mode", "move"), ("x", Text(pair[0], "x")), ("y", Text(pair[0], "y")), ("button", "0"));
		await fixture.GestureAsync(viewer, "open", token, owner: to);
		try
		{
			if (observer != null)
			{
				await observer.OpenAsync(to, target, token);
			}
			await VerifyAsync("ready", 0);
			if (observer != null)
			{
				await observer.BeforeReleaseAsync(token);
			}
			await BindAsync(true, token);
			await ReleaseAsync(moved == 2 ? "all" : "partial", false);
			if (moved == 1)
			{
				await ReleaseAsync("full", true);
			}
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
			try
			{
				await BindAsync(false, cleanup.Token);
			}
			finally
			{
				await fixture.GestureAsync(viewer, "close", cleanup.Token);
				if (observer != null)
				{
					await observer.CloseAsync(cleanup.Token);
				}
			}
		}

		async Task BindAsync(bool down, CancellationToken ct)
		{
			var key = await fixture.ReadAsync(viewer, "stage-bind", ct, ("bind", "expanddesc"), ("action", down ? "down" : "up"));
			Require(StagedKey.Matches(key, down), "modifier did not settle " + key);
		}

		async Task ReleaseAsync(string step, bool full)
		{
			await Task.WhenAll(SoundAsync(viewer, "start"), SoundAsync(owner, "start"));
			var result = await fixture.ReleaseAsync(viewer, "local" + Text(pair[0], "slot"), target, to, role + " " + step, token);
			var offered = result.GetProperty("children").EnumerateArray().ToArray();
			Require(offered.Length == (full ? 1 : 2) && offered.All(child => child.GetProperty("canHold").GetBoolean() != full),
				"visible bag capacity did not match " + step + " " + result);
			await VerifyAsync(step, moved);
			var clips = await Task.WhenAll(SoundAsync(viewer, "read"), SoundAsync(owner, "read"));
			context.Read(role + " " + step + " operator sound", clips[0]);
			context.Read(role + " " + step + " receiver sound", clips[1]);
			Require(Text(clips[1], "line").Count(c => c == '@') == (full ? 0 : 1) && !Text(clips[0], "line").Contains('@'),
				"incorrect backpack sound count on " + step);
		}

		async Task VerifyAsync(string step, int count)
		{
			var readings = await Task.WhenAll(CheckAsync(viewer, from), CheckAsync(owner, to));
			context.Read(role + " " + step + " operator", readings[0]);
			context.Read(role + " " + step + " receiver", readings[1]);
			if (observer != null)
			{
				if (step != "ready")
				{
					await observer.AfterReleaseAsync(to, target, token);
				}
				context.Read(role + " " + step + " observer", await CheckAsync(observer.Url, observer.Id));
				await observer.CheckAsync(role + " " + step, from, to, source, target, children[count..], [.. initial, .. children.Take(count)], token);
			}

			Task<JsonElement> CheckAsync(string url, string peer) => UntilAsync(() => BagAsync(url, "read", 0, string.Join(',', ids)), state =>
			{
				var rows = state.GetProperty("rows").EnumerateArray().ToDictionary(row => Text(row, "id"));
				return rows.Count == ids.Length && Bag(pair[0], from, children[count..]) && Bag(pair[1], to, [.. initial, .. children.Take(count)]);

				bool Bag(JsonElement original, string player, string[] expected)
				{
					var id = Text(original, "id");
					var bag = rows[id];
					return Matches(bag, "Carried") && (peer != player || Text(bag, "at") == Text(original, "slot") && Ids(bag, "contents").SequenceEqual(expected))
						&& expected.All(key => Matches(rows[key], "Contained") && Text(rows[key], "parent") == id);

					bool Matches(JsonElement row, string place) => Text(row, "owner") == player && Text(row, "place") == place
						&& row.GetProperty("local").GetBoolean() == (peer == player);
				}
			}, role + " " + step + " " + (url == viewer ? "operator" : url == owner ? "receiver" : "observer"), token);
		}

		Task<JsonElement> SoundAsync(string url, string mode) => fixture.ReadAsync(url, "sound-log", token, ("mode", mode), ("match", "backpack"));
		Task<JsonElement> BagAsync(string url, string mode, int count, string ids = "") => fixture.ReadAsync(url, "remote-bag", token,
			("mode", mode), ("count", count.ToString(CultureInfo.InvariantCulture)), ("ids", ids));
	}

	private static string[] Ids(JsonElement row, string field) => [.. row.GetProperty(field).EnumerateArray().Select(child => child.GetString()!)];
}
