using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Exercise layer generation waits and re-entry, then reach layer 10 with both bodies at its top entrance.</summary>
internal sealed class LayerArrivalCase : AcceptanceCase
{
	public override string Name => "layer-arrival";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		Require(!string.IsNullOrEmpty(context.SaveRoot), "layer fixture needs isolated saves");
		context.Note(await context.Session.StartFreshRunAsync(token));
		context.UseMember(await context.Session.SingleMemberIdAsync(token) ?? throw new AssertionException("missing guest"));
		const string markerLabel = "LayerCustody";
		const int markerSwatch = 5;
		var staged = await context.MemberRecipeAsync("item-provide", token, ("type", "waterbottle"), ("mode", "find"));
		Require(Flag(staged, "ok") && Flag(staged, "found"), "the guest's starting water bottle is missing: " + staged);
		var markerSlot = staged!.Value.GetProperty("slot").GetInt32().ToString(CultureInfo.InvariantCulture);
		var customized = await context.MemberRecipeAsync("item-customize-native", token,
			("slot", markerSlot), ("label", markerLabel), ("swatch", markerSwatch.ToString(CultureInfo.InvariantCulture)));
		Require(Flag(customized, "ok"), "could not mark the guest's starting water bottle: " + customized);
		var marker = await context.MemberRecipeAsync("body-marker", token,
			("label", markerLabel), ("swatch", markerSwatch.ToString(CultureInfo.InvariantCulture)));
		Require(Flag(marker, "ok") && Number(marker!.Value, "count") == 1,
			"the guest's marked water bottle is not in its body: " + marker);
		var markerId = marker!.Value.GetProperty("instanceId").GetString() ?? string.Empty;
		Require(markerId.Length > 0 && markerId != "0", "the guest's marked water bottle has no instance ID: " + marker);
		context.Note("guest layer marker instance id " + markerId);
		await context.WaitForCustodyAsync(token);
		await VerifyMemberCustodyAsync("before the first layer transition");
		await Task.WhenAll(DeclareAsync(context.Session.HostUrl), DeclareAsync(context.Session.MemberUrl));
		try
		{
			await SampleAsync("initial");
			await DescendAsync(1, false);
			await DescendAsync(2, true);
			await VerifyLayerTenEntryAsync();
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
			await Task.WhenAll(DriveAsync(false, "stop", cleanup.Token), DriveAsync(true, "stop", cleanup.Token));
		}

		async Task SampleAsync(string step)
		{
			var pair = await Task.WhenAll(context.RecipeAsync("world-load", token), context.MemberRecipeAsync("world-load", token));
			context.Read(step + " load host", pair[0]);
			context.Read(step + " load guest", pair[1]);
			Require(pair.All(r => Flag(r, "ok") && Number(r!.Value, "objects") > 0), "missing scene census at " + step);
		}

