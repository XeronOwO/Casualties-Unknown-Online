using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Persistence;

/// <summary>
/// A continue binds only the stored characters a PRESENT peer claims (decision 162: an absent
/// member joins as a NEW character). The kernel rows the absent character carried must not enter
/// the restored table — nothing in this session will ever answer them, and every later custody
/// read and save inherits them (2026-11-08, batch <c>20261108-a</c>: four
/// <c>RowWithoutObject:Carried</c> rows for the member's pre-cut ids).
/// </summary>
public class WorldContinueUnclaimedCharacterTests
{
	private const ulong HostId = 1001UL;
	private const ulong GuestId = 2002UL;
	private const ulong HostItemId = 100UL;
	private const ulong GuestItemId = 200UL;

	[Fact]
	public void TransportRoundTrip_RebindsBothInventoriesBeforeTheNextCut()
	{
		using var steam = WorldSaveFixture.Create("owner-steam");
		steam.Session.AddMember(GuestId, "Guest");
		Assert.True(steam.Service.TryBeginRun(isTutorial: false));
		Assert.True(steam.Kernel.TryStartRun(HostId, WorldSaveCaptureTests.Run(layerIndex: 0), out _, out _));
		var host = WorldSaveCaptureTests.Character(HostItemId, "bag");
		host.Items[0].Contents = [new CharacterItemMsg { InstanceId = 101, ItemId = "water", Condition = 0.5f }];
		var guest = WorldSaveCaptureTests.Character(GuestItemId, "rope");
		steam.Characters.SaveCharacterData(GuestId, guest);
		Assert.True(steam.Kernel.TryUpdatePlayerStatus(HostId, new PlayerState(HostId, true, true), out _, out _));
		Assert.True(steam.Kernel.TryUpdatePlayerStatus(HostId, new PlayerState(GuestId, true, true), out _, out _));
		Assert.True(steam.Kernel.TrySpawnCarried(HostId, HostItemId, "bag", host.Items[0], out _, out _));
		Assert.True(steam.Kernel.TrySyncContainerFacts(HostId, host.Items[0], out _, out _));
		Assert.True(steam.Kernel.TrySpawnCarried(GuestId, GuestItemId, "rope", guest.Items[0], out _, out _));
		steam.Kernel.ObserveCarriedSpawn(GuestId, 301, "splint");
		Assert.True(steam.Kernel.TryApplyLimb(GuestId, 301, new(GuestId), 3, null, out _, out _));
		Assert.True(steam.Kernel.TrySetPlayerCarry(HostId, HostId, GuestId, out _, out _));
		Assert.True(WorldSaveCaptureTests.MenuReturnCut(steam, host).Captured);
		Assert.True(steam.Repository.Repository.SetLastOpenedWorld(steam.WorldId));

		using var ip = WorldSaveFixture.Create("owner-ip", ipDirect: true, hostId: 1, repository: steam.Repository);
		var links = new CharacterAccountLinks(NullLogger.Instance);
		var hostKey = IpDirectIdentity.Open(null);
		var guestKey = IpDirectIdentity.Open(null);
		Assert.True(links.Link(hostKey.Fingerprint, HostId));
		Assert.True(links.Verify(CharacterAccountLinks.Proof(guestKey, 42, HostId, GuestId), 42, HostId, GuestId));
		ip.Identity.Owners[1] = links.ForDirect(hostKey.Fingerprint);
		ip.Identity.Owners[2] = links.ForDirect(guestKey.Fingerprint);
		ip.Session.AddMember(2, "Renamed guest");
		Assert.True(ip.Service.TryContinue(out var first), first.Summary);
		AssertOwners(ip, 1, 2);
		Assert.True(ip.Kernel.TryUpdatePlayerStatus(1, new PlayerState(3, true, true), out _, out _));
		Assert.True(WorldSaveCaptureTests.MenuReturnCut(ip, first.LocalCharacter).Captured);
		Assert.True(ip.Repository.Repository.SetLastOpenedWorld(ip.WorldId));

		using var back = steam.Restart("owner-back");
		back.Session.AddMember(GuestId, "Guest");
		Assert.True(back.Service.TryContinue(out var second), second.Summary);
		AssertOwners(back, HostId, GuestId);
		Assert.Equal(101ul, Assert.Single(Assert.Single(second.LocalCharacter!.Items).Contents).InstanceId);
		Assert.Equal(GuestItemId, Assert.Single(back.Characters.GetSavedCharacter(GuestId)!.Items).InstanceId);
	}

