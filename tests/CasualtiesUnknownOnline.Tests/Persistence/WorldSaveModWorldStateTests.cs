using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Persistence;

public class WorldSaveModWorldStateTests
{
	[Fact]
	public void SuccessfulCutAndContinue_PreservesStateForUnloadedMod()
	{
		var manifest = new ModManifest("test.garden", "Garden", "1.2.0", NetworkMode.Synchronized, null,
			ModPermission.WriteGameState);
		var firstStore = new ModWorldStateStore(NullLogger<ModWorldStateStore>.Instance);
		using var first = WorldSaveFixture.Create("mod-world-state-roundtrip", modWorldState: firstStore);
		Assert.True(first.Service.TryBeginRun(isTutorial: false));
		Assert.True(first.Kernel.TryStartRun(1001UL, WorldSaveCaptureTests.Run(layerIndex: 0), out _, out _));
		const ulong itemId = 73;
		const string itemDefinition = "test.seed";
		Assert.True(first.Kernel.TrySpawn(
			1001UL,
			new ItemIdentity(itemId, itemDefinition),
			ItemLocation.World(8f, 13f),
			new CharacterItemMsg { InstanceId = itemId, ItemId = itemDefinition },
			out _, out var rejection), $"{rejection}");
		Assert.True(firstStore.TrySetSchemaVersion(manifest, 4));
		Assert.True(firstStore.TrySet(manifest, "planted-count", ModValue.Integer(12)));
		Assert.True(firstStore.TrySetItemValue(manifest, itemId, "quality", ModValue.Integer(5)));

		Assert.True(first.Service.TryRequestCut(WorldCutReason.Command, out var refusal), refusal);
		var cut = Assert.IsType<WorldCutReport>(first.Service.TryCaptureArmedCut(null, frame: 0));
		Assert.True(cut.Captured, cut.Describe());
		Assert.True(first.Repository.Workspace.ReadLiveFile(first.WorldId, "mod-state/entries.json").Length > 0);

		var restoredStore = new ModWorldStateStore(NullLogger<ModWorldStateStore>.Instance);
		using var restarted = first.Restart("mod-world-state-roundtrip-restart", modWorldState: restoredStore);
		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);
		Assert.Equal(4, restoredStore.GetSchemaVersion(manifest.Id));
		Assert.True(restoredStore.TryGetValue(manifest.Id, "planted-count", out var restored));
		Assert.Equal(ModValue.Integer(12), restored);
		Assert.True(restoredStore.TryGetItemValue(manifest.Id, itemId, "quality", out var itemQuality));
		Assert.Equal(ModValue.Integer(5), itemQuality);

		var preservedRows = restoredStore.Capture(restarted.WorldId);
		Assert.Contains(preservedRows, row => row.ModId == manifest.Id && row.Scope == "world" && row.Key == "planted-count");
		Assert.Contains(preservedRows, row => row.ModId == manifest.Id && row.Scope == "item" && row.ItemInstanceId == itemId && row.Key == "quality");
	}
}