		async Task VerifyMemberCustodyAsync(string step)
		{
			var deadline = Stopwatch.StartNew();
			JsonElement? localMarker = null;
			JsonElement? localInventory = null;
			JsonElement? hostTable = null;
			var expectedOwner = context.MemberId;
			string[] localIds = [];
			string[] hostIds = [];
			var markerOwner = string.Empty;
			while (deadline.Elapsed < TimeSpan.FromSeconds(15))
			{
				localMarker = await context.MemberRecipeAsync("body-marker", token,
					("label", markerLabel), ("swatch", markerSwatch.ToString(CultureInfo.InvariantCulture)));
				if (Flag(localMarker, "ok") && Number(localMarker!.Value, "count") == 1)
				{
					var actualId = localMarker.Value.GetProperty("instanceId").GetString() ?? string.Empty;
					Require(actualId == markerId, step + " changed the guest's marked item ID from " + markerId + " to " + actualId);
					localInventory = await context.MemberRecipeAsync("container-read", token,
						("mode", "local"), ("guest", expectedOwner));
					hostTable = await context.RecipeAsync("container-read", token, ("mode", "host"), ("guest", expectedOwner));
					markerOwner = string.Empty;
					if (Flag(hostTable, "ok") && Flag(localInventory, "ok")
						&& hostTable is { } reading && reading.TryGetProperty("carried", out var carried)
						&& reading.TryGetProperty("table", out var guestTable)
						&& localInventory is { } inventory && inventory.TryGetProperty("items", out var localItems))
					{
						foreach (var item in carried.EnumerateArray())
						{
							if (item.GetProperty("id").GetString() == markerId)
							{
								markerOwner = item.GetProperty("owner").GetString() ?? string.Empty;
								break;
							}
						}

						localIds = [.. localItems.EnumerateArray().Select(item => item.GetProperty("id").GetString() ?? string.Empty)];
						var roots = new List<string>();
						var nested = new List<string>();
						foreach (var item in guestTable.EnumerateArray())
						{
							roots.Add(item.GetProperty("id").GetString() ?? string.Empty);
							foreach (var child in item.GetProperty("contents").EnumerateArray())
							{
								nested.Add(child.GetString() ?? string.Empty);
							}
						}

						hostIds = [.. roots, .. nested];
						var rootOwnersMatch = roots.All(root => carried.EnumerateArray().Any(item =>
							item.GetProperty("id").GetString() == root && item.GetProperty("owner").GetString() == expectedOwner));
						var nestedRows = reading.GetProperty("contained");
						var nestedLocationsMatch = nested.All(child => nestedRows.EnumerateArray().Any(item => item.GetProperty("id").GetString() == child));
						var fullInventoryMatches = localIds.Length > 0 && localIds.All(id => id.Length > 0 && id != "0")
							&& localIds.Length == new HashSet<string>(localIds, StringComparer.Ordinal).Count
							&& hostIds.Length == new HashSet<string>(hostIds, StringComparer.Ordinal).Count
							&& new HashSet<string>(localIds, StringComparer.Ordinal).SetEquals(hostIds)
							&& rootOwnersMatch && nestedLocationsMatch;
						if (markerOwner == expectedOwner && fullInventoryMatches)
						{
							context.Read("guest " + step + " full inventory", localInventory);
							context.Read("host " + step + " custody", hostTable);
							return;
						}
					}
				}

				await Task.Delay(TimeSpan.FromMilliseconds(200), token);
			}

			throw new AssertionException(step + " did not converge the guest inventory under owner " + expectedOwner
				+ ". Marker owner was " + markerOwner
				+ ". Expected marker " + markerId + "; local ids [" + string.Join(",", localIds)
				+ "]; host table ids [" + string.Join(",", hostIds) + "]; local read ok=" + Flag(localInventory, "ok")
				+ "; host read ok=" + Flag(hostTable, "ok"));
		}

