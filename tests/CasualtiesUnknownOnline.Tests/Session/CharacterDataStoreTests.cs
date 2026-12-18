using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

/// <summary>
/// The character-data save lifecycle (a745fc3 — "started paradise, got the
/// previous run's emergency light"): the saved data belongs to the run that
/// produced it. A SAME-RUN re-entry (death → menu → re-enter) finds the save
/// and restores normally; a NEW run (the host clicked start) clears the table
/// so the fresh run's starting supplies survive. The restore travels the wire
/// (the reconnecting guest receives the saved snapshot).
/// </summary>
[Trait("Category", "Integration")]
public class CharacterDataStoreTests
{
	private const ulong HostId = 1001;
	private const ulong GuestId = 2001;
	private const ulong LobbyId = 9001;

	private static CharacterDataMsg Snapshot(ulong owner) => new()
	{
		OwnerSteamId = owner,
		Items = [new CharacterItemMsg { ItemId = "flashlight", Condition = 1f }],
		Position = new NetVector2Msg(12.5f, 34.75f),
	};

	/// <summary>The restore is only legal while the host has a live world — a menu handshake must not stage a previous run's save.</summary>
	private static void MarkHostInWorld(TestNode host) =>
		host.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");

	[Fact]
	public void SavedData_SurvivesReentry_SameRunRestores()
	{
		using var host = TestNode.CreatePair(HostId, GuestId, LobbyId).Host;
		var store = host.Services.GetRequiredService<CharacterDataStore>();

		store.SaveCharacterData(GuestId, Snapshot(GuestId));

		Assert.NotNull(store.GetSavedCharacter(GuestId));
		Assert.Equal("flashlight", store.GetSavedCharacter(GuestId)!.Items[0].ItemId);
	}

	[Fact]
	public void ClearSavedCharacters_NewRunStartsFresh()
	{
		using var host = TestNode.CreatePair(HostId, GuestId, LobbyId).Host;
		var store = host.Services.GetRequiredService<CharacterDataStore>();

		store.SaveCharacterData(GuestId, Snapshot(GuestId));
		store.ClearSavedCharacters(); // the host clicked start on a new run

		Assert.Null(store.GetSavedCharacter(GuestId));
	}

	[Fact]
	public void SendSavedCharacter_ReachesTheReconnectingGuest()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			// The guest's reconnect surface: it receives the saved snapshot back.
			var received = new List<CharacterDataMsg>();
			guest.Services.GetRequiredService<CharacterDataStore>().CharacterDataReceived += (_, msg) => received.Add(msg);

			host.Services.GetRequiredService<CharacterDataStore>().SaveCharacterData(GuestId, Snapshot(GuestId));
			MarkHostInWorld(host);
			host.Services.GetRequiredService<ICharacterDataControl>().SendSavedCharacter(GuestId);

