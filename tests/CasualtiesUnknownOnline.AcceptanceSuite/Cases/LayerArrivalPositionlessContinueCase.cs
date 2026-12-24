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
		var path = await PrepareFixtureAsync(context, token).ConfigureAwait(false);
		var archive = ValidateFixture(path);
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

		var restored = await SaveContinueCycle.ContinueOnlyAsync(context, token).ConfigureAwait(false);
		context.Note(restored);
		Require(restored.Contains("Continue restored world " + archive.WorldId + ":", StringComparison.Ordinal),
			"Continue selected another world: " + restored);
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

	private static async Task<string> PrepareFixtureAsync(CaseContext context, CancellationToken token)
	{
		var root = context.SaveRoot ?? throw new AssertionException("the positionless Continue case needs isolated saves");
		var worlds = Directory.GetDirectories(root);
		var existing = worlds.Select(path => Path.Combine(path, "live.cuoz")).Where(File.Exists).ToArray();
		if (existing.Length == 1 && IsTenthLayerCut(existing[0], requirePositionless: true))
		{
			return existing[0];
		}

		// The full batch has already advanced a pair to this layer. A focused run can start empty.
		var source = SelectSource(root);
		if (source == null)
		{
			context.Note("no paired layer-end cut yet, advancing the two characters to depth 9");
			await new LayerArrivalCharacterClearanceCase().RunAsync(context, token).ConfigureAwait(false);
			source = SelectSource(root) ?? throw new AssertionException("the fresh pair produced no paired layer-end cut at depth 9");
		}

		var world = new FileInfo(source).Directory!.Parent!.Name;
		var before = await File.ReadAllBytesAsync(source, token).ConfigureAwait(false);
		var copy = await context.RecipeAsync("positionless-continue", token, ("world", world), ("backup", Path.GetFileName(source))).ConfigureAwait(false);
		var id = Text(copy, "world");
		Require(Flag(copy, "ok") && id.Length > 0 && id != world && Path.GetFileName(id) == id, "copy refused: " + copy);
		var after = await File.ReadAllBytesAsync(source, token).ConfigureAwait(false);
		Require(before.SequenceEqual(after), "creating the positionless copy changed the original backup");
		context.Note($"kept {world}/{Path.GetFileName(source)} unchanged ({before.Length} bytes), selected copy {id}");
		return Path.Combine(root, id, "live.cuoz");
	}

	private static string? SelectSource(string root) =>
		Directory.EnumerateDirectories(root)
			.Select(directory => Path.Combine(directory, "backups"))
			.Where(Directory.Exists)
			.SelectMany(directory => Directory.EnumerateFiles(directory, "layer-end-*.cuoz"))
			.OrderByDescending(File.GetLastWriteTimeUtc)
			.FirstOrDefault(path => IsTenthLayerCut(path, requirePositionless: false));

	private static bool IsTenthLayerCut(string path, bool requirePositionless)
	{
		using var archive = ZipFile.OpenRead(path);
		using var manifest = JsonDocument.Parse(archive.GetEntry("manifest.json")!.Open());
		if (Text(manifest.RootElement, "kind") != "layer-end" || Number(manifest.RootElement, "layerIndex") != RestoredDepth)
		{
			return false;
		}

		var records = CharacterEntries(archive);
		return records.Length == 2 && (!requirePositionless || records.All(entry =>
		{
			using var data = JsonDocument.Parse(entry.Open());
			var row = data.RootElement.ValueKind == JsonValueKind.Array ? data.RootElement[0] : data.RootElement;
			return row.TryGetProperty("position", out var pos) && pos.ValueKind == JsonValueKind.Null;
		}));
	}

	private static ZipArchiveEntry[] CharacterEntries(ZipArchive archive) =>
		[.. archive.Entries.Where(entry => entry.FullName.StartsWith("characters/", StringComparison.Ordinal)
			&& entry.FullName.EndsWith(".json", StringComparison.Ordinal))];

	private static (string Path, string WorldId, int LayerIndex, int Characters, string GuestId) ValidateFixture(string path)
	{
		using var archive = ZipFile.OpenRead(path);
		using var manifest = JsonDocument.Parse(archive.GetEntry("manifest.json")?.Open()
			?? throw new AssertionException("the positionless fixture has no manifest"));
		var rootElement = manifest.RootElement;
		Require(Text(rootElement, "worldId") == new FileInfo(path).Directory!.Name && Text(rootElement, "kind") == "layer-end"
			&& Number(rootElement, "layerIndex") == RestoredDepth, "the fixture is not the expected depth-9 layer-end archive: " + rootElement);
		var characterEntries = CharacterEntries(archive);
		Require(characterEntries.Length == 2, "the fixture must contain exactly two character records");
		var owners = new HashSet<ulong>();
		foreach (var entry in characterEntries)
		{
			using var character = JsonDocument.Parse(entry.Open());
			var row = character.RootElement.ValueKind == JsonValueKind.Array ? character.RootElement[0] : character.RootElement;
			Require(row.ValueKind == JsonValueKind.Object && row.TryGetProperty("position", out var position) && position.ValueKind == JsonValueKind.Null,
				"the fixture character still has a saved position: " + entry.FullName);
			var owner = row.GetProperty("ownerPeerId").GetUInt64();
			Require(owner != 0 && owners.Add(owner), "invalid or duplicate character owner in the fixture");
		}
		Require(owners.Remove(1), "the fixture has no direct host");
		var guestId = owners.Single().ToString(CultureInfo.InvariantCulture);

		return (path, Text(rootElement, "worldId"), Number(rootElement, "layerIndex"), characterEntries.Length, guestId);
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
