using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Runtime;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Runtime.Steam;
using CasualtiesUnknownOnline.Runtime.Time;
using CasualtiesUnknownOnline.Tests.Fakes;
using CasualtiesUnknownOnline.Tests.Patching;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

/// <summary>
/// The starting-supplies coordinator's live behaviour (S4.3): which bodies get a grant,
/// which get an account instead, and the three rules that keep it from doing harm — once
/// per body, never on top of a character restore, and never on the game's own first-layer
/// grant.
///
/// The Runtime half is REAL — a <see cref="WorldSaveService"/> over a real world repository on a
/// temp root, so the generation baseline the decision reads is produced by an ACTUAL cut and
/// continue rather than hand-built — and the engine half is a fake behind the adapter seam. That
/// seam is exactly why the decision can be driven here at all: a coordinator that touched
/// <c>Utils.Create</c> or <c>Body.transform</c> directly could never be constructed in this host,
/// because the CLR binds a method body's Unity InternalCall members when it JITs the method.
/// </summary>
[Trait("Category", "Integration")]
public class StartingSupplyCoordinatorTests
{
	[Fact]
	public void Update_AnOmittedPlayerInARestoredWorld_IsSupplied()
	{
		// The acceptance case of S4.3, end to end: the world was restored from an archive
		// (a REAL continue through the production save service), the archive carries no
		// character for this player, and the run's own startingsupplies setting is handed over.
		//
		// The restored run is PAST its starting layer here, and that is the honest shape of the
		// case: on a restored run's own starting layer the game hands the supplies out itself
		// (pinned by Update_ARestoredStartingLayer_DoesNotGrantASecondSet), so the gap S4.3
		// closes is every entry that is not the run's first layer.
		using var fixture = new Fixture();
		fixture.RestoreWorld(Supplies(2), totalTraveled: 4200, biomeDepth: 3);
		var before = fixture.Reports.Count;

		fixture.Coordinator().Update();

		var report = Assert.Single(fixture.Reports.Skip(before));
		Assert.Equal(StartingSupplyGrantReport.Disposition.Granted, report.Outcome);
		Assert.Equal("full", report.Setting);
		Assert.Equal(["lantern", "dogfood", "waterbottle", "trashbag"], report.Items);
		Assert.Empty(report.Unplaced);
		Assert.Equal(4, fixture.Placed.Count);
	}

	[Fact]
	public void Update_ARestoredStartingLayer_DoesNotGrantASecondSet()
	{
		// The S4.3 adversarial review's BLOCKER, as the coordinator sees it. A restored run
		// frozen on its OWN starting layer reaches the game's grant exactly like a fresh run
		// (the native Continue loads the scene, and CUO blocks the only writer of a non-zero
		// totalTraveled on a load), so the body's slots are already full when the pump runs.
		// The first version of this decision granted anyway: Body.PickUpItem refuses an
		// occupied slot without a word, so all four items stayed on the ground as world items
		// the whole team could see and take.
		using var fixture = new Fixture();
		fixture.RestoreWorld(Supplies(2), totalTraveled: 0, biomeDepth: 0);
		var before = fixture.Reports.Count;

		fixture.Coordinator().Update();

		var report = Assert.Single(fixture.Reports.Skip(before));
		Assert.Equal(StartingSupplyGrantReport.Disposition.AlreadyOwned, report.Outcome);
		Assert.Empty(fixture.Placed);
	}

	[Fact]
	public void Update_TheSameBodyIsJudgedOnce_HoweverManyFramesRun()
	{
		// The pump runs every frame and the world keeps the same body across a layer
		// descent (<c>RegenerateWorld</c> never reloads the scene, so the body survives),
		// which is what makes "once per body" correct rather than "once per frame" — the
		// failure mode is a backpack that refills itself.
		using var fixture = new Fixture();
		fixture.RestoreWorld(Supplies(2), totalTraveled: 4200, biomeDepth: 3);
		var coordinator = fixture.Coordinator();

		coordinator.Update();
		coordinator.Update();
		coordinator.Update();

		Assert.Single(fixture.Reports);
		Assert.Equal(4, fixture.Placed.Count);
	}

