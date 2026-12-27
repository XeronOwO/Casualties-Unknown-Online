using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Entities;
using CasualtiesUnknownOnline.GameState.Domains.Fluids;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Persistence;

/// <summary>
/// S2's payload contract: the kernel checkpoint becomes the archive's domain
/// files and comes back unchanged. Every file is an entry array (the shape the
/// reader decodes one entry at a time), a layer-end cut writes the two empty
/// world-diff files S3 will fill, and a snapshot without a readable run baseline
/// is refused rather than guessed.
/// </summary>
public class WorldSnapshotCodecTests
{
	private const ulong RunId = 42UL;

	private static readonly ActorId Host = new(1001);

	[Fact]
	public void Encode_WritesOneEntryArrayPerDomainFileAndTheCharacters()
	{
		var authority = StartedAuthority();
		Spawn(authority, 100, "bag", ItemLocation.Carried(Host));

		var files = Encoder().Encode(Payload(authority, ("steam-76561198000000001", Character(100, "bag"))));

		foreach (var expected in new[]
		{
			SaveArchiveFormat.RunFileName,
			SaveArchiveFormat.PlayersFileName,
			SaveArchiveFormat.ItemsFileName,
			SaveArchiveFormat.WorldEntitiesFileName,
			SaveArchiveFormat.EnemiesFileName,
			SaveArchiveFormat.FluidsFileName,
			SaveArchiveFormat.WorldBlocksFileName,
			SaveArchiveFormat.WorldTransientsFileName,
			SaveArchiveFormat.CharacterFilePath("steam-76561198000000001"),
		})
		{
			Assert.True(files.Any(candidate => candidate.Path == expected), $"missing {expected}; the encoder wrote {string.Join(", ", files.Select(file => file.Path))}");
			using var document = JsonDocument.Parse(Assert.Single(files, candidate => candidate.Path == expected).Content);
			Assert.Equal(JsonValueKind.Array, document.RootElement.ValueKind);
		}

		// A layer-end cut carries no in-layer fact: both world-diff files exist
		// empty so S3 can fill them without a schema change (§3.4), and its
		// world-rooted item rows are not written either — the record seeded above is
		// the carried one, which does cross the boundary.
		Assert.Empty(Entries(files, SaveArchiveFormat.WorldBlocksFileName));
		Assert.Empty(Entries(files, SaveArchiveFormat.WorldTransientsFileName));
		Assert.Single(Entries(files, SaveArchiveFormat.RunFileName));
		Assert.Empty(Entries(files, SaveArchiveFormat.WorldEntitiesFileName));
		Assert.Equal(9, files.Count);

		var item = Assert.Single(Entries(files, SaveArchiveFormat.ItemsFileName));
		Assert.Equal(100UL, item.GetProperty("identity").GetProperty("instanceId").GetUInt64());
		Assert.Equal((int)WireItemLocationKind.Carried, item.GetProperty("location").GetProperty("kind").GetInt32());
	}

