using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

/// <summary>
/// The read-only game-state projection (Phase 4 Mod API remainder): the mod
/// surface is gated by ReadGameState and exposes the same session-scoped
/// remote character facts the Online UI already consumes, without exposing
/// Unity or game-assembly types.
/// </summary>
[Trait("Category", "Integration")]
public class ModGameStateTests
{
	private const ulong HostId = 1001;
	private const ulong GuestId = 2001;
	private const ulong LobbyId = 9001;

	private static TestReadGameStateMod GameStateMod(TestNode node) =>
		(TestReadGameStateMod)node.Services.GetRequiredService<ModService>()
			.LoadedMods.Single(m => m is TestReadGameStateMod);

	private static TestEchoMod EchoMod(TestNode node) =>
		(TestEchoMod)node.Services.GetRequiredService<ModService>()
			.LoadedMods.Single(m => m is TestEchoMod);

	private static CharacterDataMsg VitalsSnapshot(ulong owner, float brainHealth = 70f, bool conscious = true) => new()
	{
		OwnerSteamId = owner,
		Health = new CharacterHealthMsg
		{
			BrainHealth = brainHealth,
			Hunger = 40f,
			Thirst = 50f,
			Stamina = 80f,
			Energy = 60f,
			Temperature = 37f,
			Alive = brainHealth > 0f,
			Conscious = conscious && brainHealth > 0f,
		},
	};

	private static CharacterDataMsg InventorySnapshot(ulong owner, params CharacterItemMsg[] items) => new()
	{
		OwnerSteamId = owner,
		HandSlot = 1,
		Items = [.. items],
	};

	private static CharacterItemMsg Item(string itemId, int slotIndex, params CharacterItemMsg[] contents) => new()
	{
		InstanceId = 1234,
		ItemId = itemId,
		SlotIndex = slotIndex,
		Condition = 75.5f,
		Favourited = true,
		Contents = [.. contents],
	};

	[Fact]
	public void MissingReadGameStatePermission_IsRefused()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using var hostScope = host;

		var gameState = EchoMod(host).Context!.GameState;