	[Fact]
	public void Update_ANewBodyAfterTheOldOneIsGone_IsJudgedOnItsOwnEntry()
	{
		// A death puts a new body under the player: it is a new entry and must be judged
		// again (the old body's judgement says nothing about this one).
		using var fixture = new Fixture();
		fixture.RestoreWorld(Supplies(1), totalTraveled: 4200, biomeDepth: 3);
		var coordinator = fixture.Coordinator();

		coordinator.Update();
		fixture.ReplaceBody();
		coordinator.Update();

		var reports = fixture.Reports.ToList();
		Assert.Equal(2, reports.Count);
		Assert.All(reports, report => Assert.Equal(StartingSupplyGrantReport.Disposition.Granted, report.Outcome));
		Assert.Equal(2, fixture.Placed.Count);
	}

	[Fact]
	public void Update_AQueuedCharacterRestore_CancelsTheGrant()
	{
		// The world HAS a character for this player: the restore's own first pass wipes the
		// body's slots a frame later, so a grant here would be created, announced and then
		// destroyed — and the player would be told about items they never kept.
		using var fixture = new Fixture();
		fixture.RestoreWorld(Supplies(2), totalTraveled: 4200, biomeDepth: 3);
		fixture.Restore.Queue(new CharacterDataMsg(), ownRun: false);
		var coordinator = fixture.Coordinator();

		coordinator.Update();
		Assert.Empty(fixture.Reports);
		Assert.Empty(fixture.Placed);

		// The body stays JUDGED: the pump must not re-decide it every frame while the
		// restore's two passes are still running.
		coordinator.Update();
		Assert.Empty(fixture.Reports);
	}

	[Fact]
	public void Update_ARestoreThatLandsBetweenTheEntryAndTheGrant_CancelsIt()
	{
		// The decision is taken at the GRANT moment, not sampled when the body appeared,
		// because a restore can land in between: the host hands a reconnecting guest its
		// character while the guest is already in the world.
		//
		// This is the test the first version of the suite only APPEARED to have: its two rows
		// queued the restore before the first pump, so an implementation that sampled the
		// queue once at body entry passed both. Here the first pump runs while the generation
		// baseline is still unpublished (NoBaseline is not a verdict and does NOT judge the
		// body), the restore lands after it, and only then does the baseline arrive — so the
		// grant is decided with the queue already holding this player's character.
		using var fixture = new Fixture();
		fixture.World.WorldParams = null;
		var coordinator = fixture.Coordinator();

		coordinator.Update(); // entry: no baseline, nothing judged
		Assert.Empty(fixture.Reports);

		fixture.Restore.Queue(new CharacterDataMsg(), ownRun: false);
		fixture.PublishBaseline(Supplies(2), totalTraveled: 4200, biomeDepth: 3);
		coordinator.Update();

		Assert.Empty(fixture.Reports);
		Assert.Empty(fixture.Placed);
	}

	[Fact]
	public void CarriedSet_WaitsForTheBodyDecisionAndBothFramesOfRestore()
	{
		using var fixture = new Fixture();
		fixture.RestoreWorld(Supplies(2), totalTraveled: 0, biomeDepth: 0);
		var coordinator = fixture.Coordinator(SessionRole.Guest);
		coordinator.Bind();
		coordinator.Update();
		Assert.False(coordinator.CanPublishInventory());

		fixture.Restore.Queue(new CharacterDataMsg { Deaths = 2 }, ownRun: false);
		fixture.World.FireWorldSnapshotCompleteReceived();
		coordinator.Update();
		Assert.False(coordinator.CanPublishInventory());
		fixture.Restore.MarkWipePending();
		Assert.False(coordinator.CanPublishInventory());
		fixture.Restore.Clear();
		Assert.True(coordinator.CanPublishInventory());

		fixture.ReplaceBody();
		Assert.False(coordinator.CanPublishInventory());
		coordinator.Update();
		Assert.True(coordinator.CanPublishInventory());
		coordinator.Clear();
		Assert.False(coordinator.CanPublishInventory());
	}