	[Fact]
	public void EncodeThenDecode_RoundTripsEveryDomainAndTheCharacters()
	{
		var authority = StartedAuthority();
		Spawn(authority, 100, "bag", ItemLocation.World(1.5f, -2.25f));
		Assert.True(authority.TrySyncContainerFacts(
			Host.Value,
			new CharacterItemMsg
			{
				InstanceId = 100,
				ItemId = "bag",
				Condition = 0.75f,
				Contents = [new CharacterItemMsg { InstanceId = 101, ItemId = "water", Condition = 0.5f }],
			},
			out _,
			out _));
		authority.TryUpdatePlayerStatus(Host.Value, new PlayerState(Host.Value, false, false), out _, out _);
		authority.TryUpdateFluidRegion(Host.Value, new FluidRegionState(1, 2, 7, 1, 50), out _, out _);
		var opened = EntityPosition.FromPlacement(7.125f, 8.75f) with { PrefabId = "containercrate" };
		Assert.True(authority.TryRecordOpenedEntity(Host.Value, opened, out _, out _));
		Assert.True(authority.TryRecordOpenedEntity(Host.Value, new EntityPosition(7, 8)
		{ PrefabId = "containercrate", CreatorId = Host.Value, CreationSequence = 1 }, out _, out _));
		authority.TryUpsertEnemy(Host.Value, new EnemyState(default, "spider", 4f, false, false), out _, out _);

		var original = authority.CreateCheckpoint();
		var (decoded, salvage) = MidRunCodecRoundTrip(original, ("steam-76561198000000001", Character(100, "bag")));

		Assert.True(salvage.IsClean, salvage.Report.Describe());
		Assert.Equal(original.RunEpoch.Value, decoded.RunEpoch.Value);
		Assert.Equal(original.GlobalRevision, decoded.GlobalRevision);
		Assert.Equal(2, decoded.Items.Count);

		var child = decoded.Items.Single(item => item.Identity.InstanceId == 101);
		Assert.Equal(ItemLocationKind.Contained, child.Location.Kind);
		Assert.Equal(100UL, child.Location.ParentItemId);
		Assert.Equal(0.5f, child.Data.Condition);
		Assert.Equal(1.5f, decoded.Items.Single(item => item.Identity.InstanceId == 100).Location.X);

		var run = decoded.Run!;
		Assert.Equal(RunId, run.RunId);
		Assert.Equal([1, 2, 3], run.RandomState);
		Assert.Equal(2, run.BiomeDepth);
		Assert.Equal(42f, Assert.Single(run.RunSettings!).FloatValue);

		Assert.Equal(Host.Value, Assert.Single(decoded.Players!.Players).SteamId);
		Assert.Equal(7, Assert.Single(decoded.Fluids!.Regions).TotalAmount);
		Assert.Equal(opened, Assert.Single(decoded.WorldEntities!.OpenedEntities).Position);
		Assert.Equal("spider", Assert.Single(decoded.Enemies!.Enemies).PrefabId);
	}

	[Fact]
	public void ModWorldState_IsEncodedInTheWorldCutAndRestored()
	{
		var authority = StartedAuthority();
		Assert.True(ModValueCodec.TryEncode(ModValue.Text("north"), ModStatePolicy.MaxValueBytes, out var value, out var refusal), refusal);
		var rows = new[]
		{
			new SaveModWorldStateRow { ModId = "test.map", ModVersion = "1.0.0", ModSchemaVersion = 2, Scope = "metadata" },
			new SaveModWorldStateRow { ModId = "test.map", ModVersion = "1.0.0", ModSchemaVersion = 2, Scope = "world", Key = "zone", Value = value },
		};
		var files = Encoder().Encode(Payload(authority) with { ModWorldState = rows });

		Assert.Contains(files, file => file.Path == SaveArchiveFormat.ModWorldStateFileName);
		var (decode, salvage) = Decode(files);

		Assert.NotNull(decode.Checkpoint);
		Assert.True(salvage.IsClean, salvage.Report.Describe());
		Assert.Equal(2, decode.UsableModWorldState.Count);
		Assert.Equal("metadata", decode.UsableModWorldState[0].Scope);
		var restored = Assert.Single(decode.UsableModWorldState, row => row.Scope == "world");
		Assert.Equal("zone", restored.Key);
		Assert.True(ModValueCodec.TryDecode(restored.Value, ModStatePolicy.MaxValueBytes, out var decodedValue, out refusal), refusal);
		Assert.Equal(ModValue.Text("north"), decodedValue);
	}

	[Fact]
	public void ModWorldState_CorruptAndDuplicateRowsAreSkippedIndividually()
	{
		Assert.True(ModValueCodec.TryEncode(ModValue.Integer(7), ModStatePolicy.MaxValueBytes, out var value, out var refusal), refusal);
		var good = new SaveModWorldStateRow
		{
			ModId = "test.map",
			ModVersion = "1.0.0",
			ModSchemaVersion = 1,
			Scope = "world",
			Key = "kept",
			Value = value,
		};
		var badValue = new SaveModWorldStateRow
		{
			ModId = "test.map",
			ModVersion = "1.0.0",
			ModSchemaVersion = 1,
			Scope = "world",
			Key = "broken",
			Value = [0xff],
		};
		var duplicate = new SaveModWorldStateRow
		{
			ModId = "test.map",
			ModVersion = "1.0.0",
			ModSchemaVersion = 1,
			Scope = "world",
			Key = "kept",
			Value = value,
		};
		var files = new[]
		{
			SaveTestData.Payload(SaveArchiveFormat.RunFileName, RunEntry()),
			new SavePayloadFile(SaveArchiveFormat.ModWorldStateFileName, SaveArchiveJson.Serialize(new[] { good, badValue, duplicate })),
		};

		var (decode, salvage) = Decode(files);

		Assert.NotNull(decode.Checkpoint);
		Assert.False(salvage.IsClean, salvage.Report.Describe());
		Assert.Equal(2, salvage.SkippedEntries.Count);
		var restored = Assert.Single(decode.UsableModWorldState);
		Assert.Equal("kept", restored.Key);
	}

