using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Pour within a teammate's bag and across bodies while the owner holds the opposite modifier.</summary>
internal sealed class RemoteLiquidCase : AcceptanceCase
{
	public override string Name => "remote-liquid";
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Position | CaseLeftovers.Rules;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var host = context.Session.HostUrl;
		var guest = context.Session.MemberUrl;
		var hostId = Text(await context.Session.ActionAsync(host, "state", cancellationToken).ConfigureAwait(false), "steamId");
		var guestId = await context.Session.SingleMemberIdAsync(cancellationToken).ConfigureAwait(false) ?? throw new AssertionException("missing guest");
		context.UseMember(guestId);
		var soundErrors = new List<string>();
		context.Note(await context.Session.BringTheMemberBesideTheHostAsync(Name, cancellationToken,
			allowCloseWithoutSight: false, requireMemberSight: true).ConfigureAwait(false));
		var original = Text(await ReadAsync(host, "host-rules-read", cancellationToken).ConfigureAwait(false), "remoteBackpackAccess");
		Require(original is "allow" or "deny" or "unconscious_or_dead", "cannot read the backpack rule");
		try
		{
			await RuleAsync("allow", cancellationToken).ConfigureAwait(false);
			await PourAsync(host, guest, guestId, guestId, "host in guest bag").ConfigureAwait(false);
			await PourAsync(guest, host, hostId, hostId, "guest in host bag").ConfigureAwait(false);
			await PourAsync(host, guest, hostId, guestId, "host").ConfigureAwait(false);
			await PourAsync(guest, host, guestId, hostId, "guest").ConfigureAwait(false);
			Require(soundErrors.Count == 0, string.Join(", ", soundErrors));
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
			try
			{
				await Task.WhenAll(CloseAsync(host), CloseAsync(guest)).ConfigureAwait(false);
			}
			finally
			{
				await RuleAsync(original, cleanup.Token).ConfigureAwait(false);
			}

			async Task CloseAsync(string url)
			{
				await SoundAsync(url, "stop", cleanup.Token).ConfigureAwait(false);
				await GestureAsync(url, "close", cleanup.Token).ConfigureAwait(false);
				await ReadAsync(url, "virtual-input", cleanup.Token, ("mode", "uninstall"), ("x", "0"), ("y", "0"), ("button", "0")).ConfigureAwait(false);
			}
		}