	[Fact]
	public void CarriedSet_SupplyTimeoutDoesNotAuthorizeReplacingSavedGear()
	{
		using var fixture = new Fixture();
		fixture.RestoreWorld(Supplies(1), totalTraveled: 4200, biomeDepth: 3);
		var coordinator = fixture.Coordinator(SessionRole.Guest);
		coordinator.Bind();
		coordinator.Update();
		fixture.Clock.Advance(EntryGroupWaitMs);
		coordinator.Update();
		Assert.Single(fixture.Placed);
		Assert.False(coordinator.CanPublishInventory());
		fixture.World.FireWorldSnapshotCompleteReceived();
		Assert.True(coordinator.CanPublishInventory());
	}

	[Fact]
	public void Update_AGuestHoldsTheVerdictUntilTheEntryGroupCompletes()
	{
		// Batch 20261001-o row 3, as the pump sees it: the host sends a character restore
		// BEFORE the world-entry group's completion marker, so a verdict taken on the entry
		// frame can announce supplies for a player the world has a character for — the
		// restore then wipes the body and the announced items are gone. The guest waits for
		// the marker; the host's own body never waits (no marker is sent to it).
		using var fixture = new Fixture();
		fixture.RestoreWorld(Supplies(1), totalTraveled: 4200, biomeDepth: 3);
		var coordinator = fixture.Coordinator(SessionRole.Guest);
		coordinator.Bind();

		coordinator.Update();

		Assert.Empty(fixture.Reports);
		Assert.Empty(fixture.Placed);

		fixture.World.FireWorldSnapshotCompleteReceived();
		coordinator.Update();

		var report = Assert.Single(fixture.Reports);
		Assert.Equal(StartingSupplyGrantReport.Disposition.Granted, report.Outcome);
		Assert.Equal(["emergencylight"], report.Items);
	}

	[Fact]
	public void Update_AGuestHoldsUntilTheBoundItselfExpires()
	{
		// The wait is BOUNDED, and the bound is the coordinator's own constant: one
		// millisecond short of it the verdict is still held, past it the body is judged on
		// what the restore queue holds. (The guest's own readiness window re-reports every
		// 5 s and the host answers it with the marker, so a swallowed marker is recovered
		// well inside this window; a host that never answers must not withhold a genuine
		// new player's supplies forever.)
		using var fixture = new Fixture();
		fixture.RestoreWorld(Supplies(1), totalTraveled: 4200, biomeDepth: 3);
		var coordinator = fixture.Coordinator(SessionRole.Guest);
		coordinator.Bind();

		coordinator.Update();
		Assert.Empty(fixture.Reports);

		fixture.Clock.Advance(EntryGroupWaitMs - 1);
		coordinator.Update();
		Assert.Empty(fixture.Reports);

		fixture.Clock.Advance(1);
		coordinator.Update();

		var report = Assert.Single(fixture.Reports);
		Assert.Equal(StartingSupplyGrantReport.Disposition.Granted, report.Outcome);
		Assert.Equal(["emergencylight"], report.Items);
	}

	[Fact]
	public void Update_AGuestRestoreThatLandsWhileHeld_CancelsTheGrant()
	{
		// The restore wins whenever it is known, held or not: the queue is read at the grant
		// moment, so a snapshot that lands inside the wait takes the CharacterRestored branch
		// instead of a grant.
		using var fixture = new Fixture();
		fixture.RestoreWorld(Supplies(1), totalTraveled: 4200, biomeDepth: 3);
		var coordinator = fixture.Coordinator(SessionRole.Guest);
		coordinator.Bind();

		coordinator.Update();
		Assert.Empty(fixture.Reports);

		fixture.Deaths.SetCount(2);
		fixture.Restore.Queue(new CharacterDataMsg { Deaths = 2 }, ownRun: false);
		fixture.World.FireWorldSnapshotCompleteReceived();
		coordinator.Update();

		Assert.Empty(fixture.Reports);
		Assert.Empty(fixture.Placed);
		Assert.Equal(2, fixture.Deaths.Count);
	}

	[Fact]
	public void Update_AFreshRun_ReportsAlreadyOwnedInsteadOfGranting()
	{
		// The run's first layer of a run started HERE: the game's own grant hands the
		// supplies out inside generation (WorldGeneration.cs:2568), so CUO must not add a
		// second set. The player still gets an account — that is the line, not a duplicate.
		using var fixture = new Fixture();
		fixture.BeginFreshRun(Supplies(2), totalTraveled: 0);

		fixture.Coordinator().Update();

		var report = Assert.Single(fixture.Reports);
		Assert.Equal(StartingSupplyGrantReport.Disposition.AlreadyOwned, report.Outcome);
		Assert.Empty(fixture.Placed);
	}

