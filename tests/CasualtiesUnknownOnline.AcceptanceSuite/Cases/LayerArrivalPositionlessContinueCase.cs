using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Restores a real layer-end cut whose two character positions are absent, then checks the paired arrival.</summary>
internal sealed class LayerArrivalPositionlessContinueCase : AcceptanceCase
{
	private const int RestoredDepth = 9;

	public override string Name => "layer-arrival-positionless-continue";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var archive = ValidateFixture(context);
		context.Read("positionless layer-end fixture", JsonDocument.Parse(JsonSerializer.Serialize(new
		{
			archive = archive.Path,
			worldId = archive.WorldId,
			layerIndex = archive.LayerIndex,
			characters = archive.Characters,
		})).RootElement);

		await context.Session.EnsurePairLanguageAsync(token).ConfigureAwait(false);
		context.Note(await context.Session.EnsureHostSessionAsync(token).ConfigureAwait(false));
		context.Note(await context.Session.EnsureMemberSessionAsync(token).ConfigureAwait(false));
		var memberId = archive.GuestId;
		context.UseMember(memberId);

		var priorHost = await context.Session.LogTailAsync(context.Session.HostUrl, "[LayerArrival] depth=9", 5000, token).ConfigureAwait(false);
		var priorGuest = await context.MemberLogTailAsync("[LayerArrival] depth=9", 5000, token).ConfigureAwait(false);
		var priorHostCount = Count(priorHost);
		var priorGuestCount = Count(priorGuest);
		context.Read("host prior LayerArrival count", JsonDocument.Parse(JsonSerializer.Serialize(new { count = priorHostCount })).RootElement);
		context.Read("guest prior LayerArrival count", JsonDocument.Parse(JsonSerializer.Serialize(new { count = priorGuestCount })).RootElement);

		context.Note(await SaveContinueCycle.ContinueOnlyAsync(context, token).ConfigureAwait(false));
		context.Note(await context.Session.WaitForMemberToFollowContinueAsync(memberId, token).ConfigureAwait(false));

		var layers = await WaitForDepthAsync(context, token).ConfigureAwait(false);
		context.Read("host restored layer", layers[0]);
		context.Read("guest restored layer", layers[1]);
		Require(layers.All(row => row is { } value && Flag(value, "ok") && Number(value, "biomeDepth") == RestoredDepth
			&& !Flag(value, "generating") && !Flag(value, "regenerating") && Flag(value, "worldExists")),
			"the paired Continue did not settle at layer depth 9: host " + layers[0] + " guest " + layers[1]);

		var arrivals = await Task.WhenAll(
			context.Session.LogTailAsync(context.Session.HostUrl, "[LayerArrival] depth=9", 5000, token),
			context.MemberLogTailAsync("[LayerArrival] depth=9", 5000, token)).ConfigureAwait(false);
		context.Read("host LayerArrival after Continue", arrivals[0]);
		context.Read("guest LayerArrival after Continue", arrivals[1]);
		Require(Count(arrivals[0]) > priorHostCount && Count(arrivals[1]) > priorGuestCount,
			"the positionless Continue did not produce a fresh LayerArrival log on both clients: host " + arrivals[0] + " guest " + arrivals[1]);

		var bodies = await Task.WhenAll(context.RecipeAsync("body-read", token), context.MemberRecipeAsync("body-read", token)).ConfigureAwait(false);
		context.Read("host restored body", bodies[0]);
		context.Read("guest restored body", bodies[1]);
		Require(bodies.All(row => row is { } value && Flag(value, "inWorld") && Flag(Body(value), "standing") && Flag(Body(value), "alive")),
			"a restored body was not standing and alive: host " + bodies[0] + " guest " + bodies[1]);

		var clearances = await WaitForClearanceAsync(context, token).ConfigureAwait(false);
		context.Read("host restored spawn clearance", clearances[0]);
		context.Read("guest restored spawn clearance", clearances[1]);
		Require(clearances.All(row => row is { } value && Flag(value, "ok") && Number(value, "depth") == RestoredDepth
			&& Flag(value, "ground") && !Flag(value, "blocked")),
			"a restored body was not grounded with a clear standing collider: host " + clearances[0] + " guest " + clearances[1]);

