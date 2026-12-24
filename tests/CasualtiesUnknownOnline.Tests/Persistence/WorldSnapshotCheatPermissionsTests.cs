using System.Linq;
using System.Text;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Persistence;

public class WorldSnapshotCheatPermissionsTests
{
	[Fact]
	public void SessionGrants_AreWrittenAndDecodedAsASeparateArchiveEntry()
	{
		var decoded = RoundTrip(null, expectClean: true);
		Assert.Equal([1001UL, 3001UL], decoded.UsableSessionCheatGrants.OrderBy(id => id));
	}

	[Theory]
	[InlineData("""[{"schemaVersion":1,"grantedSteamIds":[]},{"schemaVersion":1,"grantedSteamIds":[3001]}]""")]
	[InlineData("""[{"schemaVersion":1,"grantedSteamIds":[1001]},{"schemaVersion":1,"grantedSteamIds":[3001]}]""")]
	[InlineData("""[{"schemaVersion":1,"grantedSteamIds":null}]""")]
	[InlineData("""[{"schemaVersion":1,"grantedSteamIds":[0]},{"schemaVersion":1,"grantedSteamIds":[3001]}]""")]
	public void MalformedOrDuplicateRowsKeepTheWorldButGrantNobody(string json)
	{
		var decoded = RoundTrip(json, expectClean: false);
		Assert.NotNull(decoded.Checkpoint);
		Assert.Empty(decoded.UsableSessionCheatGrants);
	}

	private static WorldSnapshotDecode RoundTrip(string? overrideRows, bool expectClean)
	{
		var authority = new ItemKernelAuthority(NullLogger<ItemKernelAuthority>.Instance);
		Assert.True(authority.TryStartRun(1UL, new RunState(1UL, [1, 2, 3, 4, 5, 6, 7, 8], 0, 0, 0, false), out _, out _));
		var checkpoint = authority.CreateCheckpoint();
		var test = SaveTestRepository.Create("cheat-permission-archive");
		var files = new WorldSnapshotEncoder(NullLogger<WorldSnapshotEncoder>.Instance)
			.Encode(new WorldSnapshotPayload(checkpoint, [], "round-trip", "command", "frame-end", Kind: WorldCutKind.MidRun, SessionCheatGrants: [3001UL, 1001UL, 3001UL]));

		Assert.Contains(files, file => file.Path == SaveArchiveFormat.CheatPermissionsFileName);
		if (overrideRows is not null)
		{
			files = files.Select(file => file.Path == SaveArchiveFormat.CheatPermissionsFileName
				? new SavePayloadFile(file.Path, Encoding.UTF8.GetBytes(overrideRows))
				: file).ToArray();
		}

		var write = test.Repository.WriteSnapshot(
			test.WorldId,
			SaveTestData.Request(test.WorldId, WorldCutKind.MidRun, test.Now, WorldArchiveRoundTrip.MetaOf(checkpoint), [.. files]));
		Assert.True(write.Success, $"{write.Reason}: {write.Detail}");

		var options = new WorldLoadOptions { VerifyChecksums = true };
		var load = test.Repository.LoadSnapshot(test.WorldId, options);
		Assert.NotNull(load.Content);
		var decoder = new WorldSnapshotDecoder(load.Content!.Manifest, NullLogger<WorldSnapshotDecoder>.Instance);
		var (_, salvage) = test.Repository.ReadSalvage(load, decoder.DecodeEntry, options);
		Assert.True(salvage.IsClean == expectClean, salvage.Report.Describe());
		return decoder.Finish();
	}
}