	[Fact]
	public void Update_AMidRunJoinInAFreshRun_IsSupplied()
	{
		// A player joining a running world whose first layer is already behind it: the
		// game's first-layer test fails, so nothing has supplied them and they are a new
		// player here — the other half of the acceptance row.
		using var fixture = new Fixture();
		fixture.BeginFreshRun(Supplies(1), totalTraveled: 4200, biomeDepth: 3);

		fixture.Coordinator().Update();

		var report = Assert.Single(fixture.Reports);
		Assert.Equal(StartingSupplyGrantReport.Disposition.Granted, report.Outcome);
		Assert.Equal("light", report.Setting);
		Assert.Equal(["emergencylight"], report.Items);
	}

	[Theory]
	[InlineData(1, 10, StartingSupplyGrantReport.Disposition.Granted)]
	[InlineData(2, 0, StartingSupplyGrantReport.Disposition.AlreadyOwned)]
	[InlineData(0, 0, StartingSupplyGrantReport.Disposition.Disabled)]
	public void Update_NewCharacterStartsAtZeroRegardlessOfSupplies(int supplies, byte biomeDepth, StartingSupplyGrantReport.Disposition outcome)
	{
		using var fixture = new Fixture();
		fixture.Deaths.SetCount(2);
		fixture.BeginFreshRun(Supplies(supplies), totalTraveled: 0, biomeDepth: biomeDepth);
		var coordinator = fixture.Coordinator(SessionRole.Guest);
		coordinator.Bind();
		coordinator.Update();
		Assert.Equal(2, fixture.Deaths.Count); // the entry group can still carry a restore

		fixture.World.FireWorldSnapshotCompleteReceived();
		coordinator.Update();
		Assert.Equal(outcome, Assert.Single(fixture.Reports).Outcome);
		Assert.Equal(0, fixture.Deaths.Count);

		fixture.Deaths.Tick(true);
		fixture.Deaths.Tick(false);
		coordinator.Update();
		Assert.Equal(1, fixture.Deaths.Count); // the existing body is not judged again
	}

	[Fact]
	public void Update_ARunWithNoSupplies_ReportsDisabledAndGrantsNothing()
	{
		using var fixture = new Fixture();
		fixture.RestoreWorld(Supplies(0), totalTraveled: 4200, biomeDepth: 3);

		fixture.Coordinator().Update();

		var report = Assert.Single(fixture.Reports);
		Assert.Equal(StartingSupplyGrantReport.Disposition.Disabled, report.Outcome);
		Assert.Equal("none", report.Setting);
		Assert.Empty(fixture.Placed);
	}

	[Fact]
	public void Update_WithNoPublishedBaseline_JudgesNothingAndRetries()
	{
		// The one reason that is not a verdict: nothing describes this generation yet, so
		// the body stays unjudged. A later frame — the generation boundary publishes the
		// baseline — must still be able to supply it. Treating this as "no supplies" would
		// silently deny the grace window of a fast world entry.
		using var fixture = new Fixture();
		var coordinator = fixture.Coordinator();

		fixture.World.WorldParams = null;
		coordinator.Update();
		Assert.Empty(fixture.Reports);
		Assert.Empty(fixture.Placed);

		fixture.RestoreWorld(Supplies(2), totalTraveled: 4200, biomeDepth: 3);
		coordinator.Update();

		var report = Assert.Single(fixture.Reports);
		Assert.Equal(StartingSupplyGrantReport.Disposition.Granted, report.Outcome);
		Assert.Equal(4, fixture.Placed.Count);
	}

	[Fact]
	public void Update_WithNoLocalBody_DoesNothing()
	{
		using var fixture = new Fixture();
		fixture.RestoreWorld(Supplies(2), totalTraveled: 4200, biomeDepth: 3);
		fixture.DetachBody();

		fixture.Coordinator().Update();

		Assert.Empty(fixture.Reports);
	}

