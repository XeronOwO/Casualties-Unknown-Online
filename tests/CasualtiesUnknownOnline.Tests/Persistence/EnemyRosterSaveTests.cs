using System.Linq;
using System.Text;
using System.Text.Json;
using CasualtiesUnknownOnline.GameState.Domains.Entities;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Persistence;

public sealed class EnemyRosterSaveTests
{
	private static readonly NetworkEntityId Survivor = new(9, 1, 0);
	private static readonly NetworkEntityId Removed = new(9, 2, 0);
	private static readonly NetworkEntityId Spawned = new(9, 3, 0);

	[Fact]
	public void Overkill_PublishesZeroOnceWhileTheCorpseStillExists()
	{
		var audit = new WorldRestoreAudit();
		var roster = new EnemyRosterPersistence(audit);
		using var fixture = Started(roster, audit);
		var projection = new EnemyKernelProjection(fixture.Kernel, fixture.Session, roster);
		var body = Body(Survivor, 23, runtime: false);
		projection.Sync([body]);
		var changes = 0;
		fixture.Kernel.BatchCommitted += _ => changes++;
		for (var frame = 0; frame < 120; frame++)
		{
			body.Health = -10 - frame;
			projection.Sync([body]);
		}

		Assert.Equal(0f, Assert.Single(fixture.Kernel.QueryEnemies()!.Enemies).Health);
		Assert.Empty(fixture.Kernel.QueryEnemies()!.Removed);
		Assert.Equal(0f, body.ToEnemyStateMsg().Health);
		Assert.Equal(1, changes);
		roster.Publish([body]);
		Save(fixture);
		Assert.True(fixture.Service.TryContinue(out var outcome), outcome.Summary);
		roster.BeginGeneration();
		var saved = Assert.IsType<EnemyRosterPersistence.RestoreRoster>(roster.TakeEntering());
		var retained = Assert.Single(saved.Entries);
		Assert.Equal(ToKey(Survivor), retained.State.EntityId);
		Assert.Equal(0f, retained.State.Health);
		Assert.Empty(fixture.Kernel.QueryEnemies()!.Removed);

		// The first capture of the loaded body must not write another zero.
		var restored = Body(Survivor, retained.State.Health, runtime: false);
		changes = 0;
		projection.Sync([restored]);
		Assert.Equal(0, changes);
		projection.Sync([]);
		projection.Sync([]);
		Assert.Equal(1, changes);
		Assert.Equal(ToKey(Survivor), Assert.Single(fixture.Kernel.QueryEnemies()!.Removed));
		roster.Publish([]);
		Save(fixture);
		Assert.True(fixture.Service.TryContinue(out outcome), outcome.Summary);
		roster.BeginGeneration();
		Assert.Empty(Assert.IsType<EnemyRosterPersistence.RestoreRoster>(roster.TakeEntering()).Entries);
		Assert.Equal(ToKey(Survivor), Assert.Single(fixture.Kernel.QueryEnemies()!.Removed));
	}

	[Fact]
	public void MidRunContinueTwice_RetainsLiveIdsHealthPositionsAndOnlyTheRealRemoval()
	{
		var audit = new WorldRestoreAudit();
		var roster = new EnemyRosterPersistence(audit);
		using var fixture = Started(roster, audit);
		var projection = new EnemyKernelProjection(fixture.Kernel, fixture.Session, roster);
		var survivor = Body(Survivor, 23, runtime: false);
		var spawned = Body(Spawned, 37, runtime: true);
		projection.Sync([survivor, Body(Removed, 100, runtime: false), spawned]);
		projection.Sync([survivor, spawned]);
		roster.Publish([survivor, spawned]);
		Save(fixture);

		for (var entry = 0; entry < 2; entry++)
		{
			Assert.True(fixture.Service.TryContinue(out var outcome), outcome.Summary);
			Assert.Contains(WorldRestoreHalf.Enemies, audit.ExpectedHalves);
			Assert.Null(roster.TakeEntering());
			roster.BeginGeneration();
			var saved = Assert.IsType<EnemyRosterPersistence.RestoreRoster>(roster.TakeEntering());
			Assert.Null(roster.TakeEntering());
			Assert.Collection(saved.Entries,
				row => AssertPlacement(row, survivor),
				row => AssertPlacement(row, spawned));

			projection.Sync([survivor, spawned]);
			Assert.Equal(ToKey(Removed), Assert.Single(fixture.Kernel.QueryEnemies()!.Removed));
			Assert.Equal(2, fixture.Kernel.QueryEnemies()!.Enemies.Count);
			roster.Publish([survivor, spawned]);
			Save(fixture);
		}
	}

	[Fact]
	public void LegacyCut_RegeneratesWithoutTombstoningTheSavedLiveIds()
	{
		var audit = new WorldRestoreAudit();
		var roster = new EnemyRosterPersistence(audit);
		using var fixture = Started(roster, audit);
		var projection = new EnemyKernelProjection(fixture.Kernel, fixture.Session, roster);
		projection.Sync([Body(Survivor, 23, runtime: false), Body(Removed, 100, runtime: false)]);
		projection.Sync([Body(Survivor, 23, runtime: false)]);
		Save(fixture);

		Assert.True(fixture.Service.TryContinue(out var outcome), outcome.Summary);
		Assert.Contains("no complete enemy placement roster", outcome.Summary);
		roster.BeginGeneration();
		Assert.Null(roster.TakeEntering());
		Assert.Empty(fixture.Kernel.QueryEnemies()!.Enemies);
		Assert.Equal(ToKey(Removed), Assert.Single(fixture.Kernel.QueryEnemies()!.Removed));
	}