		async Task VerifyLayerTenEntryAsync()
		{
			await Task.WhenAll(context.Session.CloseWindowAsync(context.Session.HostUrl, token),
				context.Session.CloseWindowAsync(context.Session.MemberUrl, token));
			await Task.WhenAll(DriveAsync(false, "guest", token), DriveAsync(true, "guest", token));

			JsonElement?[] pair;
			for (var depth = 3; depth <= 9; depth++)
			{
				var command = await context.RecipeAsync("native-console-route", token, ("line", "skiplayer"));
				context.Read("host native skiplayer toward layer " + (depth + 1), command);
				Require(Flag(command, "ok") && command is { } answer
					&& answer.GetProperty("lastHistory").GetString() == "skiplayer",
					"the host's original console did not execute skiplayer: " + command);
				pair = await WaitForDepthAsync(depth);
				context.Read("host layer " + (depth + 1), pair[0]);
				context.Read("guest layer " + (depth + 1), pair[1]);
				await VerifyMemberCustodyAsync("after native layer " + (depth + 1));
			}

			pair = await Task.WhenAll(context.RecipeAsync("layer-state", token), context.MemberRecipeAsync("layer-state", token));
			context.Read("host layer 10 state", pair[0]);
			context.Read("guest layer 10 state", pair[1]);
			Require(pair.All(StateReady),
				"both clients did not settle in the tenth layer after native skiplayer: host " + pair[0] + " guest " + pair[1]);

			var bodies = await Task.WhenAll(context.RecipeAsync("body-read", token), context.MemberRecipeAsync("body-read", token));
			context.Read("host layer 10 body", bodies[0]);
			context.Read("guest layer 10 body", bodies[1]);
			var hostBody = Body(bodies[0]);
			var guestBody = Body(bodies[1]);
			var hostX = hostBody.GetProperty("positionX").GetDouble();
			var hostY = hostBody.GetProperty("positionY").GetDouble();
			var guestX = guestBody.GetProperty("positionX").GetDouble();
			var guestY = guestBody.GetProperty("positionY").GetDouble();
			Require(Flag(bodies[0], "inWorld") && Flag(bodies[1], "inWorld")
				&& Flag(hostBody, "standing") && Flag(guestBody, "standing"),
				"the host and guest did not stand in the generated tenth layer: host " + bodies[0] + " guest " + bodies[1]);
			Require(Math.Abs(hostX - guestX) <= 0.1 && Math.Abs(hostY - guestY) <= 0.5,
				"the tenth-layer entrances diverged: host (" + hostX + ", " + hostY + ") guest (" + guestX + ", " + guestY + ")");

			var clearances = await Task.WhenAll(context.RecipeAsync("spawn-clearance", token),
				context.MemberRecipeAsync("spawn-clearance", token));
			context.Read("host layer 10 spawn clearance", clearances[0]);
			context.Read("guest layer 10 spawn clearance", clearances[1]);
			var landingSearch = await ReadLandingSearchAsync(0, 12);
			if (clearances.Any(reading => reading is { } item && Flag(item, "blocked")))
			{
				foreach (var (firstDistance, lastDistance) in new[] { (13, 24), (25, 36) })
				{
					landingSearch = await ReadLandingSearchAsync(firstDistance, lastDistance);
					if (landingSearch.All(HasSupportedCandidate))
					{
						break;
					}
				}
			}
			else
			{
				Require(landingSearch.All(HasSupportedCandidate),
					"the live bodies are clear but the matching top-entrance census found no supported candidate: host "
					+ landingSearch[0] + " guest " + landingSearch[1]);
			}
			Require(clearances.All(reading => reading is { } item && Flag(item, "ok") && Number(item, "depth") == 9
				&& Flag(item, "ground") && !Flag(item, "blocked")),
				"a layer 10 body was not grounded with a clear standing collider: host " + clearances[0] + " guest " + clearances[1]);

			var fingerprints = await Task.WhenAll(context.RecipeAsync("world-fingerprint", token),
				context.MemberRecipeAsync("world-fingerprint", token));
			context.Read("host layer 10 terrain", fingerprints[0]);
			context.Read("guest layer 10 terrain", fingerprints[1]);
			Require(Flag(fingerprints[0], "ok") && Flag(fingerprints[1], "ok")
				&& fingerprints[0] is { } hostTerrain && fingerprints[1] is { } guestTerrain
				&& hostTerrain.GetProperty("fingerprint").GetString() == guestTerrain.GetProperty("fingerprint").GetString(),
				"the layer 10 terrain differs across clients: host " + fingerprints[0] + " guest " + fingerprints[1]);

			async Task<JsonElement?[]> ReadLandingSearchAsync(int firstDistance, int lastDistance)
			{
				var firstText = firstDistance.ToString(CultureInfo.InvariantCulture);
				var lastText = lastDistance.ToString(CultureInfo.InvariantCulture);
				var readings = await Task.WhenAll(
					context.RecipeAsync("layer-landing-census", token, ("firstDistance", firstText), ("lastDistance", lastText)),
					context.MemberRecipeAsync("layer-landing-census", token, ("firstDistance", firstText), ("lastDistance", lastText)));
				context.Read($"host layer 10 landing census {firstDistance}..{lastDistance}", readings[0]);
				context.Read($"guest layer 10 landing census {firstDistance}..{lastDistance}", readings[1]);
				Require(readings.All(reading => reading is { } item && Flag(item, "ok") && Number(item, "depth") == 9),
					$"the layer 10 landing census {firstDistance}..{lastDistance} failed: host " + readings[0] + " guest " + readings[1]);
				return readings;
			}

			static bool HasSupportedCandidate(JsonElement? reading) => reading is { } item
				&& item.TryGetProperty("candidate", out var candidate) && candidate.ValueKind == JsonValueKind.Object;

			async Task<JsonElement?[]> WaitForDepthAsync(int depth)
			{
				using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
				var watch = Stopwatch.StartNew();
				JsonElement?[] states;
				do
				{
					states = await Task.WhenAll(context.RecipeAsync("layer-state", token), context.MemberRecipeAsync("layer-state", token));
					if (states.All(state => state is { } reading && Flag(reading, "ok")
						&& Number(reading, "biomeDepth") == depth && !Flag(reading, "generating")
						&& !Flag(reading, "regenerating") && Flag(reading, "worldExists")))
					{
						return states;
					}
				}
				while (watch.Elapsed < TimeSpan.FromSeconds(45) && await tick.WaitForNextTickAsync(token));

				throw new AssertionException("the host and guest did not finish native skiplayer to layer " + (depth + 1)
					+ ": host " + states[0] + " guest " + states[1]);
			}

			static JsonElement Body(JsonElement? state)
			{
				if (state is { } reading && reading.TryGetProperty("localBody", out var body))
				{
					return body;
				}

				throw new AssertionException("a client did not report its local body: " + state);
			}

			static bool StateReady(JsonElement? state) => state is { } reading && Flag(reading, "ok")
				&& Number(reading, "biomeDepth") == 9 && !Flag(reading, "generating")
				&& !Flag(reading, "regenerating") && Flag(reading, "worldExists");
		}