	[Fact]
	public void Update_AnItemTheGameCannotPlace_IsNamedInsteadOfClaimed()
	{
		// PickUpItem refuses an unusable slot SILENTLY (Body.cs:1390), so the item stays at
		// the body's feet. The account must say so: a player who cannot find a "given" item
		// must not have to read the line twice to learn it never landed.
		using var fixture = new Fixture();
		fixture.RestoreWorld(Supplies(2), totalTraveled: 4200, biomeDepth: 3);
		fixture.RefuseSlot(4);

		fixture.Coordinator().Update();

		var report = Assert.Single(fixture.Reports);
		Assert.Equal(StartingSupplyGrantReport.Disposition.Granted, report.Outcome);
		Assert.False(report.Complete);
		Assert.Equal(["dogfood"], report.Unplaced);
		Assert.Contains("dogfood", report.Describe(), StringComparison.Ordinal);
	}

	[Fact]
	public void Update_AContentIdThatProducesNoItem_IsNamedInsteadOfClaimed()
	{
		using var fixture = new Fixture();
		fixture.RestoreWorld(Supplies(1), totalTraveled: 4200, biomeDepth: 3);
		fixture.RefuseCreation("emergencylight");

		fixture.Coordinator().Update();

		var report = Assert.Single(fixture.Reports);
		Assert.Equal(StartingSupplyGrantReport.Disposition.Granted, report.Outcome);
		Assert.Empty(report.Items);
		Assert.Equal(["emergencylight"], report.Unplaced);
	}

	[Fact]
	public void Clear_ForgetsTheBodiesOfTheRunBeingLeft()
	{
		// RunSaveCoordinator.BeginRun clears the tracker when a run this client owns takes
		// over: the bodies it recorded belong to the world being left. Without it the rule
		// would be "supplied once per process" for a body a scene reload happened to reuse.
		using var fixture = new Fixture();
		fixture.RestoreWorld(Supplies(1), totalTraveled: 4200, biomeDepth: 3);
		var coordinator = fixture.Coordinator();

		coordinator.Update();
		Assert.Single(fixture.Reports);

		coordinator.Clear();
		coordinator.Update();

		Assert.Equal(2, fixture.Reports.Count);
	}

	// ---- fixture: real Runtime half, proxied Unity half ----

	/// <summary>
	/// The production composition root (<see cref="TestNode"/>) with a real world
	/// repository, so the whole Runtime half of the decision is the real one: the world
	/// control whose published baseline it reads, the save service whose
	/// restored-generation flag comes from an ACTUAL continue, and the audit the console
	/// subscribes to. <see cref="FakeStartingSupplyBehaviour"/> stands in for Unity.
	/// </summary>
	private sealed class Fixture : IDisposable
	{
		internal const ulong HostId = 1001UL;

		private readonly ServiceProvider _services;
		private readonly FakeSteamService _steam;
		private readonly FakeTransport _transport;
		private readonly FakeStartingSupplyBehaviour _client;