		var fingerprints = await Task.WhenAll(context.RecipeAsync("world-fingerprint", token), context.MemberRecipeAsync("world-fingerprint", token)).ConfigureAwait(false);
		context.Read("host restored terrain", fingerprints[0]);
		context.Read("guest restored terrain", fingerprints[1]);
		Require(fingerprints.All(row => row is { } value && Flag(value, "ok"))
			&& fingerprints[0] is { } host && fingerprints[1] is { } guest
			&& Text(host, "fingerprint") == Text(guest, "fingerprint"),
			"the restored terrain differs across clients: host " + fingerprints[0] + " guest " + fingerprints[1]);
	}

	private static (string Path, string WorldId, int LayerIndex, int Characters, string GuestId) ValidateFixture(CaseContext context)
	{
		var root = context.SaveRoot ?? throw new AssertionException("the positionless Continue case needs --save-root");
		var archives = Directory.EnumerateFiles(root, "live.cuoz", SearchOption.AllDirectories).ToArray();
		Require(archives.Length == 1, "the positionless fixture must contain exactly one live archive, found " + archives.Length);
		using var archive = ZipFile.OpenRead(archives[0]);
		using var manifest = JsonDocument.Parse(archive.GetEntry("manifest.json")?.Open()
			?? throw new AssertionException("the positionless fixture has no manifest"));
		var rootElement = manifest.RootElement;
		Require(Text(rootElement, "worldId") == "w-20261222-93d8" && Text(rootElement, "kind") == "layer-end"
			&& Number(rootElement, "layerIndex") == RestoredDepth, "the fixture is not the expected depth-9 layer-end archive: " + rootElement);
		var characterEntries = archive.Entries.Where(entry => entry.FullName.StartsWith("characters/", StringComparison.Ordinal)
			&& entry.FullName.EndsWith(".json", StringComparison.Ordinal)).ToArray();
		Require(characterEntries.Length == 2, "the fixture must contain exactly two character records");
		string? guestId = null;
		foreach (var entry in characterEntries)
		{
			using var character = JsonDocument.Parse(entry.Open());
			var row = character.RootElement.ValueKind == JsonValueKind.Array ? character.RootElement[0] : character.RootElement;
			Require(row.ValueKind == JsonValueKind.Object && row.TryGetProperty("position", out var position) && position.ValueKind == JsonValueKind.Null,
				"the fixture character still has a saved position: " + entry.FullName);
			if (row.TryGetProperty("character", out var characterType) && characterType.GetInt32() == 1
				&& row.TryGetProperty("ownerPeerId", out var ownerPeerId) && ownerPeerId.TryGetUInt64(out var id))
			{
				guestId = id.ToString(CultureInfo.InvariantCulture);
			}
		}
		Require(!string.IsNullOrWhiteSpace(guestId), "the fixture has no guest ownerPeerId");

		return (archives[0], Text(rootElement, "worldId"), Number(rootElement, "layerIndex"), characterEntries.Length, guestId!);
	}

	private static async Task<JsonElement?[]> WaitForDepthAsync(CaseContext context, CancellationToken token)
	{
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
		var deadline = Stopwatch.StartNew();
		JsonElement?[] states;
		do
		{
			states = await Task.WhenAll(context.RecipeAsync("layer-state", token), context.MemberRecipeAsync("layer-state", token)).ConfigureAwait(false);
			if (states.All(row => row is { } value && Flag(value, "ok") && Number(value, "biomeDepth") == RestoredDepth
				&& !Flag(value, "generating") && !Flag(value, "regenerating") && Flag(value, "worldExists")))
			{
				return states;
			}
		}
		while (deadline.Elapsed < TimeSpan.FromSeconds(90) && await tick.WaitForNextTickAsync(token).ConfigureAwait(false));
		throw new AssertionException("the paired Continue did not settle at depth 9: host " + states[0] + " guest " + states[1]);
	}

	private static async Task<JsonElement?[]> WaitForClearanceAsync(CaseContext context, CancellationToken token)
	{
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
		var deadline = Stopwatch.StartNew();
		JsonElement?[] clearances;
		do
		{
			clearances = await Task.WhenAll(context.RecipeAsync("spawn-clearance", token), context.MemberRecipeAsync("spawn-clearance", token)).ConfigureAwait(false);
			if (clearances.All(row => row is { } value && Flag(value, "ok") && Number(value, "depth") == RestoredDepth
				&& Flag(value, "ground") && !Flag(value, "blocked")))
			{
				return clearances;
			}
		}
		while (deadline.Elapsed < TimeSpan.FromSeconds(15) && await tick.WaitForNextTickAsync(token).ConfigureAwait(false));
		return clearances;
	}

	private static JsonElement Body(JsonElement row) => row.TryGetProperty("localBody", out var body) ? body : throw new AssertionException("missing local body: " + row);
	private static int Count(JsonElement? row) => int.TryParse(Text(row, "count"), out var count) ? count : -1;
	private static int Number(JsonElement row, string key) => row.TryGetProperty(key, out var value) && value.TryGetInt32(out var number) ? number : -1;
	private static int Number(JsonElement? row, string key) => row is { } value ? Number(value, key) : -1;
	private static bool Flag(JsonElement row, string key) => row.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.True;
	private static bool Flag(JsonElement? row, string key) => row is { } value && Flag(value, key);
	private static string Text(JsonElement row, string key) => row.TryGetProperty(key, out var value) ? value.ToString() : string.Empty;
	private static string Text(JsonElement? row, string key) => row is { } value ? Text(value, key) : string.Empty;
	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