	[Fact]
	public void EncodeThenDecode_RoundTripsTheCharacters()
	{
		var authority = StartedAuthority();

		var (decoded, _) = CodecRoundTrip(authority.CreateCheckpoint(), ("steam-76561198000000001", Character(100, "bag")));

		// The character is a payload file of its own, keyed by the transport-scoped
		// player key: it must come back under the SAME key, with its items intact.
		var character = Assert.Single(RoundTripCharacters(authority.CreateCheckpoint(), ("steam-76561198000000001", Character(100, "bag"))));
		Assert.Equal("steam-76561198000000001", character.PlayerKey);
		Assert.Equal(100UL, Assert.Single(character.Character.Items).InstanceId);
		Assert.Equal(5, character.Character.SlotCount);
		Assert.Equal(RunId, decoded.Run!.RunId);
	}

	[Fact]
	public void Encode_FloatCondition_RoundTripsExactly()
	{
		var authority = StartedAuthority();
		Spawn(authority, 100, "bag", ItemLocation.World(0f, 0f), condition: 0.1f);

		var (decoded, _) = MidRunCodecRoundTrip(authority.CreateCheckpoint());

		// System.Text.Json writes the shortest round-trippable form, so an exact
		// comparison is the contract (§3.4), not an epsilon. A world item is an
		// in-layer row, so the cut that carries it is a mid-run one.
		Assert.Equal(0.1f, Assert.Single(decoded.Items).Data.Condition);
	}

	/// <summary>
	/// Row 5's byte comparability: the same checkpoint encoded twice produces the same files,
	/// path for path and byte for byte. The cut must not stamp the clock, a run id or a counter
	/// into a domain table — if it did, two saves of an unchanged world would differ and the
	/// row's own comparison (save → load → save → load leaves the tables stable) would be
	/// meaningless. The archive manifest's timestamp lives outside these files (§4).
	/// </summary>
	[Fact]
	public void Encode_Twice_ProducesTheSameBytesPerPath()
	{
		var authority = StartedAuthority();
		var payload = MidRunPayload(authority, ("steam-76561198000000001", Character(100, "bag")));

		var first = Encoder().Encode(payload);
		var second = Encoder().Encode(payload);

		Assert.Equal(first.Select(file => file.Path), second.Select(file => file.Path));
		Assert.Equal(first.Count, second.Count);
		for (var i = 0; i < first.Count; i++)
		{
			Assert.True(
				first[i].Content.SequenceEqual(second[i].Content),
				$"{first[i].Path} differs between two encodes of the same checkpoint");
		}
	}