		/// <summary>
		/// The production composition root with the same substitutions <see cref="TestNode"/>
		/// makes (fake transport/Steam/clock, no rolling file sink) PLUS a real saves root:
		/// that last one is what the save service needs to open an archive, and it is the
		/// reason this fixture builds its own provider rather than borrowing a node.
		/// </summary>
		internal Fixture()
		{
			_steam = new FakeSteamService(HostId);
			_transport = new FakeTransport(HostId, new FakeNetwork());
			Clock = new FakeClock();
			_services = CuoBootstrap.BuildServiceProvider(
				new ManualLogSource("test"),
				Path.Combine(TestScratch.Root, "cuo-supplies-tests", Guid.NewGuid().ToString("N"), "logs"),
				savesRoot: Path.Combine(TestScratch.Root, "cuo-supplies-tests", Guid.NewGuid().ToString("N"), "cuo", "saves"),
				gameBuild: "test",
				extraRegistrations: services =>
				{
					services.Replace(ServiceDescriptor.Singleton<INetworkTransport>(_transport));
					services.Replace(ServiceDescriptor.Singleton<ISteamService>(_steam));
					services.Replace(ServiceDescriptor.Singleton<ITimeSource>(Clock));
					// Transport IDENTITY is its own seam and the save layer reads it (the world
					// folder's display name and the key space a character is written in). The
					// router's real identity asks Steam for the persona name, and Steamworks is
					// not loadable here — so the identity is a fake, and the router's own
					// Steam-backed path is never entered.
					services.Replace(ServiceDescriptor.Singleton<ITransportIdentity>(new FakeTransportIdentity
					{
						LocalPeerId = HostId,
						LocalDisplayName = "Host",
						IsIpDirect = false,
					}));
					// The real SteamService/SteamTransport stay in the graph but must never
					// initialize (they would load steam_api64): each Replace below swaps the
					// FIRST remaining ICuoService match — the Steam service, then the transport.
					services.Replace(ServiceDescriptor.Singleton(_ => (ICuoService)_steam));
					services.Replace(ServiceDescriptor.Singleton(_ => (ICuoService)_transport));
					TestLogging.RemoveFileSink(services);
				});
			foreach (var service in _services.GetServices<ICuoService>())
			{
				service.Initialize();
			}

			World = _services.GetRequiredService<IWorldControl>();
			Kernel = _services.GetRequiredService<ItemKernelAuthority>();
			Save = _services.GetRequiredService<IWorldSaveControl>();
			Publisher = _services.GetRequiredService<IStartingSupplyPublisher>();
			Restore = new LocalCharacterRestoreQueue();
			_services.GetRequiredService<IStartingSupplyControl>().Reported += report => Reports.Add(report);
			_client = new FakeStartingSupplyBehaviour(Placed);
			Body = new object();
			_client.LocalBody = Body;
			Behaviour = _client;
		}

		/// <summary>The virtual clock this fixture's real composition runs on — the coordinator's entry-group wait is measured on it.</summary>
		internal FakeClock Clock { get; }

		internal IWorldControl World { get; }

		internal ItemKernelAuthority Kernel { get; }

		internal IWorldSaveControl Save { get; }

		internal IStartingSupplyPublisher Publisher { get; }

		internal LocalCharacterRestoreQueue Restore { get; }

		internal object Body { get; private set; }

		internal IStartingSupplyBehaviour Behaviour { get; }

		/// <summary>The counter the coordinator resets when it grants a NEW character its supplies — the edge a test seeds to prove the reset happened.</summary>
		internal PlayerDeathCounter Deaths { get; } = new();

		/// <summary>What the fake body was asked to hold.</summary>
		internal List<(string ItemId, int Slot)> Placed { get; } = [];

		/// <summary>Every account the Runtime surface received (the console's own subscription, observed).</summary>
		internal List<StartingSupplyGrantReport> Reports { get; } = [];

		/// <summary>
		/// A REAL continue, through the production save service and a real archive on disk: the
		/// world is created, cut, reopened, and the Runtime projects the restored run baseline
		/// into <see cref="IWorldControl.WorldParams"/> — which is the input the decision reads.
		///
		/// The archive's run carries the run's <c>startingsupplies</c> setting and NO character:
		/// the player continuing it is new. The game supplies the ordinary zero-depth layer
		/// even when the archive records a nonzero distance.
		/// </summary>
		internal void RestoreWorld(Dictionary<string, object> settings, int totalTraveled = 4200, byte biomeDepth = 3)
		{
			Assert.True(Save.TryBeginRun(isTutorial: false), "the fixture's world could not be created");
			Assert.True(Kernel.TryStartRun(HostId, Run(settings, totalTraveled, biomeDepth), out _, out _));
			Assert.True(Save.TryRequestCut(WorldCutReason.MenuReturn, out var refusal), refusal);
			Assert.NotNull(Save.TryCaptureArmedCut(null, frame: 0));
			Assert.True(Save.TryContinue(out var outcome), outcome.Summary);
		}

		/// <summary>
		/// Publish a generation baseline directly — the shape a client's own boundary capture
		/// produces, for the cases that have no archive behind them.
		/// </summary>
		internal void PublishBaseline(Dictionary<string, object> settings, int totalTraveled, byte biomeDepth)
		{
			var run = Run(settings, totalTraveled, biomeDepth);
			World.WorldParams = new WorldStartParams
			{
				RandomState = run.RandomState,
				BiomeOverride = run.BiomeOverride,
				BiomeDepth = run.BiomeDepth,
				TotalTraveled = run.TotalTraveled,
				RunSettings = settings,
			};
		}