		async Task PourAsync(string viewer, string owner, string fromId, string toId, string role)
		{
			var token = cancellationToken;
			var sameBag = fromId == toId;
			var bag = "0";
			var source = "0";
			var target = "0";
			await Task.WhenAll(ClearAsync(viewer), ClearAsync(owner)).ConfigureAwait(false);
			var pair = sameBag ? await FillBagAsync().ConfigureAwait(false)
				: await Task.WhenAll(BottleAsync(viewer, "source"), BottleAsync(owner, "target")).ConfigureAwait(false);
			source = Text(pair[0], "id");
			target = Text(pair[1], "id");
			var capacity = Number(pair[0], "capacity");
			Require(source != target && capacity > 0 && capacity == Number(pair[1], "capacity"), "invalid bottle pair");
			var slot = sameBag ? source : "local" + Text(pair[0], "slot");
			await ReadAsync(viewer, "virtual-input", token, ("mode", "move"), ("x", Text(pair[0], "x")), ("y", Text(pair[0], "y")), ("button", "0")).ConfigureAwait(false);
			await Task.WhenAll(KeyAsync(viewer, "expanddesc", false), KeyAsync(owner, "expanddesc", true)).ConfigureAwait(false);
			if (!sameBag)
			{
				await CheckAsync("before", 0).ConfigureAwait(false);
			}
			await ResetSoundsAsync().ConfigureAwait(false);
			await OpenAsync().ConfigureAwait(false);
			await ReleaseAsync("cancel").ConfigureAwait(false);
			await CheckAsync("picker", 0, 0.5f).ConfigureAwait(false);
			await KeyAsync(viewer, "iteminteract", true).ConfigureAwait(false);
			await CheckAsync("cancelled", 0).ConfigureAwait(false);
			await KeyAsync(viewer, "iteminteract", false).ConfigureAwait(false);
			await ReleaseAsync("revoke").ConfigureAwait(false);
			await BottleAsync(viewer, "half").ConfigureAwait(false);
			await CheckAsync("waiting for permission change", 0, 0.25f).ConfigureAwait(false);
			await RuleAsync("deny", token).ConfigureAwait(false);
			await CheckAsync("revoked", 0).ConfigureAwait(false);
			await UntilAsync(() => GestureAsync(viewer, "list", token), s => !s.GetProperty("viewOpen").GetBoolean(), "backpack stayed open", token).ConfigureAwait(false);
			await CheckSoundsAsync("cancelled and revoked", 0).ConfigureAwait(false);
			await RuleAsync("allow", token).ConfigureAwait(false);
			await OpenAsync().ConfigureAwait(false);
			await ReleaseAsync("manual").ConfigureAwait(false);
			await BottleAsync(viewer, "half").ConfigureAwait(false);
			await CheckAsync("half selected", 0, 0.25f).ConfigureAwait(false);
			await BottleAsync(viewer, "finish").ConfigureAwait(false);
			await CheckAsync("manual", 0.25f).ConfigureAwait(false);
			await Task.WhenAll(KeyAsync(viewer, "expanddesc", true), KeyAsync(owner, "expanddesc", false)).ConfigureAwait(false);
			await ReleaseAsync("quick").ConfigureAwait(false);
			await CheckAsync("full", 0.5f).ConfigureAwait(false);
			await KeyAsync(viewer, "expanddesc", false).ConfigureAwait(false);
			await GestureAsync(viewer, "close", token).ConfigureAwait(false);
			await CheckSoundsAsync("manual and quick", 2).ConfigureAwait(false);
			if (viewer == guest && !sameBag)
			{
				var before = await InventoryAsync("before rejoin").ConfigureAwait(false);
				await ResetSoundsAsync().ConfigureAwait(false);
				await context.RejoinMemberAsync(token).ConfigureAwait(false);
				fromId = context.MemberId;
				await CheckAsync("rejoined", 0.5f).ConfigureAwait(false);
				await CheckSoundsAsync("rejoined", 0).ConfigureAwait(false);
				var after = await InventoryAsync("after rejoin").ConfigureAwait(false);
				Require(before.SequenceEqual(after), $"rejoin changed inventory [{string.Join(",", before)}] to [{string.Join(",", after)}]");
			}

			async Task<JsonElement[]> FillBagAsync()
			{
				var first = await BottleAsync(owner, "source").ConfigureAwait(false);
				var provided = await ReadAsync(owner, "item-provide", token, ("mode", "create"), ("type", "duffelbag")).ConfigureAwait(false);
				bag = Text(provided, "instanceId");
				Require(bag is not ("" or "0") && provided.GetProperty("onBody").GetBoolean(), "missing bag " + provided);
				await LoadAsync(first).ConfigureAwait(false);
				var second = await BottleAsync(owner, "target").ConfigureAwait(false);
				await LoadAsync(second).ConfigureAwait(false);
				return [first, second];

				Task<JsonElement> LoadAsync(JsonElement item) => ReadAsync(owner, "remote-view-items", token,
					("mode", "load"), ("target", toId), ("container", bag), ("item", Text(item, "id")));
			}

			async Task OpenAsync()
			{
				await GestureAsync(viewer, "open", token).ConfigureAwait(false);
				if (!sameBag)
				{
					return;
				}

				await UntilAsync(() => ViewAsync("open"), state => Text(state, "ok") == bool.TrueString, "bag missing " + bag, token).ConfigureAwait(false);
				var window = await UntilAsync(() => ViewAsync("read"), state => Text(state, "container") == bag
					&& Number(state, "scale") >= 0.98f && state.GetProperty("compact").GetBoolean()
					&& state.GetProperty("window").EnumerateArray().Select(item => item.GetString()).SequenceEqual([source, target]),
					"bag slots " + bag, token).ConfigureAwait(false);
				context.Read(role + " visible bottles", window);

				async Task<JsonElement> ViewAsync(string mode) => await context.Session.RecipeAtAsync(viewer, "remote-view-items",
					new Dictionary<string, string> { ["mode"] = mode, ["target"] = toId, ["container"] = bag, ["item"] = "0" }, token).ConfigureAwait(false)
					?? throw new AssertionException("missing bag view");
			}

			async Task<string[]> InventoryAsync(string step)
			{
				var reading = await ReadAsync(guest, "container-read", token, ("mode", "local"), ("guest", "")).ConfigureAwait(false);
				context.Read("guest inventory " + step, reading);
				return [.. reading.GetProperty("items").EnumerateArray().Select(item =>
					$"{Text(item, "slot")}:{Text(item, "type")}:{Text(item, "id")}").Order(StringComparer.Ordinal)];
			}

			Task ResetSoundsAsync() => Task.WhenAll(SoundAsync(viewer, "start", token), SoundAsync(owner, "start", token));

			async Task CheckSoundsAsync(string step, int count)
			{
				var sounds = await Task.WhenAll(SoundAsync(viewer, "read", token), SoundAsync(owner, "read", token)).ConfigureAwait(false);
				for (var i = 0; i < sounds.Length; i++)
				{
					var label = role + " " + step + (i == 0 ? " operator sound" : " receiver sound");
					context.Read(label, sounds[i]);
					var actual = Text(sounds[i], "line").Split('@').Length - 1;
					if (actual != count)
					{
						soundErrors.Add($"{label} heard {actual}, expected {count}");
					}
				}
			}

			async Task ClearAsync(string url)
			{
				await ReadAsync(url, "close-wound-view", token).ConfigureAwait(false);
				await ReadAsync(url, "clear-carried", token, ("slots", "6")).ConfigureAwait(false);
			}

			async Task KeyAsync(string url, string bind, bool down)
			{
				var answer = await ReadAsync(url, "stage-bind", token, ("bind", bind), ("action", down ? "down" : "up")).ConfigureAwait(false);
				Require(answer.GetProperty("answered").GetBoolean() == down, "binding did not settle " + answer);
			}

			Task<JsonElement> BottleAsync(string url, string mode) => ReadAsync(url, "remote-liquid", token,
				("mode", mode), ("source", source), ("target", target));

			async Task ReleaseAsync(string step)
			{
				var state = await UntilAsync(() => GestureAsync(viewer, "list", token), s =>
					s.GetProperty("viewOpen").GetBoolean() && s.GetProperty("buttons").EnumerateArray().Any(IsTarget), "bottle not displayed", token).ConfigureAwait(false);
				var index = Text(state.GetProperty("buttons").EnumerateArray().Single(IsTarget), "i");
				var result = await GestureAsync(viewer, "release", token, slot, index).ConfigureAwait(false);
				context.Read(role + " release " + step, result);
				Require(Text(result, "calls") == "none" && Text(result, "castItemId") == target && Text(result, "castItemOwner") == toId
					&& (!sameBag || (Text(result, "itemId") == source && Text(result, "itemOwner") == fromId && result.GetProperty("itemParentContainer").GetBoolean()))
					&& result.GetProperty("castOverlaps").GetBoolean(), "release missed the displayed bottle " + result);

				bool IsTarget(JsonElement button) => Text(button, "itemId") == target && Text(button, "itemOwner") == toId && button.GetProperty("active").GetBoolean();
			}

			async Task CheckAsync(string step, float moved, float selected = 0)
			{
				var readings = await Task.WhenAll(CheckPeerAsync(viewer, true), CheckPeerAsync(owner, false)).ConfigureAwait(false);
				context.Read(role + " " + step + " operator", readings[0]);
				context.Read(role + " " + step + " receiver", readings[1]);

				Task<JsonElement> CheckPeerAsync(string url, bool actor)
				{
					var label = role + " " + step + (actor ? " operator" : " receiver");
					return UntilAsync(() => BottleAsync(url, "read"), Matches, label, token);

					bool Matches(JsonElement row)
					{
						var picker = actor && selected > 0;
						var bottles = row.GetProperty("bottles");
						return row.GetProperty("picker").GetBoolean() == picker && (!picker || (Near(row, "ml", selected)
							&& Text(row, "label") == $">{MathF.Round(capacity * selected).ToString(CultureInfo.InvariantCulture)}mL"))
							&& bottles.GetArrayLength() == 2 && Bottle(bottles[0], fromId, sameBag ? !actor : actor, 0.75f * (1 - moved), 0.25f * (1 - moved))
							&& Bottle(bottles[1], toId, !actor, 0.5f + 0.75f * moved, 0.25f * moved);
					}
				}

				bool Bottle(JsonElement item, string holder, bool held, float water, float milk) => Text(item, "kind") == (sameBag ? "Contained" : "Carried")
					&& Text(item, "parent") == bag && (!held || Text(item, "liveParent") == bag)
					&& Text(item, "owner") == holder && item.GetProperty("held").GetBoolean() == held && Near(item, "water", water) && Near(item, "milk", milk)
					&& Math.Abs(Number(item, "fill") - water - milk) < 0.001f
					&& (!held || (Near(item, "liveWater", water) && Near(item, "liveMilk", milk) && Near(item, "total", water + milk)
						&& Math.Abs(Number(item, "liveFill") - water - milk) < 0.001f
						&& Math.Abs(Number(item, "weight") - 0.1f - (Number(item, "fullWeight") - 0.1f) * (water + milk)) < 0.001f));
				bool Near(JsonElement row, string key, float ratio) => Math.Abs(Number(row, key) - capacity * ratio) < 0.01f;
			}
		}