			Assert.True(received.Count == 1, $"the saved snapshot must reach the reconnecting guest, got {received.Count}");
			Assert.Equal("flashlight", received[0].Items[0].ItemId);
		}
	}

	[Fact]
	public void SendSavedCharacter_WithoutLiveWorld_RefusesAPlainHandshake()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var received = new List<CharacterDataMsg>();
			guest.Services.GetRequiredService<CharacterDataStore>().CharacterDataReceived += (_, msg) => received.Add(msg);

			var control = host.Services.GetRequiredService<ICharacterDataControl>();
			control.SaveCharacterData(GuestId, Snapshot(GuestId));
			control.SendSavedCharacter(GuestId); // no run entry, no world: a menu handshake must not stage a previous run's save

			Assert.Empty(received);
		}
	}

	[Fact]
	public void SendSavedCharacter_RunEntry_HandsTheCharacterOncePerEntryWhileGenerating()
	{
		var (host, guest, network) = TestNode.CreatePairWithNetwork(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var received = new List<CharacterDataMsg>();
			guest.Services.GetRequiredService<CharacterDataStore>().CharacterDataReceived += (_, msg) => received.Add(msg);

			var control = host.Services.GetRequiredService<ICharacterDataControl>();
			control.SaveCharacterData(GuestId, new CharacterDataMsg
			{
				OwnerSteamId = GuestId,
				Items = [new CharacterItemMsg { ItemId = "lantern", Label = "MemberColor", ColorSwatch = 5 }],
			});

			// The continue's invitation goes out before the host has entered its own world.
			control.BeginRunEntry();
			network.SetFaults(HostId, GuestId, new LinkFaults { Down = true });
			control.SendSavedCharacter(GuestId, runEntry: true);
			Assert.Empty(received);
			network.ClearFaults(HostId, GuestId);
			control.SendSavedCharacter(GuestId, runEntry: true);
			control.SendSavedCharacter(GuestId, runEntry: true); // the invitation pump ticks again in the same entry

			Assert.True(received.Count == 1, $"one hand-over per run entry, got {received.Count}");
			Assert.Equal("MemberColor", received[0].Items[0].Label);

			control.BeginRunEntry();
			control.SendSavedCharacter(GuestId, runEntry: true);

			Assert.True(received.Count == 2, $"the next entry hands the character again, got {received.Count}");
		}
	}

	[Fact]
	public void SendSavedCharacter_AfterReconnect_AdoptsTheOldMembersRecord()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var control = (ISessionControl)host.Session;
			var old = control.GetOrCreateMember(GuestId);
			((FakeTransportIdentity)host.Services.GetRequiredService<ITransportIdentity>()).IsIpDirect = true;
			old.DisplayName = "Guest";
			old.Handshaken = true;
			old.InWorld = false;
			var reconnected = control.GetOrCreateMember(3001);
			reconnected.DisplayName = "Guest";
			reconnected.Handshaken = true;
			reconnected.InWorld = false;

			var store = host.Services.GetRequiredService<CharacterDataStore>();
			store.SaveCharacterData(GuestId, new CharacterDataMsg
			{
				OwnerSteamId = GuestId,
				Items = [new CharacterItemMsg { ItemId = "lantern", Label = "MemberColor", ColorSwatch = 5 }],
			});
			MarkHostInWorld(host);

			store.SendSavedCharacter(3001);

			var adopted = store.GetSavedCharacter(3001);
			Assert.NotNull(adopted);
			Assert.Equal("MemberColor", adopted!.Items[0].Label);
			Assert.Equal(5, adopted.Items[0].ColorSwatch);
			Assert.Null(store.GetSavedCharacter(GuestId));
		}
	}

	[Fact]
	public void SendSavedCharacter_AfterTheEmptyFirstReport_StillAdoptsTheOldRecord()
	{
		// The reconnecting body reports its empty bag BEFORE the hand-back runs.
		// That empty row must not hide the old presence's saved character (measured
		// 2026-11-27: `.acceptance/slice-4` sent `0 items` to the reconnected member
		// and the member's clone lost the HostColor/MemberColor bandage).
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var control = (ISessionControl)host.Session;
			var old = control.GetOrCreateMember(GuestId);
			((FakeTransportIdentity)host.Services.GetRequiredService<ITransportIdentity>()).IsIpDirect = true;
			old.DisplayName = "Guest";
			old.Handshaken = true;
			old.InWorld = false;
			var reconnected = control.GetOrCreateMember(3001);
			reconnected.DisplayName = "Guest";
			reconnected.Handshaken = true;
			reconnected.InWorld = false;

			var store = host.Services.GetRequiredService<CharacterDataStore>();
			store.SaveCharacterData(GuestId, new CharacterDataMsg
			{
				OwnerSteamId = GuestId,
				Items = [new CharacterItemMsg { ItemId = "lantern", Label = "MemberColor", ColorSwatch = 5 }],
			});
			store.SaveReportedCharacterData(3001, new CharacterDataMsg { OwnerSteamId = 3001, Items = [] });
			MarkHostInWorld(host);

			store.SendSavedCharacter(3001);

			var adopted = store.GetSavedCharacter(3001);
			Assert.NotNull(adopted);
			Assert.Equal("MemberColor", adopted!.Items[0].Label);
			Assert.Equal(5, adopted.Items[0].ColorSwatch);
			Assert.Null(store.GetSavedCharacter(GuestId));
		}
	}

	[Fact]
	public void SendSavedCharacter_AfterTheOldPresenceIsGone_StillAdopts()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var control = (ISessionControl)host.Session;
			var old = control.GetOrCreateMember(GuestId);
			old.DisplayName = "Guest";
			old.Handshaken = true;
			old.InWorld = false;
			((FakeTransportIdentity)host.Services.GetRequiredService<ITransportIdentity>()).IsIpDirect = true;

			var store = host.Services.GetRequiredService<CharacterDataStore>();
			store.SaveCharacterData(GuestId, new CharacterDataMsg
			{
				OwnerSteamId = GuestId,
				Items = [new CharacterItemMsg { ItemId = "lantern", Label = "MemberColor", ColorSwatch = 5 }],
			});
			host.Session.RemoveMember(GuestId, "test reconnect");

			var reconnected = control.GetOrCreateMember(3001);
			reconnected.DisplayName = "Guest";
			reconnected.Handshaken = true;
			reconnected.InWorld = false;
			MarkHostInWorld(host);

			store.SendSavedCharacter(3001);

			var adopted = store.GetSavedCharacter(3001);
			Assert.NotNull(adopted);
			Assert.Equal(5, adopted!.Items[0].ColorSwatch);
		}
	}

	[Fact]
	public void SendSavedCharacter_AfterTwoDisconnectedPresences_KeepsTheOriginalCharacter()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var store = host.Services.GetRequiredService<CharacterDataStore>();
			var session = (ISessionControl)host.Session;
			((FakeTransportIdentity)host.Services.GetRequiredService<ITransportIdentity>()).IsIpDirect = true;
			var original = session.GetOrCreateMember(GuestId);
			original.DisplayName = "Returning member";
			original.ClientIdentity = "11111111111111111111111111111111";
			store.SaveCharacterData(GuestId, Snapshot(GuestId));
			host.Session.RemoveMember(GuestId, "test reconnect");
			MarkHostInWorld(host);

			const ulong firstReconnect = 3001;
			var first = session.GetOrCreateMember(firstReconnect);
			first.DisplayName = "Renamed member";
			first.ClientIdentity = original.ClientIdentity;
			first.Handshaken = true;
			store.SendSavedCharacter(firstReconnect);
			var restored = Assert.IsType<CharacterDataMsg>(store.GetSavedCharacter(firstReconnect));
			store.SaveReportedCharacterData(firstReconnect, restored);
			host.Session.RemoveMember(firstReconnect, "test reconnect");

			const ulong secondReconnect = 4001;
			var second = session.GetOrCreateMember(secondReconnect);
			second.DisplayName = "Renamed again";
			second.ClientIdentity = original.ClientIdentity;
			second.Handshaken = true;
			store.SendSavedCharacter(secondReconnect);

			var returned = Assert.IsType<CharacterDataMsg>(store.GetSavedCharacter(secondReconnect));
			Assert.Equal(secondReconnect, returned.OwnerSteamId);
			Assert.Equal("flashlight", Assert.Single(returned.Items).ItemId);
			Assert.Equal(12.5f, returned.Position?.X);
		}
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void SendSavedCharacter_ContinueKeepsBothPresentSameNameCharacters(bool ipDirect)
	{
		const ulong otherPeer = 3001;
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			((FakeTransportIdentity)host.Services.GetRequiredService<ITransportIdentity>()).IsIpDirect = ipDirect;
			host.Steam.LobbyMembers = [HostId, GuestId, otherPeer];
			var session = (ISessionControl)host.Session;
			var first = session.GetOrCreateMember(GuestId);
			first.DisplayName = "Twin";
			first.ClientIdentity = "11111111111111111111111111111111";
			first.Handshaken = true;
			var second = session.GetOrCreateMember(otherPeer);
			second.DisplayName = first.DisplayName;
			second.ClientIdentity = "22222222222222222222222222222222";
			second.Handshaken = true;

			var store = host.Services.GetRequiredService<CharacterDataStore>();
			store.SaveCharacterData(GuestId, new CharacterDataMsg { OwnerSteamId = GuestId, Items = [new CharacterItemMsg { ItemId = "bandage", ColorSwatch = 5 }] });
			store.SaveCharacterData(otherPeer, new CharacterDataMsg { OwnerSteamId = otherPeer, Items = [new CharacterItemMsg { ItemId = "bandage", ColorSwatch = 7 }] });
			store.SendSavedCharacter(GuestId, runEntry: true);
			store.SendSavedCharacter(otherPeer, runEntry: true);

			Assert.Equal(5, Assert.Single(Assert.IsType<CharacterDataMsg>(store.GetSavedCharacter(GuestId)).Items).ColorSwatch);
			Assert.Equal(7, Assert.Single(Assert.IsType<CharacterDataMsg>(store.GetSavedCharacter(otherPeer)).Items).ColorSwatch);
			Assert.True(session.TryGetMember(GuestId, out _));
			Assert.True(session.TryGetMember(otherPeer, out _));
		}
	}

	[Fact]
	public void SendSavedCharacter_WhileHostIsInMenu_DoesNotSend()
	{
		// A menu handshake must never stage a previous run's save for the next
		// run: the host clears the save only when it clicks "new run", which
		// happens AFTER a guest may have already handshaken in the menu.
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var received = new List<CharacterDataMsg>();
			guest.Services.GetRequiredService<CharacterDataStore>().CharacterDataReceived += (_, msg) => received.Add(msg);

			host.Services.GetRequiredService<CharacterDataStore>().SaveCharacterData(GuestId, Snapshot(GuestId));
			host.Services.GetRequiredService<ICharacterDataControl>().SendSavedCharacter(GuestId);

			Assert.True(received.Count == 0, $"a menu restore must not be sent, got {received.Count}");
		}
	}

	[Fact]
	public void SendSavedCharacter_PositionSurvivesTheSaveRoundTrip()
	{
		// The reconnect restore returns the character to its LEAVE spot — the
		// position must survive the save table untouched (the host's table is
		// the only copy between the disconnect and the reconnect).
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var received = new List<CharacterDataMsg>();
			guest.Services.GetRequiredService<CharacterDataStore>().CharacterDataReceived += (_, msg) => received.Add(msg);

			host.Services.GetRequiredService<CharacterDataStore>().SaveCharacterData(GuestId, Snapshot(GuestId));
			MarkHostInWorld(host);
			host.Services.GetRequiredService<ICharacterDataControl>().SendSavedCharacter(GuestId);

			Assert.True(received.Count == 1, $"the saved snapshot must reach the reconnecting guest, got {received.Count}");
			var position = received[0].Position;
			Assert.NotNull(position);
			Assert.Equal(12.5f, position.X);
			Assert.Equal(34.75f, position.Y);
		}
	}

	[Fact]
	public void SendSavedCharacter_NullPositionPassesThrough()
	{
		// An old sender (pre-Position protocol) saved no position — the restore
		// claims none and the game spawns at the fresh world's landing spot.
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var received = new List<CharacterDataMsg>();
			guest.Services.GetRequiredService<CharacterDataStore>().CharacterDataReceived += (_, msg) => received.Add(msg);

			var snapshot = Snapshot(GuestId);
			snapshot.Position = null;
			host.Services.GetRequiredService<CharacterDataStore>().SaveCharacterData(GuestId, snapshot);
			MarkHostInWorld(host);
			host.Services.GetRequiredService<ICharacterDataControl>().SendSavedCharacter(GuestId);

			Assert.True(received.Count == 1, $"the saved snapshot must reach the reconnecting guest, got {received.Count}");
			Assert.Null(received[0].Position);
		}
	}

	[Fact]
	public void SendSavedCharacter_CarriesTheReportsLayerAndTheRespawnFlag()
	{
		// The restore is layer-aware: the snapshot's position names the layer it was captured in, so a
		// client in another layer refuses the position; the respawn flag names the one handback a
		// descent-preserved body still accepts.
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var received = new List<CharacterDataMsg>();
			guest.Services.GetRequiredService<CharacterDataStore>().CharacterDataReceived += (_, msg) => received.Add(msg);

			var snapshot = Snapshot(GuestId);
			snapshot.Generation = new WorldGenerationMsg { RunEpoch = 3, LayerIndex = 2 };
			snapshot.Respawn = true;
			host.Services.GetRequiredService<CharacterDataStore>().SaveCharacterData(GuestId, snapshot);
			MarkHostInWorld(host);
			host.Services.GetRequiredService<ICharacterDataControl>().SendSavedCharacter(GuestId);

			Assert.True(received.Count == 1, $"the saved snapshot must reach the re-entering guest, got {received.Count}");
			var generation = received[0].Generation;
			Assert.NotNull(generation);
			Assert.Equal(3UL, generation!.RunEpoch);
			Assert.Equal(2, generation.LayerIndex);
			Assert.True(received[0].Respawn);
		}
	}

	[Fact]
	public void SendSavedCharacter_RespawnRevivesTheKernelAndSurvivesTheHandback()
	{
		// The revive path in one place: the host's kernel holds the death the member reported, the
		// respawn snapshot is saved (which projects its alive/conscious/limb facts into the kernel), and
		// the handback the preserved body accepts still carries the revive. If the save stopped
		// projecting, the kernel's dead fact would overwrite the handback and the member would stay dead.
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var received = new List<CharacterDataMsg>();
			guest.Services.GetRequiredService<CharacterDataStore>().CharacterDataReceived += (_, msg) => received.Add(msg);

			// A committed run is the kernel's command epoch; then stage the member's death as the host's
			// own simulated body reported it.
			host.Services.GetRequiredService<IWorldControl>().PublishWorldParams(new WorldStartParams { RandomState = [1, 2, 3] });
			host.Services.GetRequiredService<PlayerKernelStatusProjection>().Sync(GuestId, alive: false, conscious: false);
			var kernelAuthority = host.Services.GetRequiredService<ItemKernelAuthority>();
			Assert.Contains(kernelAuthority.QueryPlayers()!.Players, player => player.SteamId == GuestId && !player.Alive);

			var respawn = RespawnPolicy.PrepareRespawn(Snapshot(GuestId), keepInventory: true, keepSkills: true);
			host.Services.GetRequiredService<CharacterDataStore>().SaveCharacterData(GuestId, respawn);
			Assert.Contains(kernelAuthority.QueryPlayers()!.Players, player => player.SteamId == GuestId && player.Alive);

			MarkHostInWorld(host);
			host.Services.GetRequiredService<ICharacterDataControl>().SendSavedCharacter(GuestId);

			Assert.True(received.Count == 1, $"the respawn handback must reach the member, got {received.Count}");
			Assert.True(received[0].Respawn);
			var health = received[0].Health;
			Assert.NotNull(health);
			Assert.True(health!.Alive, "the respawn's revive must survive the handback");
			Assert.True(health.Conscious);
		}
	}

	[Fact]
	public void ApplyEnemyBite_MergesTheTerminalStateIntoTheSavedSnapshot()
	{
		using var host = TestNode.CreatePair(HostId, GuestId, LobbyId).Host;
		var store = host.Services.GetRequiredService<CharacterDataStore>();
		store.SaveCharacterData(GuestId, Snapshot(GuestId));

		store.ApplyEnemyBite(new EnemyBiteMsg
		{
			VictimSteamId = GuestId,
			Limb = new CharacterLimbMsg { Index = 0, Pain = 12f, SkinHealth = 80f },
			VenomTotal = 3f,
			Adrenaline = 75f,
			Happiness = -0.75f,
		});

		var saved = store.GetSavedCharacter(GuestId)!;
		Assert.True(saved.Limbs.Count == 1, "the event must add the bitten limb to the saved snapshot");
		Assert.Equal(12f, saved.Limbs[0].Pain);
		Assert.Equal(3f, saved.Health!.VenomTotal);
		Assert.Equal(-0.75f, saved.Health!.Happiness);
	}

	[Fact]
	public void ApplyEnemyEffect_MergesOnlyTheKindFieldsIntoTheSavedSnapshot()
	{
		using var host = TestNode.CreatePair(HostId, GuestId, LobbyId).Host;
		var store = host.Services.GetRequiredService<CharacterDataStore>();
		store.SaveCharacterData(GuestId, Snapshot(GuestId));

		store.ApplyEnemyEffect(new EnemyEffectMsg
		{
			VictimSteamId = GuestId,
			Kind = EnemyEffectKind.GrabberGrabbed,
			Shock = 20f,
			EyePanicTime = 0.5f,
		});

		var saved = store.GetSavedCharacter(GuestId)!;
		Assert.Equal(20f, saved.Health!.Shock);
		Assert.Equal(0.5f, saved.Health!.EyePanicTime);
		Assert.Equal(0f, saved.Health!.SepticShock); // untouched — this kind carries no septic state
	}

	[Fact]
	public void ApplyEnemyLunge_MergesTheTerminalStateIntoTheSavedSnapshot()
	{
		// Moved here when the disk-persistence suite retired (S4 scope 6): the merge is an
		// IN-MEMORY fact first — a reconnect inside the same run reads this table — and the
		// lunge mirror was the one terminal-state applier the surviving suite did not cover.
		using var host = TestNode.CreatePair(HostId, GuestId, LobbyId).Host;
		var store = host.Services.GetRequiredService<CharacterDataStore>();
		store.SaveCharacterData(GuestId, Snapshot(GuestId));

		store.ApplyEnemyLunge(new EnemyLungeMsg
		{
			VictimSteamId = GuestId,
			Limb = new CharacterLimbMsg { Index = 1, Pain = 22f, SkinHealth = 60f },
			Adrenaline = 70f,
			Stamina = 100f,
		});

		var saved = store.GetSavedCharacter(GuestId)!;
		Assert.Equal(22f, saved.Limbs[0].Pain);
		Assert.Equal(70f, saved.Health!.Adrenaline);
		Assert.Equal(100f, saved.Health!.Stamina);
	}

	[Fact]
	public void SessionEnd_ClearsTheInMemoryTable()
	{
		// Moved here when the disk-persistence suite retired (S4 scope 6): there is no disk
		// copy any more, so the session-end reset is the whole of the reset — the archive is
		// what a later start restores from.
		using var host = TestNode.CreatePair(HostId, GuestId, LobbyId).Host;
		var store = host.Services.GetRequiredService<CharacterDataStore>();
		store.SaveCharacterData(GuestId, Snapshot(GuestId));
		Assert.NotNull(store.GetSavedCharacter(GuestId));

		store.ResetSessionState();

		Assert.Null(store.GetSavedCharacter(GuestId));
	}

	[Fact]
	public void SendSavedCharacter_ProjectsKernelTerminalFactsOverSnapshot()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var received = new List<CharacterDataMsg>();
			guest.Services.GetRequiredService<CharacterDataStore>().CharacterDataReceived += (_, msg) => received.Add(msg);

			var store = host.Services.GetRequiredService<CharacterDataStore>();
			var authority = host.Services.GetRequiredService<ItemKernelAuthority>();

			var snapshot = Snapshot(GuestId);
			snapshot.Health = new CharacterHealthMsg
			{
				Alive = true,
				Conscious = true,
				BrainHealth = 80f,
				Disfigured = false,
				EyeGone = false,
				BothEyesGone = false,
				HasPulmonaryEmbolism = false,
				TriedRollingLastStand = false,
				SuccesfullyRolledLastStand = false,
				UsedNeuralBooster = false,
				FibrillationForced = false,
				MindwipeScriptPresent = false,
				MindwipeScriptActive = false,
			};
			snapshot.Limbs.Add(new CharacterLimbMsg
			{
				Index = 0,
				SkinHealth = 55f,
				MuscleHealth = 45f,
				Broken = false,
				IsHead = true,
			});
			store.SaveCharacterData(GuestId, snapshot);

			var body = new PlayerBodyTerminalState(
				Disfigured: true,
				EyeGone: true,
				BothEyesGone: true,
				HasPulmonaryEmbolism: true,
				TriedRollingLastStand: true,
				SuccesfullyRolledLastStand: true,
				UsedNeuralBooster: true,
				FibrillationForced: true,
				MindwipeScriptPresent: true,
				MindwipeScriptActive: true);
			Assert.True(authority.TryUpdatePlayerStatus(
				HostId,
				new PlayerState(GuestId, false, false, Limbs:
				[
					new PlayerLimbState(0, false, true, true, true, true, true, true, false),
				], Body: body),
				out _,
				out var rejection), rejection?.Message);

			MarkHostInWorld(host);
			host.Services.GetRequiredService<ICharacterDataControl>().SendSavedCharacter(GuestId);

			var restored = Assert.Single(received);
			Assert.False(restored.Health!.Alive);
			Assert.False(restored.Health.Conscious);
			Assert.True(restored.Health.Disfigured);
			Assert.True(restored.Health.EyeGone);
			Assert.True(restored.Health.BothEyesGone);
			Assert.True(restored.Health.HasPulmonaryEmbolism);
			Assert.True(restored.Health.TriedRollingLastStand);
			Assert.True(restored.Health.SuccesfullyRolledLastStand);
			Assert.True(restored.Health.UsedNeuralBooster);
			Assert.True(restored.Health.FibrillationForced);
			Assert.True(restored.Health.MindwipeScriptPresent);
			Assert.True(restored.Health.MindwipeScriptActive);

			var limb = Assert.Single(restored.Limbs);
			Assert.Equal(55f, limb.SkinHealth);
			Assert.Equal(45f, limb.MuscleHealth);
			Assert.False(limb.Broken);
			Assert.True(limb.Dismembered);
			Assert.True(limb.Dislocated);
			Assert.True(limb.Splinted);
			Assert.True(limb.Infected);
			Assert.True(limb.BlockedBleeding);
			Assert.True(limb.IsHead);
			Assert.False(limb.IsVital);
		}
	}

	[Fact]
	public void SendSavedCharacter_AddsKernelLimbFactMissingFromSnapshot()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var received = new List<CharacterDataMsg>();
			guest.Services.GetRequiredService<CharacterDataStore>().CharacterDataReceived += (_, msg) => received.Add(msg);

			var store = host.Services.GetRequiredService<CharacterDataStore>();
			var authority = host.Services.GetRequiredService<ItemKernelAuthority>();

			var snapshot = Snapshot(GuestId);
			snapshot.Health = new CharacterHealthMsg { Alive = true, Conscious = true };
			store.SaveCharacterData(GuestId, snapshot);

			Assert.True(authority.TryUpdatePlayerStatus(
				HostId,
				new PlayerState(GuestId, true, true, Limbs:
				[
					new PlayerLimbState(2, false, true, false, true, false, false, false, true),
				]),
				out _,
				out var rejection), rejection?.Message);

			MarkHostInWorld(host);
			host.Services.GetRequiredService<ICharacterDataControl>().SendSavedCharacter(GuestId);

			var restored = Assert.Single(received);
			var limb = Assert.Single(restored.Limbs, l => l.Index == 2);
			Assert.True(limb.Dismembered);
			Assert.True(limb.Splinted);
			Assert.True(limb.IsVital);
			Assert.Equal(0f, limb.SkinHealth);
		}
	}

	[Fact]
	public void SendSavedCharacter_ProjectsKernelSkillsOverSnapshot()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var received = new List<CharacterDataMsg>();
			guest.Services.GetRequiredService<CharacterDataStore>().CharacterDataReceived += (_, msg) => received.Add(msg);

			var store = host.Services.GetRequiredService<CharacterDataStore>();
			var authority = host.Services.GetRequiredService<ItemKernelAuthority>();

			var snapshot = Snapshot(GuestId);
			snapshot.Health = new CharacterHealthMsg { Alive = true, Conscious = true };
			snapshot.Skills = new CharacterSkillsMsg
			{
				Strength = 8,
				Resistance = 8,
				Intelligence = 8,
				ExpStrength = 0.5f,
				ExpResistance = 0.5f,
				ExpIntelligence = 0.5f,
			};
			store.SaveCharacterData(GuestId, snapshot);

			var skills = new PlayerSkillsState(15, 12, 9, 3.5f, 2.25f, 1.75f);
			Assert.True(authority.TryUpdatePlayerStatus(
				HostId,
				new PlayerState(GuestId, true, true, Skills: skills),
				out _,
				out var rejection), rejection?.Message);

			MarkHostInWorld(host);
			host.Services.GetRequiredService<ICharacterDataControl>().SendSavedCharacter(GuestId);

			var restored = Assert.Single(received);
			Assert.NotNull(restored.Skills);
			Assert.Equal(15, restored.Skills!.Strength);
			Assert.Equal(12, restored.Skills.Resistance);
			Assert.Equal(9, restored.Skills.Intelligence);
			Assert.Equal(3.5f, restored.Skills.ExpStrength);
			Assert.Equal(2.25f, restored.Skills.ExpResistance);
			Assert.Equal(1.75f, restored.Skills.ExpIntelligence);
		}
	}

	[Fact]
	public void SendSavedCharacter_KeepsAContainersContentsNested_WhenTheTransferTableStatesThemFlat()
	{
		// Batch 20260930-g: the host's transfer table holds one entry per id — the bag's
		// carries no contents (it travelled as a pickup digest, or was rebuilt from the
		// kernel) and the dog food has an entry of its own with no slot. The reconnect
		// restore still has to hand the guest its bag WITH the dog food inside it; the
		// flat overlay used to lift the content beside the container, where the restore
		// dropped it (its slot is its parent's) and the container came back empty.
		const ulong bagId = 101;
		const ulong dogFoodId = 102;
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var received = new List<CharacterDataMsg>();
			guest.Services.GetRequiredService<CharacterDataStore>().CharacterDataReceived += (_, msg) => received.Add(msg);

			var store = host.Services.GetRequiredService<CharacterDataStore>();
			store.SaveCharacterData(GuestId, new CharacterDataMsg
			{
				OwnerSteamId = GuestId,
				Items =
				[
					new CharacterItemMsg
					{
						InstanceId = bagId,
						ItemId = "trashbag",
						SlotIndex = 0,
						Condition = 0.9f,
						Contents = [new CharacterItemMsg { InstanceId = dogFoodId, ItemId = "dogfood", SlotIndex = 0, Condition = 0.5f }],
					},
				],
			});

			host.Services.GetRequiredService<ItemArbitration>().RegisterCarried(GuestId,
			[
				new CharacterItemMsg { InstanceId = bagId, ItemId = "trashbag", Condition = 0.4f },
				new CharacterItemMsg { InstanceId = dogFoodId, ItemId = "dogfood", SlotIndex = -1, Condition = 0.3f },
			]);

			MarkHostInWorld(host);
			host.Services.GetRequiredService<ICharacterDataControl>().SendSavedCharacter(GuestId);

			var restored = Assert.Single(received);
			Assert.True(restored.Items.Count == 1, $"the content must stay inside its container, got {restored.Items.Count} top-level item(s)");
			var bag = restored.Items.Single(item => item.InstanceId == bagId);
			Assert.True(bag.Condition == 0.4f, $"the transfer table's arbitrated state must win, got {bag.Condition}");
			Assert.True(bag.SlotIndex == 0, $"the snapshot's slot must survive, got {bag.SlotIndex}");
			var food = Assert.Single(bag.Contents);
			Assert.True(food.InstanceId == dogFoodId && food.ItemId == "dogfood", $"the content must keep its identity and definition, got {food.InstanceId}/{food.ItemId}");
			Assert.True(food.Condition == 0.3f, $"the content's own table entry updates it in place, got {food.Condition}");
		}
	}

	[Fact]
	public void SendSavedCharacter_AfterReconnect_ReKeysTheOldPeersItemsAndDropsAnotherOwnersItem()
	{
		// A1 drop-mid-transfer: the guest gave an item to the host, left, and
		// reconnected under a new transport id. The kernel's item rows still
		// named the old id and the saved snapshot still carried the host's item;
		// the restore re-created it on the guest (one item in two bags).
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var items = host.Services.GetRequiredService<IItemControl>();
			items.AdoptTransferredItem(GuestId, 42, new CharacterItemMsg
			{
				InstanceId = 42,
				ItemId = "lantern",
				Label = "MemberColor",
				ColorSwatch = 5,
			});
			items.AdoptTransferredItem(GuestId, 43, new CharacterItemMsg { InstanceId = 43, ItemId = "dogfood" });
			items.AdoptTransferredItem(HostId, 44, new CharacterItemMsg { InstanceId = 44, ItemId = "rifle" });

			var control = (ISessionControl)host.Session;
			var old = control.GetOrCreateMember(GuestId);
			((FakeTransportIdentity)host.Services.GetRequiredService<ITransportIdentity>()).IsIpDirect = true;
			old.DisplayName = "Guest";
			old.Handshaken = true;
			old.InWorld = false;
			var reconnected = control.GetOrCreateMember(3001);
			reconnected.DisplayName = "Guest";
			reconnected.Handshaken = true;
			reconnected.InWorld = false;

			var store = host.Services.GetRequiredService<CharacterDataStore>();
			store.SaveCharacterData(GuestId, new CharacterDataMsg
			{
				OwnerSteamId = GuestId,
				Items =
				[
					new CharacterItemMsg { InstanceId = 42, ItemId = "lantern", Label = "MemberColor", ColorSwatch = 5 },
					new CharacterItemMsg { InstanceId = 43, ItemId = "dogfood" },
					new CharacterItemMsg { ItemId = "unjudged" },
					new CharacterItemMsg { InstanceId = 44, ItemId = "rifle" },
				],
			});
			MarkHostInWorld(host);

			store.SendSavedCharacter(3001);

			var adopted = store.GetSavedCharacter(3001);
			Assert.NotNull(adopted);
			Assert.Equal(3, adopted!.Items.Count);
			Assert.DoesNotContain(adopted.Items, item => item.InstanceId == 44);
			Assert.Equal(3001ul, items.FindJudgedItem(42)!.Value.Location.Owner.Value);
			Assert.Equal(3001ul, items.FindJudgedItem(43)!.Value.Location.Owner.Value);
			Assert.Equal(HostId, items.FindJudgedItem(44)!.Value.Location.Owner.Value);
			Assert.Equal(2, items.GetTransferredItems(3001).Count);
		}
	}

	[Fact]
	public void Reconnect_DoesNotReturnAPaidKitFromTheOldSnapshotOrTransferTable()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var items = host.Services.GetRequiredService<IItemControl>();
			items.AdoptTransferredItem(GuestId, 42, new CharacterItemMsg { InstanceId = 42, ItemId = "drillrepairkit" });
			items.AdoptTransferredItem(GuestId, 43, new CharacterItemMsg { InstanceId = 43, ItemId = "bandage" });
			var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
			var bag = new CharacterItemMsg
			{
				InstanceId = 44,
				ItemId = "backpack",
				SlotIndex = 5,
				Contents = [new CharacterItemMsg { InstanceId = 45, ItemId = "dogfood" }],
			};
			Assert.True(kernel.TrySpawnCarried(HostId, 44, bag.ItemId, bag, out _, out _));
			Assert.True(kernel.TrySpawn(HostId, new ItemIdentity(45, "dogfood"), ItemLocation.Contained(new ActorId(HostId), 44), bag.Contents[0], out _, out _));
			items.AdoptTransferredItem(GuestId, 44, bag);
			Assert.Equal(HostId, items.FindJudgedItem(45)!.Value.Location.Owner.Value);
			Assert.True(kernel.TryDestroy(GuestId, 42, TerminalKind.Consumed, out _, out _));

			var snapshot = new CharacterDataMsg
			{
				Items = [new CharacterItemMsg { ItemId = "rucksack", Contents = [new CharacterItemMsg { InstanceId = 42, ItemId = "drillrepairkit" }] }],
			};
			host.Services.GetRequiredService<CharacterReconnectRestore>().Prepare(GuestId, snapshot, null);

			Assert.Empty(Assert.Single(snapshot.Items, item => item.ItemId == "rucksack" && item.InstanceId == 0).Contents);
			Assert.Equal(45ul, Assert.Single(Assert.Single(snapshot.Items, item => item.InstanceId == 44).Contents).InstanceId);
			Assert.Single(snapshot.Items, item => item.InstanceId == 43);
			Assert.DoesNotContain(snapshot.Items, item => item.InstanceId == 42);
		}
	}

	[Theory]
	[InlineData(false, false, true)]
	[InlineData(true, false, true)]
	[InlineData(true, true, false)]
	public void SendSavedCharacter_EmptyCargoCarrierKeepsItsOwnCharacter(
		bool oldPresenceInWorld, bool oldConnectionLive, bool shouldRestore)
	{
		const ulong newPeer = 3001;
		const string clientIdentity = "same-client";
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			((FakeTransportIdentity)host.Services.GetRequiredService<ITransportIdentity>()).IsIpDirect = true;
			host.Steam.LobbyMembers = oldConnectionLive ? [GuestId, newPeer] : [newPeer];
			var session = (ISessionControl)host.Session;
			var previous = session.GetOrCreateMember(GuestId);
			previous.DisplayName = "Cargo carrier";
			previous.ClientIdentity = clientIdentity;
			previous.Handshaken = true;
			previous.InWorld = oldPresenceInWorld;
			var current = session.GetOrCreateMember(newPeer);
			current.DisplayName = previous.DisplayName;
			current.ClientIdentity = clientIdentity;
			current.Handshaken = true;

			var store = host.Services.GetRequiredService<CharacterDataStore>();
			store.SaveCharacterData(GuestId, new CharacterDataMsg { OwnerSteamId = GuestId, HasCargo = true, Items = [] });
			MarkHostInWorld(host);
			store.SendSavedCharacter(newPeer);

			if (shouldRestore)
			{
				var character = Assert.IsType<CharacterDataMsg>(store.GetSavedCharacter(newPeer));
				Assert.True(character.HasCargo);
				Assert.Empty(character.Items);
				Assert.Null(store.GetSavedCharacter(GuestId));
			}
			else
			{
				Assert.Null(store.GetSavedCharacter(newPeer));
				Assert.True(store.GetSavedCharacter(GuestId)?.HasCargo);
			}
		}
	}

	[Fact]
	public void SendSavedCharacter_AfterReconnect_CommitsThePlayerBeforeTheItemReKey()
	{
		// A2 save-write-interrupted: the item re-key commits before the player's
		// status batch, so a guest replaying the journal meets a carried item for
		// a player it does not know yet and can never advance past that batch
		// (PlayerDomainModule's unknown-player invariant), which turns the
		// reconnect into an endless range-request/resend loop.
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var items = host.Services.GetRequiredService<IItemControl>();
			items.AdoptTransferredItem(GuestId, 42, new CharacterItemMsg { InstanceId = 42, ItemId = "lantern" });

			var control = (ISessionControl)host.Session;
			var old = control.GetOrCreateMember(GuestId);
			((FakeTransportIdentity)host.Services.GetRequiredService<ITransportIdentity>()).IsIpDirect = true;
			old.DisplayName = "Guest";
			old.Handshaken = true;
			old.InWorld = false;
			var reconnected = control.GetOrCreateMember(3001);
			reconnected.DisplayName = "Guest";
			reconnected.Handshaken = true;
			reconnected.InWorld = false;

			var store = host.Services.GetRequiredService<CharacterDataStore>();
			store.SaveCharacterData(GuestId, new CharacterDataMsg
			{
				OwnerSteamId = GuestId,
				Health = new CharacterHealthMsg { Alive = true, Conscious = true },
				Items = [new CharacterItemMsg { InstanceId = 42, ItemId = "lantern" }],
			});
			MarkHostInWorld(host);

			var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
			Assert.True(kernel.TryUpdatePlayerStatus(HostId, new PlayerState(GuestId, false, false), out _, out _));
			var batches = new List<CommittedBatch>();
			kernel.BatchCommitted += batches.Add;

			store.SendSavedCharacter(3001);

			var playerAt = batches.FindIndex(batch => batch.Events.Any(@event => @event is PlayerStatusUpdatedEvent));
			var itemAt = batches.FindIndex(batch => batch.Events.Any(@event => @event is ItemRelocatedEvent));
			Assert.True(playerAt >= 0, "the restore must commit the player's status");
			Assert.True(itemAt >= 0, "the restore must commit the item re-key");
			Assert.True(playerAt < itemAt,
				$"a guest replaying the journal must know the player before the item re-key (player batch {playerAt}, item batch {itemAt})");
			var players = kernel.CreateCheckpoint().Players!.Players;
			Assert.DoesNotContain(players, p => p.SteamId == GuestId);
			Assert.False(Assert.Single(players, p => p.SteamId == 3001).Alive);
			Assert.False(store.GetSavedCharacter(3001)!.Health!.Alive);
		}
	}

	[Fact]
	public void ReestablishAdoptions_AfterARestore_PutsTheAdoptedRowBackWithTheItems()
	{
		// 2026-11-21, the one-run hang: a save restore replaced the kernel with the cut's rows — the
		// player under the transport id the cut knew — while the member stayed connected under the
		// adopted id and kept reporting its carried items under it. The batch then named a player the
		// peers never heard about, every peer refused that revision, and the host re-sent it forever
		// (`carried item … references unknown player …`, journal loop from revision 8).
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			var items = host.Services.GetRequiredService<IItemControl>();
			var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
			var beforeTheAdoption = kernel.CreateCheckpoint();

			items.AdoptTransferredItem(GuestId, 42, new CharacterItemMsg { InstanceId = 42, ItemId = "lantern" });
			items.AdoptTransferredItem(GuestId, 43, new CharacterItemMsg { InstanceId = 43, ItemId = "dogfood" });

			var control = (ISessionControl)host.Session;
			var old = control.GetOrCreateMember(GuestId);
			((FakeTransportIdentity)host.Services.GetRequiredService<ITransportIdentity>()).IsIpDirect = true;
			old.DisplayName = "Guest";
			old.Handshaken = true;
			old.InWorld = false;
			((FakeTransportIdentity)host.Services.GetRequiredService<ITransportIdentity>()).IsIpDirect = true;
			var reconnected = control.GetOrCreateMember(3001);
			reconnected.DisplayName = "Guest";
			reconnected.Handshaken = true;
			reconnected.InWorld = true;

			var store = host.Services.GetRequiredService<CharacterDataStore>();
			store.SaveCharacterData(GuestId, new CharacterDataMsg
			{
				OwnerSteamId = GuestId,
				Health = new CharacterHealthMsg { Alive = true, Conscious = true },
				Items =
				[
					new CharacterItemMsg { InstanceId = 42, ItemId = "lantern" },
					new CharacterItemMsg { InstanceId = 43, ItemId = "dogfood" },
				],
			});
			MarkHostInWorld(host);
			store.SendSavedCharacter(3001);

			// The restore puts the cut's rows back: the cut knew only the transport id the character was
			// saved under, so the adopted id would vanish from the players table while the member stays
			// connected under it. The store hears the restore and puts the adopted row back, so the item
			// batches the member's 5 s report produces still name a player every peer knows.
			kernel.Restore(beforeTheAdoption);

			Assert.Contains(kernel.QueryPlayers()!.Players, player => player.SteamId == 3001);
		}
	}
}