		/// <summary>A fresh run's generation: the host clicked start and the run's first layer is being built.</summary>
		internal void BeginFreshRun(Dictionary<string, object> settings, int totalTraveled, byte biomeDepth = 0)
		{
			Assert.True(Save.TryBeginRun(isTutorial: false));
			var run = Run(settings, totalTraveled, biomeDepth);
			Assert.True(Kernel.TryStartRun(HostId, run, out _, out _));
			World.WorldParams = new WorldStartParams
			{
				RandomState = run.RandomState,
				BiomeOverride = run.BiomeOverride,
				BiomeDepth = run.BiomeDepth,
				TotalTraveled = totalTraveled,
				RunSettings = settings,
			};
		}

		/// <summary>A death: the player is under a different body, and that body is judged on its own entry.</summary>
		internal void ReplaceBody()
		{
			Body = new object();
			_client.LocalBody = Body;
		}

		/// <summary>No body at all (a menu scene, a scene swap in flight).</summary>
		internal void DetachBody() => _client.LocalBody = null;

		internal void RefuseSlot(int slot) => _client.RefusedSlot = slot;

		internal void RefuseCreation(string itemId) => _client.RefusedCreation = itemId;

		internal CoordinatorHandle Coordinator(SessionRole? role = null) =>
			new(CoordinatorConstructor().Invoke([.. ConstructorArguments(role)]));

		/// <summary>
		/// The adapter's own constructor, with every argument resolved by TYPE: the suite
		/// must keep working when the coordinator gains a dependency, and a parameter this
		/// map does not know is named instead of silently bound by position.
		/// </summary>
		private IEnumerable<object> ConstructorArguments(SessionRole? role) =>
			CoordinatorConstructor().GetParameters().Select(parameter => Resolve(parameter.ParameterType, role));

		private static ConstructorInfo CoordinatorConstructor() =>
			CoordinatorType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();

		private object Resolve(Type dependency, SessionRole? role) => dependency switch
		{
			_ when dependency == typeof(ISessionControl) => role is { } assignedRole
				? new FakeSessionControl
				{
					Role = assignedRole,
					SessionActive = true,
					LocalSteamId = HostId,
					HostSteamId = HostId,
				}
				: _services.GetRequiredService<ISessionControl>(),
			_ when dependency == typeof(IWorldControl) => World,
			_ when dependency == typeof(LocalCharacterRestoreQueue) => Restore,
			_ when dependency == typeof(IStartingSupplyPublisher) => Publisher,
			_ when dependency == typeof(IStartingSupplyBehaviour) => Behaviour,
			_ when dependency == typeof(PlayerDeathCounter) => Deaths,
			_ when dependency == typeof(ITimeSource) => Clock,
			_ when dependency.IsGenericType && dependency.GetGenericTypeDefinition() == typeof(ILogger<>) => ReflectionLogger(),
			_ => throw new InvalidOperationException(
				$"StartingSupplyCoordinator gained a dependency this fixture does not know: {dependency.FullName}."),
		};

		public void Dispose() => _services.Dispose();
	}

	/// <summary>
	/// The engine half of the grant, faked: a body handle, an item handle and a placement
	/// answer. It implements <see cref="IStartingSupplyBehaviour"/> — the abstraction the
	/// adapter's Unity implementation also implements — which is what lets this suite drive
	/// the whole decision without a Unity type in sight.
	///
	/// The body handle is a plain object, exactly as the interface promises, and
	/// <see cref="TryPlace"/> answers for that same handle: a coordinator that used anything
	/// but the handle's identity for its once-per-body rule would fail the tests that swap a
	/// body.
	/// </summary>
	private sealed class FakeStartingSupplyBehaviour(List<(string ItemId, int Slot)> placed) : IStartingSupplyBehaviour
	{
		public object? LocalBody { get; set; }

		public int RefusedSlot { get; set; } = -1;

		public string? RefusedCreation { get; set; }

		public object? Create(string itemId) => itemId == RefusedCreation ? null : itemId;