		Task<JsonElement> SoundAsync(string url, string mode, CancellationToken token) =>
			ReadAsync(url, "sound-log", token, ("mode", mode), ("match", "waterpour"));

		async Task RuleAsync(string value, CancellationToken token)
		{
			var result = await ReadAsync(host, "console-run", token, ("line", "/gamerule remote_backpack_access " + value)).ConfigureAwait(false);
			Require(result.GetProperty("accepted").GetBoolean(), "backpack rule refused " + result);
			await UntilAsync(() => ReadAsync(guest, "host-rules-read", token), s => Text(s, "remoteBackpackAccess") == value, "backpack rule", token).ConfigureAwait(false);
		}

		Task<JsonElement> GestureAsync(string url, string mode, CancellationToken token, string item = "0", string cast = "-1") =>
			ReadAsync(url, "remote-gesture", token, ("mode", mode), ("owner", "auto"), ("item", item), ("cast", cast), ("moved", "1"), ("limb", "0"), ("frame", ""));

		async Task<JsonElement> ReadAsync(string url, string recipe, CancellationToken token, params (string Key, string Value)[] args)
		{
			var result = await context.Session.RecipeAtAsync(url, recipe, args.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal), token).ConfigureAwait(false);
			return result is { } reading && Text(reading, "ok") == bool.TrueString ? reading : throw new AssertionException(recipe + " failed " + result);
		}
	}

	private static async Task<JsonElement> UntilAsync(Func<Task<JsonElement>> read, Func<JsonElement, bool> match, string label, CancellationToken token)
	{
		using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(300));
		var clock = Stopwatch.StartNew();
		JsonElement last;
		do
		{
			last = await read().ConfigureAwait(false);
			if (match(last))
			{
				return last;
			}
		} while (clock.Elapsed < TimeSpan.FromSeconds(12) && await timer.WaitForNextTickAsync(token).ConfigureAwait(false));
		throw new AssertionException(label + " did not settle " + last);
	}

	private static float Number(JsonElement row, string key) => row.GetProperty(key).GetSingle();
	private static string Text(JsonElement row, string key) => row.TryGetProperty(key, out var value) ? value.ToString() : "";
	private static void Require(bool condition, string reason)
	{
		if (!condition)
		{
			throw new AssertionException(reason);
		}
	}
}