	[Fact]
	public void EmptyPublishedRoster_IsDistinguishedFromAnUnavailableRoster()
	{
		var audit = new WorldRestoreAudit();
		var roster = new EnemyRosterPersistence(audit);
		using var fixture = Started(roster, audit);
		roster.Publish([]);
		Save(fixture);

		Assert.True(fixture.Service.TryContinue(out var outcome), outcome.Summary);
		roster.BeginGeneration();
		Assert.Empty(Assert.IsType<EnemyRosterPersistence.RestoreRoster>(roster.TakeEntering()).Entries);
	}

	[Fact]
	public void MissingPlacement_DoesNotTurnAPartialArchiveIntoAnAuthoritativeEmptyRoster()
	{
		var rows = """
			[
			  { "kind": "roster", "rosterCount": 1 },
			  { "kind": "enemy", "enemy": { "entityId": { "epoch": 9, "counter": 1, "generation": 0 }, "prefabId": "shadecrawler", "health": 23 } }
			]
			""";
		var (decoded, _) = WorldSnapshotCodecTests.Decode(
			[
				new SavePayloadFile(SaveArchiveFormat.RunFileName, Encoding.UTF8.GetBytes(WorldSnapshotCodecTests.RunEntry())),
				new SavePayloadFile(SaveArchiveFormat.EnemiesFileName, Encoding.UTF8.GetBytes(rows)),
			],
			kind: WorldCutKind.MidRun);
		Assert.NotNull(decoded.Checkpoint);
		Assert.Equal(ToKey(Survivor), Assert.Single(decoded.Checkpoint.Enemies!.Enemies).EntityId);
		Assert.Null(decoded.EnemyPlacements);
	}

	[Fact]
	public void AllocationInARestoredEpochSkipsLiveAndTerminalIds()
	{
		var ids = new EnemyIdAllocator();
		ids.Start(Survivor.Epoch);
		ids.Reserve(new EnemyStateTable([new EnemyState(ToKey(Survivor), "shadecrawler", 23, false, false)], [ToKey(Removed)]));
		Assert.Equal(Spawned, ids.Allocate());
	}

	[Fact]
	public void UnplacedSavedBody_RemainsInTheNextCutWithoutBecomingARemoval()
	{
		var audit = new WorldRestoreAudit();
		var roster = new EnemyRosterPersistence(audit);
		using var fixture = Started(roster, audit);
		var projection = new EnemyKernelProjection(fixture.Kernel, fixture.Session, roster);
		var saved = Body(Spawned, 37, runtime: true);
		projection.Sync([saved]);
		roster.Publish([saved]);
		Save(fixture);

		Assert.True(fixture.Service.TryContinue(out var outcome), outcome.Summary);
		roster.BeginGeneration();
		var entering = Assert.IsType<EnemyRosterPersistence.RestoreRoster>(roster.TakeEntering());
		roster.RecordUnplaced(Assert.Single(entering.Entries));
		projection.Sync([]);
		roster.Publish([]);
		Assert.Empty(fixture.Kernel.QueryEnemies()!.Removed);
		Assert.Equal(ToKey(Spawned), Assert.Single(fixture.Kernel.QueryEnemies()!.Enemies).EntityId);
		Save(fixture);

		using var rows = JsonDocument.Parse(fixture.Repository.Workspace.ReadLiveFile(fixture.WorldId, SaveArchiveFormat.EnemiesFileName));
		Assert.Equal([SaveEnemyRow.EnemyKind, SaveEnemyRow.RosterKind],
			rows.RootElement.EnumerateArray().Select(row => row.GetProperty("kind").GetString()));
	}

	private static WorldSaveFixture Started(EnemyRosterPersistence roster, WorldRestoreAudit audit)
	{
		var fixture = WorldSaveFixture.Create("enemy-roster", audit: audit, enemyRoster: roster);
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		Assert.True(fixture.Kernel.TryStartRun(fixture.Session.LocalSteamId, WorldSaveCaptureTests.Run(layerIndex: 0), out _, out _));
		return fixture;
	}

	private static void Save(WorldSaveFixture fixture)
	{
		Assert.True(fixture.Service.TryRequestCut(WorldCutReason.Command, out var refusal), refusal);
		var report = Assert.IsType<WorldCutReport>(fixture.Service.TryCaptureArmedCut(null, 0));
		Assert.True(report.Captured, report.Describe());
	}

	private static EnemyEntity Body(NetworkEntityId id, float health, bool runtime) => new(id)
	{
		PrefabId = "shadecrawler",
		Health = health,
		RuntimeSpawned = runtime,
		SpawnPosition = new NetVector2(-3, 5),
		Position = new NetVector2(11, -6),
		Rotation = 37,
	};

	private static EntityId ToKey(NetworkEntityId id) => new(id.Epoch, id.Counter, id.Generation);

	private static void AssertPlacement(EnemyRosterPersistence.RestoreEntry row, EnemyEntity source)
	{
		Assert.Equal(ToKey(source.EntityId), row.State.EntityId);
		Assert.Equal(source.Health, row.State.Health);
		Assert.Equal(source.RuntimeSpawned, row.State.RuntimeSpawned);
		Assert.Equal(source.SpawnPosition, row.Placement.Spawn.ToNetVector2());
		Assert.Equal(source.Position, row.Placement.Position.ToNetVector2());
		Assert.Equal(source.Rotation, row.Placement.Rotation);
	}
}