		async Task DeclareAsync(string url)
		{
			var reply = await context.Session.ActionAsync(url, "declare", token, ("-Declare", Name));
			Require(Flag(reply, "declared"), "missing layer probe " + reply);
		}

		async Task<JsonElement> DriveAsync(bool guest, string mode, CancellationToken ct)
		{
			var result = guest ? await context.MemberRecipeAsync(Name, ct, ("mode", mode)) : await context.RecipeAsync(Name, ct, ("mode", mode));
			Require(Flag(result, "ok"), $"layer probe {mode} failed {result}");
			return result!.Value;
		}

		async Task DescendAsync(int depth, bool empty)
		{
			await Task.WhenAll(context.Session.CloseWindowAsync(context.Session.HostUrl, token), context.Session.CloseWindowAsync(context.Session.MemberUrl, token));
			await Task.WhenAll(DriveAsync(false, empty ? "host-empty" : "host-hit", token), DriveAsync(true, empty ? "guest" : "slow-guest", token));
			var started = await context.RecipeAsync("stage-layer-descent", token, ("depth", (depth - 1).ToString(CultureInfo.InvariantCulture)));
			Require(Flag(started, "ok"), "could not descend " + started);
			var held = await WaitAsync($"depth {depth} waiting", (host, guest) => Flag(host, "holding") && Number(guest, "polls") >= 2);
			Require(held.All(s => Number(s, "finishes") == 0 && Number(s, "titles") == 0), "a client finished before the host draw");
			if (empty)
			{
				await DriveAsync(false, "clear", token);
				await WaitAsync("cleared host ground", (host, _) => Number(host, "removed") > 0 && Number(host, "pending") == 0);
			}
			await DriveAsync(false, "release", token);
			if (!empty)
			{
				var pending = await WaitAsync("guest holding ground census", (host, guest) => Number(host, "finishes") == 1
					&& Flag(guest, "holding") && guest.GetProperty("retired").GetString() != "0");
				Require(!Flag(pending[0], "earlyTag") && Flag(pending[0], "hitPublished"),
					"a hit before publication bypassed the ground census: " + pending[0]);
				await DriveAsync(false, "retire-" + pending[1].GetProperty("retired").GetString(), token);
				await WaitAsync("retired before guest landing", (host, guest) => Flag(host, "terminal") && Flag(guest, "terminal") && Flag(guest, "holding"));
				await DriveAsync(true, "release", token);
				var first = await WaitAsync("first guest landing", (_, guest) => Flag(guest, "landed"));
				Require(!Flag(first[1], "resurrected"), "the held census put a retired ground item back into the scene");
			}
			var arrived = await WaitAsync($"depth {depth} arrival", Finished);
			Check(arrived);
			await WaitAsync($"depth {depth} ground on arrival", GroundMatches, ground: true);
			await SampleAsync($"depth {depth} arrived");
			await VerifyMemberCustodyAsync($"after depth {depth} layer advance");
			if (!empty)
			{
				arrived = await WaitAsync("modifier description", (a, b) => Number(a, "descriptions") > 0 && Number(b, "descriptions") > 0);
				Require(arrived.All(s => Number(s, "descriptions") == 1 && Number(s, "delayMs") >= 5900), "description overlapped the layer title");
				await SampleAsync($"depth {depth} description");
			}
			await DriveAsync(true, "guest", token);
			await context.RejoinMemberAsync(token);
			var late = await WaitAsync($"depth {depth} rejoin", Finished);
			Check(late);
			Require(arrived[0].GetRawText() == late[0].GetRawText(), "the host repeated generation or its banner on rejoin");
			await WaitAsync($"depth {depth} ground on rejoin", GroundMatches, ground: true);
			await SampleAsync($"depth {depth} rejoined");
			await VerifyMemberCustodyAsync($"after depth {depth} member re-entry");

			static bool Finished(JsonElement a, JsonElement b) => Number(a, "titles") > 0 && Number(b, "titles") > 0;
			bool GroundMatches(JsonElement a, JsonElement b) => Clean(a) && Clean(b) && a.GetProperty("fingerprint").GetString() == b.GetProperty("fingerprint").GetString();
			bool Clean(JsonElement s) => Flag(s, "ready") && (Number(s, "count") == 0) == empty && Number(s, "missing") == 0
				&& Number(s, "unknown") == 0 && Number(s, "duplicate") == 0;
			void Check(JsonElement[] pair)
			{
				Require(pair.All(s => Number(s, "depth") == depth && Number(s, "finishes") == 1 && Number(s, "titles") == 1
					&& Flag(s, "correctTitle") && Flag(s, "correctLight") && Number(s, "flooded") == 0
					&& Number(s, "chance") == (empty ? 0 : 100) && Number(s, "active") == (empty ? 0 : 1)), "native layer result differs from the preset");
				Require(pair.All(s => Number(s, "bands") == 0), "fluid simulation ran during generation");
				Require(pair.All(s => Number(s, "stale") == 0 && (!empty || Number(s, "descriptions") == 0)), "a description outlived its layer");
				Require(pair.All(s => s.GetProperty("placement").GetString() is { Length: 32 }), "missing entity placement random state");
				foreach (var key in new[] { "index", "light", "terrain", "placement", "atFade", "liquids", "random" })
				{
					Require(pair[0].GetProperty(key).ToString() == pair[1].GetProperty(key).ToString(), "generated " + key + " differs");
				}
				Require(!empty || (Number(pair[0], "placed") == 0 && Number(pair[1], "placed") > 0), "empty fixture did not exercise guest-only generation");
			}
		}

		async Task<JsonElement[]> WaitAsync(string step, Func<JsonElement, JsonElement, bool> matches, bool ground = false)
		{
			var watch = Stopwatch.StartNew();
			using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
			JsonElement[] pair;
			do
			{
				pair = await Task.WhenAll(ReadAsync(false), ReadAsync(true));
				if (matches(pair[0], pair[1]))
				{
					context.Read("host " + step, pair[0]);
					context.Read("guest " + step, pair[1]);
					return pair;
				}
			} while (watch.Elapsed < TimeSpan.FromSeconds(45) && await tick.WaitForNextTickAsync(token));
			throw new AssertionException($"{step} timed out. Host {pair[0]} Guest {pair[1]}");

			async Task<JsonElement> ReadAsync(bool guest)
			{
				if (!ground)
				{
					return await DriveAsync(guest, "read", token);
				}
				var result = guest ? await context.MemberRecipeAsync("ground-census", token) : await context.RecipeAsync("ground-census", token);
				return result ?? throw new AssertionException("no ground reading");
			}
		}
	}

	private static int Number(JsonElement state, string key) => state.GetProperty(key).GetInt32();
	private static bool Flag(JsonElement? state, string key) => state is { ValueKind: JsonValueKind.Object } row && row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.True;
	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