	private static void AssertOwners(WorldSaveFixture fixture, ulong host, ulong guest)
	{
		var rows = fixture.Kernel.QueryItems();
		Assert.Equal(ItemLocation.Carried(new(host)), rows[HostItemId].Location);
		Assert.Equal(ItemLocation.Contained(new(host), HostItemId), rows[101].Location);
		Assert.Equal(ItemLocation.Carried(new(guest)), rows[GuestItemId].Location);
		Assert.Equal(ItemLocation.Applied(new(guest), 3), rows[301].Location);
		var players = fixture.Kernel.QueryPlayers()!.Players;
		Assert.Contains(players, p => p.SteamId == host && p.CarrierOfSteamId == guest);
		Assert.Contains(players, p => p.SteamId == guest && p.CarriedBySteamId == host);
	}

	[Fact]
	public void ConflictingClaimsWithholdTheInventoryEvenWhenTheOldRouteIsPresent()
	{
		using var saved = WorldSaveFixture.Create("conflicting-inventory");
		saved.Session.AddMember(GuestId, "Friend");
		CutAtLayerEndWithCarriedRows(saved);
		using var next = saved.Restart("conflicting-inventory-restart");
		next.Session.AddMember(GuestId, "Friend");
		next.Session.AddMember(3003, "Twin");
		next.Identity.Owners[3003] = saved.Identity.CharacterOwners(GuestId);
		Assert.True(next.Service.TryContinue(out var result), result.Summary);
		Assert.Null(next.Characters.GetSavedCharacter(GuestId));
		Assert.Null(next.Characters.GetSavedCharacter(3003));
		Assert.False(next.Kernel.QueryItems().ContainsKey(GuestItemId));
		Assert.True(next.Kernel.QueryItems().ContainsKey(HostItemId));
	}

	[Fact]
	public void Continue_DropsTheCarriedRowsOfACharacterNoPresentPeerClaims()
	{
		using var fixture = WorldSaveFixture.Create("continue-unclaimed-rows");
		fixture.Session.AddMember(GuestId, "Guest");
		CutAtLayerEndWithCarriedRows(fixture);

		// The guest is NOT a member of the restarted session: the key it wrote is unclaimed.
		using var restarted = fixture.Restart("continue-unclaimed-rows-restart");
		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		var rows = restarted.Kernel.QueryItems();
		Assert.False(rows.ContainsKey(GuestItemId), "the unclaimed character's carried row must not enter the restored table");
		Assert.True(rows.ContainsKey(HostItemId), "the claimed character's carried row must survive the restore");
	}

	private static void CutAtLayerEndWithCarriedRows(WorldSaveFixture fixture)
	{
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		Assert.True(fixture.Kernel.TryStartRun(HostId, WorldSaveCaptureTests.Run(layerIndex: 0), out _, out _));

		var host = WorldSaveCaptureTests.Character(HostItemId, "bag");
		var guest = WorldSaveCaptureTests.Character(GuestItemId, "rope");
		fixture.Characters.SaveHostCharacterData(host);
		fixture.Characters.SaveCharacterData(GuestId, guest);

		Assert.True(fixture.Kernel.TrySpawnCarried(HostId, HostItemId, "bag", host.Items[0], out _, out var hostRejection), $"{hostRejection}");
		Assert.True(fixture.Kernel.TrySpawnCarried(GuestId, GuestItemId, "rope", guest.Items[0], out _, out var guestRejection), $"{guestRejection}");

		Assert.True(fixture.Kernel.TryAdvanceLayer(HostId, WorldSaveCaptureTests.Run(layerIndex: 1), out _, out _));
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(fixture.WorldId));
	}
}