		Assert.False(gameState.CanRead, "ReadGameState is required: nothing is implicit.");
		Assert.False(gameState.TryGetPlayer(GuestId, out _));
	}

	[Fact]
	public void RunSnapshot_FollowsTheCommittedGenerationAndRequiresPermission()
	{
		using var world = ItemSimWorld.Create();
		var hostView = GameStateMod(world.Host).Context!.GameState;
		var guestView = GameStateMod(world.G1).Context!.GameState;
		Assert.False(hostView.TryGetRun(out _));
		Assert.False(guestView.TryGetRun(out _));
		WorldGenerationReports.CommitRun(world.Host, layerIndex: 0);
		world.Driver.Tick(33);
		Assert.False(EchoMod(world.Host).Context!.GameState.TryGetRun(out _));
		Assert.True(guestView.TryGetRun(out var before));
		Assert.Equal(0, before.BiomeDepth);

		var authority = world.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var next = authority.QueryRun()! with { LayerIndex = 1, BiomeDepth = 2, EndlessLoops = 1 };
		Assert.True(authority.TryAdvanceLayer(world.Host.SteamId, next, out _, out _));
		world.Driver.Tick(33);
		Assert.True(hostView.TryGetRun(out var host));
		Assert.True(guestView.TryGetRun(out var guest));
		Assert.Equal(host.RunId, guest.RunId);
		Assert.Equal(1, guest.LayerIndex);
		Assert.Equal(2, guest.BiomeDepth);
		Assert.Equal(1, host.EndlessLoops);
		Assert.Equal(host.EndlessLoops, guest.EndlessLoops);
		Assert.False(guest.IsTutorial);
		Assert.Equal(0, before.LayerIndex);
		Assert.Equal(0, before.EndlessLoops);
	}

	[Fact]
	public void WithPermission_ExposesRemotePlayerVitalsAndInventory()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using var hostScope = host;

		((ISessionControl)host.Session).FireRemoteSceneChanged(GuestId, true);
		host.Services.GetRequiredService<ICharacterDataControl>()
			.FireCharacterDataReceived(GuestId, VitalsSnapshot(0, brainHealth: 42f));
		host.Services.GetRequiredService<ICharacterDataControl>()
			.FireCharacterDataReceived(GuestId, InventorySnapshot(
				0,
				Item("medkit", 0),
				Item("backpack", 1, Item("inner", 1))));

		Assert.True(host.Services.GetRequiredService<RemoteVitalsService>().TryGet(GuestId, out _), "vitals cache should be populated");
		Assert.True(host.Services.GetRequiredService<RemoteInventoryService>().TryGet(GuestId, out _), "inventory cache should be populated");

		var gameState = GameStateMod(host).Context!.GameState;

		Assert.True(gameState.CanRead);
		Assert.True(gameState.TryGetPlayer(GuestId, out var player));
		Assert.Equal(GuestId, player.SteamId);
		Assert.NotNull(player.Vitals);
		Assert.Equal(42f, player.Vitals.BrainHealth);
		Assert.Equal(80f, player.Vitals.Stamina);
		Assert.NotNull(player.Inventory);
		Assert.Equal(2, player.Inventory.Count);
		Assert.Equal(1, player.Inventory.HandSlot);
		Assert.Same(player.Inventory.Items[0], player.Inventory.HeldItem);
		Assert.Equal("medkit", player.Inventory.Items[0].ItemId);
		Assert.Equal(75.5f, player.Inventory.Items[0].Condition);
		Assert.True(player.Inventory.Items[0].Favourited);
		Assert.Equal(1234UL, player.Inventory.Items[0].InstanceId);
		Assert.Equal("inner", player.Inventory.Items[1].Contents[0].ItemId);
	}

	[Theory]
	[InlineData(0, null)]
	[InlineData(1, "wrench")]
	[InlineData(2, "backpack")]
	[InlineData(3, null)]
	[InlineData(6, "spare")]
	public void HandLookupDecodesTheSelectedSlotAndIgnoresWornAndNestedItems(int hand, string? expected)
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using var hostScope = host;
		using var guestScope = guest;
		var snapshot = InventorySnapshot(0, Item("shirt", -2), Item("backpack", 1, Item("inner", 2)),
			Item("wrench", 0), Item("spare", 5));
		snapshot.HandSlot = hand;
		host.Services.GetRequiredService<ICharacterDataControl>().FireCharacterDataReceived(GuestId, snapshot);
		var game = GameStateMod(host).Context!.GameState;
		Assert.True(game.TryGetPlayer(GuestId, out var player));
		Assert.NotNull(player.Inventory);
		Assert.Equal(hand, player.Inventory.HandSlot);
		Assert.Equal(expected, player.Inventory.HeldItem?.ItemId);
	}

	[Fact]
	public void Guest_ExposesHostPlayerState()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			((ISessionControl)guest.Session).FireRemoteSceneChanged(HostId, true);
			guest.Services.GetRequiredService<ICharacterDataControl>()
				.FireHostCharacterDataReceived(VitalsSnapshot(0, brainHealth: 88f));
			guest.Services.GetRequiredService<ICharacterDataControl>()
				.FireHostCharacterDataReceived(InventorySnapshot(0, Item("rifle", -2)));

			var gameState = GameStateMod(guest).Context!.GameState;

			Assert.True(gameState.CanRead);
			Assert.True(gameState.TryGetPlayer(HostId, out var player));
			Assert.Equal(HostId, player.SteamId);
			Assert.Equal(88f, player.Vitals!.BrainHealth);
			Assert.Equal("rifle", player.Inventory!.Items[0].ItemId);
			Assert.Equal(-2, player.Inventory.Items[0].SlotIndex);
		}
	}

	[Fact]
	public void TryGetPlayer_ReturnsFalse_WhenNoSnapshotHasArrived()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using var hostScope = host;

		var gameState = GameStateMod(host).Context!.GameState;

		Assert.False(gameState.TryGetPlayer(GuestId, out _));
	}

	[Fact]
	public void RemoteLeavingWorld_RemovesTheProjection()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using var hostScope = host;

		((ISessionControl)host.Session).FireRemoteSceneChanged(GuestId, true);
		host.Services.GetRequiredService<ICharacterDataControl>()
			.FireCharacterDataReceived(GuestId, VitalsSnapshot(0, brainHealth: 55f));

		var gameState = GameStateMod(host).Context!.GameState;
		Assert.True(gameState.TryGetPlayer(GuestId, out _));

		((ISessionControl)host.Session).FireRemoteSceneChanged(GuestId, false);

		Assert.False(gameState.TryGetPlayer(GuestId, out _));
	}
}
