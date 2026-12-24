using System.Linq;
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
		var authority = new ItemKernelAuthority(NullLogger<ItemKernelAuthority>.Instance);
		Assert.True(authority.TryStartRun(1UL, new RunState(1UL, [1, 2, 3, 4, 5, 6, 7, 8], 0, 0, 0, false), out _, out _));
		var checkpoint = authority.CreateCheckpoint();
		var test = SaveTestRepository.Create("cheat-permission-archive");
		var files = new WorldSnapshotEncoder(NullLogger<WorldSnapshotEncoder>.Instance)
			.Encode(new WorldSnapshotPayload(checkpoint, [], "round-trip", "command", "frame-end", Kind: WorldCutKind.MidRun, SessionCheatGrants: [3001UL, 1001UL, 3001UL]));

		Assert.Contains(files, file => file.Path == SaveArchiveFormat.CheatPermissionsFileName);
		var write = test.Repository.WriteSnapshot(
			test.WorldId,
			SaveTestData.Request(test.WorldId, WorldCutKind.MidRun, test.Now, WorldArchiveRoundTrip.MetaOf(checkpoint), [.. files]));
		Assert.True(write.Success, $"{write.Reason}: {write.Detail}");

		var options = new WorldLoadOptions { VerifyChecksums = true };
		var load = test.Repository.LoadSnapshot(test.WorldId, options);
		Assert.NotNull(load.Content);
		var decoder = new WorldSnapshotDecoder(load.Content!.Manifest, NullLogger<WorldSnapshotDecoder>.Instance);
		var (_, salvage) = test.Repository.ReadSalvage(load, decoder.DecodeEntry, options);
		Assert.True(salvage.IsClean, salvage.Report.Describe());

		var decoded = decoder.Finish();
		Assert.Equal([1001UL, 3001UL], decoded.UsableSessionCheatGrants.OrderBy(id => id));
	}
}