	[Fact]
	public void Encode_WithoutARunBaseline_IsRefused()
	{
		var authority = new ItemKernelAuthority(NullLogger<ItemKernelAuthority>.Instance);

		var error = Assert.Throws<ArgumentException>(() => Encoder().Encode(Payload(authority)));

		Assert.Contains("run baseline", error.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void Decode_WithoutARunFile_RefusesTheWholeSnapshot()
	{
		// A snapshot whose run baseline cannot be read must be refused, never
		// silently regenerated into a layer it does not name (§6).
		var (decode, salvage) = Decode([
			SaveTestData.Payload(SaveArchiveFormat.ItemsFileName, "[{\"identity\":{\"instanceId\":1,\"definitionId\":\"stone\"},\"revision\":1,\"location\":{\"kind\":1},\"data\":{}}]"),
		]);

		Assert.Null(decode.Checkpoint);
		Assert.Contains("run baseline", decode.Refusal, StringComparison.Ordinal);

		// The decode pass itself was clean — the snapshot is refused because the RUN
		// BASELINE is missing, not because a row was salvaged away.
		Assert.True(salvage.IsClean, salvage.Report.Describe());
	}

	[Fact]
	public void Decode_RunBaselineWithoutGenerationState_IsRefused()
	{
		var (decode, salvage) = Decode([
			SaveTestData.Payload(SaveArchiveFormat.RunFileName, "[{\"kind\":\"run\",\"run\":{\"runId\":42,\"randomState\":\"\"}}]"),
		]);

		Assert.Null(decode.Checkpoint);
		Assert.Contains("random state", Assert.Single(salvage.SkippedEntries).Detail, StringComparison.Ordinal);
	}

	[Fact]
	public void Decode_RunRowWithoutATypedKind_SaysItIsTheOldFormatNotCorruption()
	{
		// The pre-S3.4 file was a bare WireRunState row. The reader must REFUSE it
		// (there is no baseline to restore into) and must say WHY, so a reader can
		// tell a format change from corruption.
		var (decode, salvage) = Decode([
			SaveTestData.Payload(SaveArchiveFormat.RunFileName, "[{\"runId\":42,\"randomState\":\"AQID\"}]"),
		]);

		Assert.Null(decode.Checkpoint);
		Assert.Contains(
			salvage.SkippedEntries,
			entry => entry.Detail.Contains("declares no kind", StringComparison.Ordinal));
	}

	[Theory]
	[InlineData("{\"savedRunTime\":12.5}")]
	[InlineData("{\"recipes\":[]}")]
	public void Decode_MalformedNativeRunFieldsRow_IsSkippedWhileTheBaselineApplies(string payload)
	{
		// §6: the row is salvaged by itself. An omitted `recipes` would deserialize
		// to an empty list, and writing that absolutely would re-lock every recipe
		// the player had unlocked — so the row is skipped by NAME, the baseline still
		// restores, and the decode reports that the snapshot carries no run fields
		// (which the restore then names to the player).
		var (decode, salvage) = Decode([
			SaveTestData.Payload(SaveArchiveFormat.RunFileName, RunFile(
				RunBaselineRow(),
				NativeRunFieldsRow(payload))),
		]);

		Assert.NotNull(decode.Checkpoint);
		Assert.Null(decode.NativeRunFields);
		Assert.Contains(
			salvage.SkippedEntries,
			entry => entry.Detail.Contains("native-run-fields", StringComparison.Ordinal));
	}

	[Fact]
	public void Decode_NativeRunFieldsRow_RoundTripsTheClockAndTheUnlocks()
	{
		var (decode, _) = Decode([
			SaveTestData.Payload(SaveArchiveFormat.RunFileName, RunFile(
				RunBaselineRow(),
				NativeRunFieldsRow("{\"savedRunTime\":42.5,\"recipes\":[{\"index\":3,\"madeBefore\":true,\"intValue\":7,\"specialKnown\":true,\"sharedKnown\":true}]}"))),
		]);

		var fields = Assert.IsType<SaveNativeRunFields>(decode.NativeRunFields);
		Assert.Equal(42.5f, fields.SavedRunTime);
		var recipe = Assert.Single(fields.Recipes);
		Assert.Equal(3, recipe.Index);
		Assert.True(recipe.MadeBefore);
		Assert.Equal(7, recipe.IntValue);
		Assert.True(recipe.SpecialKnown);
		Assert.True(recipe.SharedKnown);
	}

	[Fact]
	public void Decode_NativeRunFieldsRow_CarriesTheLayerTimerWhenTheRowHasOne()
	{
		var (decode, _) = Decode([
			SaveTestData.Payload(SaveArchiveFormat.RunFileName, RunFile(
				RunBaselineRow(),
				NativeRunFieldsRow("{\"savedRunTime\":42.5,\"layerTimeSpent\":411.5,\"recipes\":[]}"))),
		]);

		var fields = Assert.IsType<SaveNativeRunFields>(decode.NativeRunFields);
		Assert.True(fields.LayerTimeSpent == 411.5f, $"the layer timer must round-trip, got {fields.LayerTimeSpent}");
	}

	[Fact]
	public void Decode_NativeRunFieldsRow_WithoutALayerTimer_KeepsTheAbsence()
	{
		// The property is optional by design: a layer-end cut and an archive written before
		// the value existed both carry none. Reading that as 0 would restart a timer whose
		// real value nobody recorded, so the absence stays an absence.
		var (decode, _) = Decode([
			SaveTestData.Payload(SaveArchiveFormat.RunFileName, RunFile(
				RunBaselineRow(),
				NativeRunFieldsRow("{\"savedRunTime\":12.5,\"recipes\":[]}"))),
		]);

		var fields = Assert.IsType<SaveNativeRunFields>(decode.NativeRunFields);
		Assert.Null(fields.LayerTimeSpent);
	}

	[Fact]
	public void Decode_UnknownDomainFiles_AreReportedNotGuessed()
	{
		var (decode, salvage) = Decode([
			SaveTestData.Payload(SaveArchiveFormat.RunFileName, RunEntry()),
			SaveTestData.Payload("a-later-stages-domain.json", "[{\"schemaVersion\":1}]"),
		]);

		Assert.NotNull(decode.Checkpoint);
		Assert.Contains("a-later-stages-domain.json", salvage.Report.Describe(), StringComparison.Ordinal);
	}

	[Fact]
	public void Decode_MalformedItemEntry_IsSkippedWhileTheOthersApply()
	{
		// §6: an unmaterializable entry is skipped by itself. The item mapping runs
		// PER ENTRY (the wire→kernel conversion is where a bad row is rejected), so
		// the valid item of the same file still applies instead of the whole domain
		// — or the whole continue — failing.
		var authority = StartedAuthority();
		Spawn(authority, 100, "bag", ItemLocation.World(1, 2));
		var files = Encoder().Encode(MidRunPayload(authority));
		var items = Assert.Single(files, file => file.Path == SaveArchiveFormat.ItemsFileName).Content;

		// Rebuild the file from its own decoded first row plus one unrepresentable
		// row (location kind 99 is not a kernel location): the valid row must still
		// apply while the broken one is skipped.
		using var document = JsonDocument.Parse(items);
		var validRow = document.RootElement.EnumerateArray().Single().GetRawText();
		var broken = "[" + validRow + ",\r\n  {\"identity\":{\"instanceId\":900,\"definitionId\":\"broken\"},\"revision\":1,\"location\":{\"kind\":99},\"data\":{}}\r\n]";
		var patched = files.Where(file => file.Path != SaveArchiveFormat.ItemsFileName)
			.Append(new SavePayloadFile(SaveArchiveFormat.ItemsFileName, Encoding.UTF8.GetBytes(broken))).ToList();

		var (decode, salvage) = Decode(patched, RunId, WorldCutKind.MidRun);

		Assert.NotNull(decode.Checkpoint);
		Assert.True(decode.Checkpoint!.Items.Count == 1, "items were: " + string.Join(", ", decode.Checkpoint.Items.Select(item => item.Identity.InstanceId)) + " | salvage: " + salvage.Report.Describe());
		Assert.Equal(100UL, Assert.Single(decode.Checkpoint.Items).Identity.InstanceId);
		Assert.False(salvage.IsClean, salvage.Report.Describe());
		Assert.Contains(salvage.SkippedEntries, entry => entry.Id.Contains("broken", StringComparison.Ordinal));
	}

	[Fact]
	public void MidRunCut_RetainsStockMountHealthAndOmitsRuntimeBuildingHealth()
	{
		var authority = StartedAuthority();
		var mount = EntityPosition.FromPlacement(7.375f, 8.125f) with { PrefabId = "fan" };
		var runtime = new EntityPosition(7, 8) { PrefabId = "fan", CreatorId = Host.Value, CreationSequence = 9 };
		Assert.True(authority.TryRecordBuildingEntityHealth(Host.Value, mount, 37f, out _, out _));
		Assert.True(authority.TryRecordBuildingEntityHealth(Host.Value, runtime, 89f, out _, out _));

		var (decoded, salvage) = MidRunCodecRoundTrip(authority.CreateCheckpoint());

		Assert.True(salvage.IsClean, salvage.Report.Describe());
		var health = Assert.Single(decoded.WorldEntities!.BuildingHealth);
		Assert.Equal(mount, health.Position);
		Assert.Equal(37f, health.Health);
	}

	[Fact]
	public void Encode_WithUnpersistedRandomStreams_RefusesTheCut()
	{
		var authority = StartedAuthority();
		var checkpoint = authority.CreateCheckpoint() with { RandomStreams = [new RandomStreamState("world", "seed", [1UL])] };

		// S2 has no file for the RNG streams: writing the cut anyway would drop them
		// and a restore would regenerate a different world, so the cut is refused
		// instead of silently lossy (§6).
		var error = Assert.Throws<NotSupportedException>(() => Encoder().Encode(new WorldSnapshotPayload(checkpoint, [], "Test World", "layer-advance", "layer-boundary")));
		Assert.Contains("random stream", error.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void CharacterPathHelpers_RecogniseOnlyTheCharactersFolder()
	{
		var path = SaveArchiveFormat.CharacterFilePath("steam-76561198000000001");

		Assert.Equal("characters/steam-76561198000000001.json", path);
		Assert.True(SaveArchiveFormat.IsCharacterPath(path));
		Assert.Equal("steam-76561198000000001", SaveArchiveFormat.PlayerKeyOfCharacterPath(path));
		Assert.False(SaveArchiveFormat.IsCharacterPath(SaveArchiveFormat.ItemsFileName));
		Assert.False(SaveArchiveFormat.IsCharacterPath("characters/not-a-json"));
		Assert.Equal(string.Empty, SaveArchiveFormat.PlayerKeyOfCharacterPath(SaveArchiveFormat.ItemsFileName));
	}

	// ---- helpers ----

	internal static WorldSnapshotEncoder Encoder() => new(NullLogger<WorldSnapshotEncoder>.Instance);

	internal static ItemKernelAuthority StartedAuthority(ulong runId = RunId)
	{
		var authority = new ItemKernelAuthority(NullLogger<ItemKernelAuthority>.Instance);
		Assert.True(authority.TryStartRun(
			Host.Value,
			new RunState(runId, [1, 2, 3], 0, 2, 10, false, [new RunSetting("speed", RunSettingKind.Float, FloatValue: 42f)]),
			out _,
			out _));
		return authority;
	}

	/// <summary>
	/// The layer-end payload (the S2 continue shape) built from this authority's kernel.
	/// A test that carries IN-LAYER rows — a world item, a container tree — asks for
	/// <see cref="MidRunPayload"/> instead: a layer-end cut names the layer being
	/// replaced, so neither its world-fact files nor its world-rooted item rows are
	/// written for one (§3.4).
	/// </summary>
	internal static WorldSnapshotPayload Payload(ItemKernelAuthority authority, params (string Key, CharacterDataMsg Character)[] characters) =>
		CutPayload(authority.CreateCheckpoint(), WorldCutKind.LayerEnd, characters);

	/// <summary>The MID-RUN payload: the kind whose in-layer rows ARE the archive's content.</summary>
	internal static WorldSnapshotPayload MidRunPayload(ItemKernelAuthority authority, params (string Key, CharacterDataMsg Character)[] characters) =>
		CutPayload(authority.CreateCheckpoint(), WorldCutKind.MidRun, characters);

	private static WorldSnapshotPayload CutPayload(
		GameCheckpoint checkpoint,
		WorldCutKind kind,
		(string Key, CharacterDataMsg Character)[] characters) =>
		new(
			checkpoint,
			[.. characters.Select(entry => new SavedCharacter(entry.Key, entry.Character))],
			"Test World",
			kind == WorldCutKind.LayerEnd ? "layer-advance" : "command",
			kind == WorldCutKind.LayerEnd ? "layer-boundary" : "frame-end",
			Kind: kind);

	internal static void Spawn(ItemKernelAuthority authority, ulong instanceId, string definitionId, ItemLocation location, float condition = 1f) =>
		Assert.True(authority.TrySpawn(
			Host.Value,
			new ItemIdentity(instanceId, definitionId),
			location,
			new CharacterItemMsg { InstanceId = instanceId, ItemId = definitionId, Condition = condition },
			out _,
			out _));

	internal static CharacterDataMsg Character(ulong instanceId, string definitionId) =>
		new() { Items = [new CharacterItemMsg { InstanceId = instanceId, ItemId = definitionId }], SlotCount = 5 };

	/// <summary>Decodes the same payload and returns the characters the decoder produced (the file set is per player key).</summary>
	internal static IReadOnlyList<SavedCharacter> RoundTripCharacters(GameCheckpoint checkpoint, params (string Key, CharacterDataMsg Character)[] characters)
	{
		var (decode, _) = Decode(
			Encoder().Encode(CutPayload(checkpoint, WorldCutKind.LayerEnd, characters)),
			checkpoint.RunEpoch.Value);
		Assert.NotNull(decode.Checkpoint);
		return decode.UsableCharacters;
	}

	internal static (GameCheckpoint Decoded, SalvageResult Salvage) CodecRoundTrip(
		GameCheckpoint checkpoint,
		params (string Key, CharacterDataMsg Character)[] characters) =>
		RoundTrip(checkpoint, WorldCutKind.LayerEnd, characters);

	/// <summary>The mid-run round trip: the shape that carries the world items and container trees.</summary>
	internal static (GameCheckpoint Decoded, SalvageResult Salvage) MidRunCodecRoundTrip(
		GameCheckpoint checkpoint,
		params (string Key, CharacterDataMsg Character)[] characters) =>
		RoundTrip(checkpoint, WorldCutKind.MidRun, characters);

	private static (GameCheckpoint Decoded, SalvageResult Salvage) RoundTrip(
		GameCheckpoint checkpoint,
		WorldCutKind kind,
		(string Key, CharacterDataMsg Character)[] characters)
	{
		var (decode, salvage) = Decode(Encoder().Encode(CutPayload(checkpoint, kind, characters)), checkpoint.RunEpoch.Value, kind,
			checked((long)checkpoint.GlobalRevision));
		Assert.NotNull(decode.Checkpoint);
		return (decode.Checkpoint!, salvage);
	}

	/// <summary>Writes the files through the real writer and decodes them back through the real reader.</summary>
	internal static (WorldSnapshotDecode Decode, SalvageResult Salvage) Decode(
		IReadOnlyList<SavePayloadFile> files,
		ulong runEpoch = RunId,
		WorldCutKind kind = WorldCutKind.LayerEnd,
		long globalRevision = 7)
	{
		var test = SaveTestRepository.Create("codec");
		var meta = SaveTestData.Meta(runEpoch: runEpoch.ToString(CultureInfo.InvariantCulture), globalRevision: globalRevision);
		var write = test.Repository.WriteSnapshot(test.WorldId, SaveTestData.Request(test.WorldId, kind, test.Now, meta, [.. files]));
		Assert.True(write.Success, $"{write.Reason}: {write.Detail}");

		var options = new WorldLoadOptions { VerifyChecksums = true };
		var load = test.Repository.LoadSnapshot(test.WorldId, options);
		Assert.True(load.Loaded, load.Summary);

		var decoder = new WorldSnapshotDecoder(load.Content!.Manifest, NullLogger<WorldSnapshotDecoder>.Instance);
		var (_, salvage) = test.Repository.ReadSalvage(load, decoder.DecodeEntry, options);
		return (decoder.Finish(), salvage);
	}

	/// <summary>A run baseline entry the manifest's run epoch can agree with.</summary>
	internal static string RunEntry() => RunFile(RunBaselineRow());

	/// <summary>The kernel baseline row on its own (a <c>run.json</c> file combines it with the other rows).</summary>
	internal static string RunBaselineRow() =>
		"{\"kind\":\"run\",\"run\":{\"runId\":42,\"randomState\":\"AQID\",\"biomeOverride\":0,\"biomeDepth\":2,\"totalTraveled\":10,\"loadedRun\":false,\"layerIndex\":0}}";

	/// <summary>One <c>run.json</c> file from its rows: the file is one array, and a path may not appear twice.</summary>
	internal static string RunFile(params string[] rows) => "[" + string.Join(",", rows) + "]";

	/// <summary>The native run-field row (<c>nativeRunFields</c> payload verbatim, so a test can write a malformed one).</summary>
	internal static string NativeRunFieldsRow(string payload) => "{\"kind\":\"native-run-fields\",\"nativeRunFields\":" + payload + "}";

	private static JsonElement[] Entries(IReadOnlyList<SavePayloadFile> files, string path)
	{
		using var document = JsonDocument.Parse(Assert.Single(files, file => file.Path == path).Content);
		return [.. document.RootElement.EnumerateArray().Select(element => element.Clone())];
	}
}
