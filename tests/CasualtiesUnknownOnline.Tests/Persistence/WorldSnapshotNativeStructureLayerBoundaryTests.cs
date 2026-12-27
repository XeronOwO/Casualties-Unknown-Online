using System;
using System.Linq;
using System.Text;
using CasualtiesUnknownOnline.Runtime.Persistence;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Persistence;

public sealed class WorldSnapshotNativeStructureLayerBoundaryTests
{
	[Fact]
	public void Decode_LayerEndManifest_WithPlacedNativeStructure_IsRefused()
	{
		var files = WorldSnapshotCodecTests.Encoder().Encode(
			WorldSnapshotCodecTests.Payload(WorldSnapshotCodecTests.StartedAuthority()));
		const string injectedRow = """[{"kind":"placed-native-structure","placedNativeStructure":{"structureId":"casualties_unknown:lifepod","originX":2,"originY":3,"creatorSteamId":1001}}]""";
		var withInjectedPlacement = files
			.Where(file => file.Path != SaveArchiveFormat.WorldEntitiesFileName)
			.Append(new SavePayloadFile(SaveArchiveFormat.WorldEntitiesFileName, Encoding.UTF8.GetBytes(injectedRow)))
			.ToArray();

		var (decode, _) = WorldSnapshotCodecTests.Decode(withInjectedPlacement, kind: WorldCutKind.LayerEnd);

		Assert.Null(decode.Checkpoint);
		Assert.Contains("layer-end cut", decode.Refusal, StringComparison.Ordinal);
		Assert.Contains("1 world-entity row", decode.Refusal, StringComparison.Ordinal);
	}
}
