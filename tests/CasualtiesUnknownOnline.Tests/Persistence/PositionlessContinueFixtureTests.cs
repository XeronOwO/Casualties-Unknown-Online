using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using CasualtiesUnknownOnline.Acceptance;
using CasualtiesUnknownOnline.Runtime.Persistence;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Persistence;

public class PositionlessContinueFixtureTests
{
	[Fact]
	public void NewTargetKeepsTheSourceAndBothOwners()
	{
		var setup = SaveTestRepository.Create("positionless-copy");
		var repository = setup.Repository;
		var source = WriteCut(setup, guest: 37);
		var original = File.ReadAllBytes(source.FullPath);
		var other = repository.CreateWorld("Another run");
		Assert.True(other.Success);

		var id = PositionlessContinueFixture.Copy(repository, setup.WorldId, source.FileName);

		Assert.NotEqual(setup.WorldId, id);
		Assert.NotEqual(other.WorldId, id);
		Assert.Equal(original, File.ReadAllBytes(source.FullPath));
		Assert.Equal(id, repository.LastOpenedWorldId);
		var loaded = repository.LoadSnapshot(id, new WorldLoadOptions { VerifyChecksums = true, RepairMode = false });
		Assert.True(loaded.Loaded, loaded.Summary);
		Assert.Equal(WorldCutKind.LayerEnd, loaded.Content!.Manifest.Kind);
		Assert.Equal(9, loaded.Content.Manifest.LayerIndex);
		var records = loaded.Content.Files.Where(file => file.Path.StartsWith("characters/", StringComparison.Ordinal));
		var owners = records.Select(file =>
		{
			using var parsed = JsonDocument.Parse(file.Bytes);
			var row = parsed.RootElement.ValueKind == JsonValueKind.Array ? parsed.RootElement[0] : parsed.RootElement;
			Assert.Equal(JsonValueKind.Null, row.GetProperty("position").ValueKind);
			return row.GetProperty("ownerPeerId").GetUInt64();
		});
		Assert.Equal(new ulong[] { 1, 37 }, owners.Order());
		Assert.Equal(SaveTestData.RunPayload("original").Content, loaded.Content.Files.Single(file => file.Path == "run.json").Bytes);
	}

	[Fact]
	public void ARepeatedOwnerCannotCreateANewWorld()
	{
		var setup = SaveTestRepository.Create("positionless-duplicate");
		var source = WriteCut(setup, guest: 1);
		Assert.Throws<InvalidDataException>(() => PositionlessContinueFixture.Copy(setup.Repository, setup.WorldId, source.FileName));
		Assert.Single(setup.Repository.ListWorlds());
	}

	private static WorldBackup WriteCut(SaveTestRepository setup, int guest)
	{
		var meta = new SaveManifestMeta { LayerIndex = 9, PlayerCount = 2, RunEpoch = "10" };
		var request = SaveTestData.Request(setup.WorldId, WorldCutKind.LayerEnd, setup.Now, meta,
			SaveTestData.RunPayload("original"),
			SaveTestData.Payload("characters/host.json", """[{"ownerPeerId":1,"character":3,"position":{"x":7}}]"""),
			SaveTestData.Payload("characters/guest.json", $$"""{"ownerPeerId":{{guest}},"character":2,"position":[3,4]}"""));
		var write = setup.Repository.WriteSnapshot(setup.WorldId, request);
		Assert.True(write.Success, write.Detail);
		return Assert.Single(setup.Repository.ListBackups(setup.WorldId));
	}
}
