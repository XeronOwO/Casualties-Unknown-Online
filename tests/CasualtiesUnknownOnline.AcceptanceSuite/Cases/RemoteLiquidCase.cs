using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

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
		var soundErrors = new List<string>();
		await using var fixture = new RemoteInventoryFixture(context);
		await fixture.PrepareAsync(Name, cancellationToken);
		await HoverAsync(guest, host, cancellationToken);
		await HoverAsync(host, guest, cancellationToken);
		await PourAsync(host, guest, fixture.GuestId, fixture.GuestId, "host in guest bag");
		await PourAsync(guest, host, fixture.HostId, fixture.HostId, "guest in host bag");
		await PourAsync(host, guest, fixture.HostId, fixture.GuestId, "host");
		await PourAsync(guest, host, fixture.GuestId, fixture.HostId, "guest");
		Require(soundErrors.Count == 0, string.Join(", ", soundErrors));

		async Task HoverAsync(string viewer, string owner, CancellationToken token)
		{
			await Task.WhenAll(fixture.ClearAsync(viewer, token), fixture.ClearAsync(owner, token));
			var created = await fixture.ReadAsync(owner, "remote-liquid", token,
				("mode", "fractional"), ("source", "0"), ("target", "0"));
			var id = Text(created, "id");
			var capacity = MathF.Round(Number(created, "capacity")).ToString(CultureInfo.InvariantCulture);
			var original = await Task.WhenAll(IntelligenceAsync(owner, -1, token), IntelligenceAsync(viewer, -1, token));
			context.Note($"Bottle {id} initial INT owner={original[0]} viewer={original[1]}");
			await fixture.GestureAsync(viewer, "open", token);
			try
			{
				// The two readers must disagree on the same bottle, in both directions.
				await CheckPairAsync(ownerInt: 2, viewerInt: 1);
				await CheckPairAsync(ownerInt: 1, viewerInt: 2);
			}
			finally
			{
				using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
				var restored = await Task.WhenAll(IntelligenceAsync(owner, original[0], cleanup.Token),
					IntelligenceAsync(viewer, original[1], cleanup.Token));
				Require(restored.SequenceEqual(original), "failed to restore intelligence after hover " + id);
			}

			await fixture.GestureAsync(viewer, "close", token);
			Task<JsonElement> BottleAsync(string url, string mode) => fixture.ReadAsync(url, "remote-liquid", token,
				("mode", mode), ("source", id), ("target", "0"));

			async Task CheckPairAsync(int ownerInt, int viewerInt)
			{
				await Task.WhenAll(IntelligenceAsync(owner, ownerInt, token), IntelligenceAsync(viewer, viewerInt, token));
				var local = await BottleAsync(owner, "owner-hover");
				var remote = await UntilAsync(() => BottleAsync(viewer, "remote-hover"),
					row => row.GetProperty("visible").GetBoolean() && Number(row, "total") > 0, "remote hover " + id, token);
				context.Read("owner hover " + id, local);
				context.Read("remote hover " + id, remote);
				CheckRecognition(local, ownerInt, "owner");
				CheckRecognition(remote, viewerInt, "viewer");
			}

			void CheckRecognition(JsonElement reading, int intelligence, string role)
			{
				Require(Number(reading, "intelligence") == intelligence && Number(reading, "minimum") == 2,
					role + " unexpected native recognition inputs " + reading);
				Require(Math.Abs(Number(reading, "water") - 17.9f) < 0.001f
					&& Math.Abs(Number(reading, "milk") - 7.8f) < 0.001f
					&& Math.Abs(Number(reading, "total") - 25.7f) < 0.001f,
					role + " fractional liquid amounts " + reading);
				var description = Text(reading, "description");
				var warning = Text(reading, "warning");
				Require(warning.Length > 0 && description.Contains(warning, StringComparison.Ordinal) == (intelligence < 2),
					role + " incorrect native recognition warning " + reading);
				if (intelligence < 2)
				{
					Require(!description.Contains("mL", StringComparison.Ordinal), role + " revealed liquid amounts " + reading);
					return;
				}

				Require(description.Contains($">26/{capacity}mL", StringComparison.Ordinal)
					&& description.Contains(" (17mL)", StringComparison.Ordinal)
					&& description.Contains(" (7mL)", StringComparison.Ordinal),
					role + " fractional liquid tooltip " + reading);
			}
		}

		async Task<int> IntelligenceAsync(string url, int intelligence, CancellationToken token)
		{
			var body = await fixture.ReadAsync(url, "body-force", token, BodyForce(intelligence));
			return body.GetProperty("intelligence").GetInt32();
		}

		static (string Key, string Value)[] BodyForce(int intelligence) =>
		[
			("sleep", "-1"), ("consciousness", "-1"), ("energy", "-1"), ("brainHealth", "-1"),
			("badSleepAmount", "-1"), ("idleTime", "-1"), ("intelligence", intelligence.ToString(CultureInfo.InvariantCulture)),
			("heartRate", "-1"), ("bloodPressure", "-1"), ("bloodOxygen", "-1"), ("strength", "-1"),
		];

		async Task PourAsync(string viewer, string owner, string fromId, string toId, string role)
		{
			var token = cancellationToken;
			var sameBag = fromId == toId;
			var bag = "0";
			var source = "0";
			var target = "0";
			await Task.WhenAll(fixture.ClearAsync(viewer, token), fixture.ClearAsync(owner, token)).ConfigureAwait(false);
			var pair = sameBag ? await FillBagAsync().ConfigureAwait(false)
				: await Task.WhenAll(BottleAsync(viewer, "source"), BottleAsync(owner, "target")).ConfigureAwait(false);
			source = Text(pair[0], "id");
			target = Text(pair[1], "id");
			var capacity = Number(pair[0], "capacity");
			Require(source != target && capacity > 0 && capacity == Number(pair[1], "capacity"), "invalid bottle pair");
			var slot = sameBag ? source : "local" + Text(pair[0], "slot");
			await fixture.ReadAsync(viewer, "virtual-input", token, ("mode", "move"), ("x", Text(pair[0], "x")), ("y", Text(pair[0], "y")), ("button", "0")).ConfigureAwait(false);
			await Task.WhenAll(KeyAsync(viewer, "expanddesc", false), KeyAsync(owner, "expanddesc", true)).ConfigureAwait(false);
			if (!sameBag)
			{
				await CheckAsync("before", 0).ConfigureAwait(false);
			}
			await ResetSoundsAsync().ConfigureAwait(false);
			await OpenAsync().ConfigureAwait(false);
			await fixture.ReleaseAsync(viewer, slot, target, toId, role + " release cancel", token, requireBag: sameBag).ConfigureAwait(false);
			await CheckAsync("picker", 0, 0.5f).ConfigureAwait(false);
			await KeyAsync(viewer, "iteminteract", true).ConfigureAwait(false);
			await CheckAsync("cancelled", 0).ConfigureAwait(false);
			await KeyAsync(viewer, "iteminteract", false).ConfigureAwait(false);
			await fixture.ReleaseAsync(viewer, slot, target, toId, role + " release revoke", token, requireBag: sameBag).ConfigureAwait(false);
			await BottleAsync(viewer, "half").ConfigureAwait(false);
			await CheckAsync("waiting for permission change", 0, 0.25f).ConfigureAwait(false);
			await fixture.RuleAsync("deny", token).ConfigureAwait(false);
			await CheckAsync("revoked", 0).ConfigureAwait(false);
			await UntilAsync(() => fixture.GestureAsync(viewer, "list", token), s => !s.GetProperty("viewOpen").GetBoolean(), "backpack stayed open", token).ConfigureAwait(false);
			await CheckSoundsAsync("cancelled and revoked", 0).ConfigureAwait(false);
			await fixture.RuleAsync("allow", token).ConfigureAwait(false);
			await OpenAsync().ConfigureAwait(false);
			await fixture.ReleaseAsync(viewer, slot, target, toId, role + " release manual", token, requireBag: sameBag).ConfigureAwait(false);
			await BottleAsync(viewer, "half").ConfigureAwait(false);
			await CheckAsync("half selected", 0, 0.25f).ConfigureAwait(false);
			await BottleAsync(viewer, "finish").ConfigureAwait(false);
			await CheckAsync("manual", 0.25f).ConfigureAwait(false);
			await Task.WhenAll(KeyAsync(viewer, "expanddesc", true), KeyAsync(owner, "expanddesc", false)).ConfigureAwait(false);
			await fixture.ReleaseAsync(viewer, slot, target, toId, role + " release quick", token, requireBag: sameBag).ConfigureAwait(false);
			await CheckAsync("full", 0.5f).ConfigureAwait(false);
			await KeyAsync(viewer, "expanddesc", false).ConfigureAwait(false);
			await fixture.GestureAsync(viewer, "close", token).ConfigureAwait(false);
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
				var provided = await fixture.ReadAsync(owner, "item-provide", token, ("mode", "create"), ("type", "duffelbag")).ConfigureAwait(false);
				bag = Text(provided, "instanceId");
				Require(bag is not ("" or "0") && provided.GetProperty("onBody").GetBoolean(), "missing bag " + provided);
				await LoadAsync(first).ConfigureAwait(false);
				var second = await BottleAsync(owner, "target").ConfigureAwait(false);
				await LoadAsync(second).ConfigureAwait(false);
				return [first, second];

				Task<JsonElement> LoadAsync(JsonElement item) => fixture.ReadAsync(owner, "remote-view-items", token,
					("mode", "load"), ("target", toId), ("container", bag), ("item", Text(item, "id")));
			}

			async Task OpenAsync()
			{
				await fixture.GestureAsync(viewer, "open", token).ConfigureAwait(false);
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
				var reading = await fixture.ReadAsync(guest, "container-read", token, ("mode", "local"), ("guest", "")).ConfigureAwait(false);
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

			async Task KeyAsync(string url, string bind, bool down)
			{
				var answer = await fixture.ReadAsync(url, "stage-bind", token, ("bind", bind), ("action", down ? "down" : "up")).ConfigureAwait(false);
				Require(answer.GetProperty("answered").GetBoolean() == down, "binding did not settle " + answer);
			}

			Task<JsonElement> BottleAsync(string url, string mode) => fixture.ReadAsync(url, "remote-liquid", token,
				("mode", mode), ("source", source), ("target", target));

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
			fixture.ReadAsync(url, "sound-log", token, ("mode", mode), ("match", "waterpour"));
	}
}