		public bool TryPlace(object body, object item, int slot)
		{
			if (!ReferenceEquals(body, LocalBody) || slot == RefusedSlot)
			{
				return false;
			}

			placed.Add(((string)item, slot));
			return true;
		}
	}

	/// <summary>
	/// The run baseline the fixture cuts: the archive's own run, carrying the run's
	/// <c>startingsupplies</c> setting — the value a restore replays and the decision reads —
	/// and the position the restored run was frozen at, which decides whether the game's own
	/// grant covers the generation it regenerates.
	/// </summary>
	private static RunState Run(Dictionary<string, object> settings, int totalTraveled, byte biomeDepth) =>
		new(
			RunId: 77,
			RandomState: [1, 2, 3, 4],
			BiomeOverride: 0,
			BiomeDepth: biomeDepth,
			TotalTraveled: totalTraveled,
			LoadedRun: false,
			RunSettings: [.. settings.Select(pair => new RunSetting(pair.Key, RunSettingKind.Int, IntValue: (int)pair.Value))],
			LayerIndex: 0);

	/// <summary>Build the coordinator for a fixture's fakes, through the adapter's own constructor.</summary>
	private static CoordinatorHandle Coordinator(Fixture fixture) => fixture.Coordinator();

	/// <summary>
	/// An <c>ILogger&lt;StartingSupplyCoordinator&gt;</c> for the reflection-built instance. The
	/// type is only known by name here, so the logger is closed over it by reflection — the
	/// non-generic <c>NullLogger</c> cannot be passed to that constructor at all.
	/// </summary>
	private static object ReflectionLogger()
	{
		var closed = typeof(NullLogger<>).MakeGenericType(CoordinatorType);
		return closed.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) is { } property
			? property.GetValue(null)!
			: closed.GetField("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) is { } field
				? field.GetValue(null)!
				: throw new InvalidOperationException($"{closed.FullName} exposes no Instance member.");
	}

	private static readonly Type CoordinatorType = GameAssemblyHost.Adapter.GetType(
		"CasualtiesUnknownOnline.GameAdapter.Character.StartingSupplyCoordinator",
		throwOnError: true)!;

	/// <summary>The coordinator's own entry-group bound, read from the adapter type so the suite pins the VALUE and not merely that some bound exists.</summary>
	private static long EntryGroupWaitMs =>
		Assert.IsType<long>((CoordinatorType.GetField("EntryGroupWaitMs", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("StartingSupplyCoordinator.EntryGroupWaitMs not found."))
			.GetRawConstantValue());

	/// <summary>
	/// The reflection handle to the coordinator. <c>Update</c> and <c>Clear</c> are
	/// parameterless instance methods, so nothing on this side of the fence needs the
	/// adapter's own types.
	/// </summary>
	private sealed class CoordinatorHandle(object instance)
	{
		private readonly MethodInfo _update = Method("Update");
		private readonly MethodInfo _clear = Method("Clear");
		private readonly MethodInfo? _bind = CoordinatorType.GetMethod(
			"BindToSession", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		internal bool CanPublishInventory() => Assert.IsType<bool>(Method("CanPublishInventory").Invoke(instance, null));

		internal void Update() => _update.Invoke(instance, null);

		internal void Clear() => _clear.Invoke(instance, null);

		/// <summary>
		/// Subscribe the coordinator the way the adapter's session binding does. Tolerated as
		/// absent on purpose: the red side of the entry-group fix has no session-scoped
		/// subscription yet, and the same test has to drive both sides of it.
		/// </summary>
		internal void Bind() => _bind?.Invoke(instance, null);

		private static MethodInfo Method(string name) =>
			CoordinatorType.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
			?? throw new InvalidOperationException($"StartingSupplyCoordinator.{name} not found.");
	}

	/// <summary>The run's <c>startingsupplies</c> dictionary, keyed by the policy's own setting name so a rename cannot quietly pass.</summary>
	private static Dictionary<string, object> Supplies(int value) =>
		new() { [SettingName] = value };

	private static string SettingName => (string)GameAssemblyHost.Adapter
		.GetType("CasualtiesUnknownOnline.GameAdapter.Character.StartingSupplyPolicy", throwOnError: true)!
		.GetField("SettingName", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!
		.GetValue(null)!;
}



