using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Permissions;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.IO;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

/// <summary>
/// The host's cheat-permission roster in isolation: who it holds, the standings it
/// refuses to hold, and the session boundary that drops it. The replicated half (the
/// announcement reaching a member) and the two-sided verdict are pinned over the real
/// stack by <see cref="CheatPermissionReplicationTests"/> and the console suites.
///
/// <para>
/// An unverified direct connection must never be enough to acquire a grant.
/// </para>
/// </summary>
public class CheatPermissionsTests
{
	private const ulong Host = 1001;
	private const ulong Guest = 2001;
	private const ulong Other = 3001;

	[Fact]
	public void AFreshSession_GrantsNobody()
	{
		var roster = Roster(out _);

		Assert.False(roster.IsGranted(Guest));
		Assert.Empty(roster.Granted);
	}

	[Fact]
	public void Grant_AddsTheMember_AndRevokeTakesItBack()
	{
		var roster = Roster(out var session);
		session.AddMember(Guest, "bob");

		Assert.True(roster.Grant(Guest, out var refusal), refusal);
		Assert.True(roster.IsGranted(Guest));
		Assert.False(roster.IsWhitelisted(Guest), "a session grant must not silently create a permanent whitelist entry");
		Assert.Equal([Guest], roster.Granted);

		Assert.True(roster.Revoke(Guest, out refusal), refusal);
		Assert.False(roster.IsGranted(Guest));
		Assert.Empty(roster.Granted);
	}

	[Fact]
	public void TheRoster_IsSorted_SoTheAnnouncementDoesNotMoveWhenOnlyTheOrderDid()
	{
		var roster = Roster(out var session);
		session.AddMember(Guest, "bob");
		session.AddMember(Other, "carol");

		roster.Grant(Other, out _);
		roster.Grant(Guest, out _);

		Assert.Equal([Guest, Other], roster.Granted);
	}

	[Fact]
	public void TheHostItself_IsRefusedByName_BecauseItsStandingIsTheOnlineSwitch()
	{
		var roster = Roster(out _);

		Assert.False(roster.Grant(Host, out var refusal));
		Assert.Contains("online switch", refusal);
		Assert.False(roster.IsGranted(Host));
	}

	[Fact]
	public void APeerThatIsNotAHandshakenMember_IsRefused()
	{
		var roster = Roster(out var session);
		session.AddMember(Guest, "bob", handshaken: false);

		Assert.False(roster.Grant(Guest, out var refusal));
		Assert.Contains("not a handshaken member", refusal);

		Assert.False(roster.Grant(9999, out refusal));
		Assert.Contains("not a handshaken member", refusal);
	}

	[Fact]
	public void AnUnverifiedIpDirectPeer_CannotReceiveAGrant()
	{
		var roster = Roster(out var session, ipDirect: true);
		session.AddMember(Guest, "bob");

		Assert.False(roster.CanManage(Guest));

		Assert.False(roster.Grant(Guest, out var refusal));
		Assert.Contains("IP-direct", refusal);
		Assert.False(roster.IsGranted(Guest));
	}

	[Fact]
	public void AVerifiedIpDirectPeer_CanReceiveAGrant()
	{
		var transport = new FakeTransportIdentity { IsIpDirect = true, LocalPeerId = Host };
		transport.VerifiedFingerprints[Guest] = "guest-key";
		var session = new FakeSessionControl { Role = SessionRole.Host, LocalSteamId = Host, HostSteamId = Host, SessionActive = true };
		session.AddMember(Guest, "bob");
		var roster = new CheatPermissions(session, transport, NullLogger<CheatPermissions>.Instance);

		Assert.True(roster.CanManage(Guest));
		Assert.True(roster.AddToWhitelist(Guest, out var refusal), refusal);
		Assert.True(roster.Grant(Guest, out refusal), refusal);
		Assert.True(roster.IsGranted(Guest));
	}

	[Fact]
	public void NoActiveSession_EditsNothing()
	{
		var roster = Roster(out var session);
		session.AddMember(Guest, "bob");
		session.SessionActive = false;

		Assert.False(roster.Grant(Guest, out var refusal));
		Assert.Contains("while its session runs", refusal);
	}

	[Fact]
	public void AHostThatBecameAMember_EditsNothing()
	{
		var roster = Roster(out var session);
		session.AddMember(Guest, "bob");
		Assert.True(roster.Grant(Guest, out _));

		// A grant an old host made survives on that object only until its own session end;
		// what matters here is that a process which is not the host cannot edit a roster.
		session.Role = SessionRole.Guest;
		Assert.False(roster.Grant(Guest, out var refusal));
		Assert.Contains("Only the host", refusal);
	}

	[Fact]
	public void TheSessionEnding_DropsTheRoster()
	{
		var roster = Roster(out var session);
		session.AddMember(Guest, "bob");
		Assert.True(roster.Grant(Guest, out _));

		session.FireSessionEnded();

		Assert.Empty(roster.Granted);
		Assert.False(roster.IsGranted(Guest), "a grant belongs to the session that made it");
	}

	[Fact]
	public void AGrantAlreadyHeld_IsRefusedByName()
	{
		var roster = Roster(out var session);
		session.AddMember(Guest, "bob");
		Assert.True(roster.Grant(Guest, out _));

		Assert.False(roster.Grant(Guest, out var refusal));
		Assert.Contains("already holds", refusal);
	}

	[Fact]
	public void ARevokeWithNoGrant_IsRefusedByName()
	{
		var roster = Roster(out var session);
		session.AddMember(Guest, "bob");

		Assert.False(roster.Revoke(Guest, out var refusal));
		Assert.Contains("does not hold", refusal);
	}

	[Fact]
	public void Grant_PersistsWhitelist_AndRevokeLeavesIt()
	{
		var path = Path.Combine(TestScratch.Root, "cuo-tests", "cheat-whitelist", Guid.NewGuid().ToString("N"), "whitelist.bin");
		var session = new FakeSessionControl { Role = SessionRole.Host, LocalSteamId = Host, HostSteamId = Host, SessionActive = true };
		var roster = new CheatPermissions(
			session,
			new FakeTransportIdentity { LocalPeerId = Host },
			new CheatPermissionFileStore(path, NullLogger<CheatPermissionFileStore>.Instance),
			NullLogger<CheatPermissions>.Instance);
		session.AddMember(Guest, "bob");

		Assert.True(roster.CanManage(Guest));
		Assert.True(roster.AddToWhitelist(Guest, out var refusal), refusal);
		Assert.True(roster.Grant(Guest, out refusal), refusal);
		Assert.True(roster.IsWhitelisted(Guest));
		Assert.True(roster.Revoke(Guest, out refusal), refusal);
		Assert.False(roster.IsGranted(Guest));
		Assert.True(roster.IsWhitelisted(Guest), "revoke removes the session grant, not the host-local whitelist");

		var reloaded = new CheatPermissions(
			session,
			new FakeTransportIdentity { LocalPeerId = Host },
			new CheatPermissionFileStore(path, NullLogger<CheatPermissionFileStore>.Instance),
			NullLogger<CheatPermissions>.Instance);
		Assert.True(reloaded.IsWhitelisted(Guest));
	}

	[Fact]
	public void WhitelistedMember_IsAutoGrantedOnAdmission()
	{
		var path = Path.Combine(TestScratch.Root, "cuo-tests", "cheat-whitelist", Guid.NewGuid().ToString("N"), "whitelist.bin");
		var session = new FakeSessionControl { Role = SessionRole.Host, LocalSteamId = Host, HostSteamId = Host, SessionActive = true };
		var store = new CheatPermissionFileStore(path, NullLogger<CheatPermissionFileStore>.Instance);
		Assert.True(store.Save([Guest]));
		var roster = new CheatPermissions(session, new FakeTransportIdentity { LocalPeerId = Host }, store, NullLogger<CheatPermissions>.Instance);

		session.AddMember(Guest, "bob");
		session.FireMemberAdded(Guest);

		Assert.True(roster.IsWhitelisted(Guest));
		Assert.True(roster.IsGranted(Guest));
	}

	[Fact]
	public void AWhitelistedVerifiedIpDirectMember_IsAutoGrantedOnAdmission()
	{
		const ulong Unverified = 3001;
		var path = Path.Combine(TestScratch.Root, "cuo-tests", "cheat-whitelist", Guid.NewGuid().ToString("N"), "whitelist.bin");
		var session = new FakeSessionControl { Role = SessionRole.Host, LocalSteamId = Host, HostSteamId = Host, SessionActive = true };
		var store = new CheatPermissionFileStore(path, NullLogger<CheatPermissionFileStore>.Instance);
		Assert.True(store.Save([Guest, Unverified]));
		var transport = new FakeTransportIdentity { IsIpDirect = true, LocalPeerId = Host };
		transport.VerifiedFingerprints[Guest] = "guest-key";
		var roster = new CheatPermissions(session, transport, store, NullLogger<CheatPermissions>.Instance);

		session.AddMember(Guest, "bob");
		session.FireMemberAdded(Guest);
		session.AddMember(Unverified, "mallory");
		session.FireMemberAdded(Unverified);

		Assert.True(roster.IsGranted(Guest));
		Assert.False(roster.IsGranted(Unverified), "a direct peer without a verified signing key cannot inherit a grant");
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void ContinueReappliesRememberedGrantsToPresentMembersAfterRestart(bool direct)
	{
		const ulong Late = 4001;
		const ulong Pending = 5001;
		const ulong Archived = 6001;
		var path = Path.Combine(TestScratch.Root, "cuo-tests", "cheat-whitelist", Guid.NewGuid().ToString("N"), "whitelist.bin");
		var store = new CheatPermissionFileStore(path, NullLogger<CheatPermissionFileStore>.Instance);
		Assert.True(store.Save([Guest, Late, Pending]));
		var session = new FakeSessionControl { Role = SessionRole.Host, LocalSteamId = Host, HostSteamId = Host, SessionActive = true };
		var transport = new FakeTransportIdentity { LocalPeerId = Host, IsIpDirect = direct };
		transport.VerifiedFingerprints[Guest] = "verified";
		transport.VerifiedFingerprints[Other] = "different";
		transport.VerifiedFingerprints[Late] = "late";
		transport.VerifiedFingerprints[Pending] = "pending";
		using var roster = new CheatPermissions(session, transport, store, NullLogger<CheatPermissions>.Instance);
		session.AddMember(Guest, "Player");
		session.FireMemberAdded(Guest);
		session.AddMember(Other, "Player");
		session.AddMember(Pending, "Pending", handshaken: false);
		Assert.True(roster.IsGranted(Guest));
		Assert.True(roster.Grant(Other, out _));

		roster.RestoreSessionGrants([Archived]);

		Assert.True(roster.IsGranted(Guest));
		Assert.False(roster.IsGranted(Other));
		Assert.False(roster.IsGranted(Pending));
		Assert.False(roster.IsGranted(Late));
		Assert.Equal(!direct, roster.IsGranted(Archived));
		Assert.Equal(direct ? new[] { Guest } : [Guest, Archived], roster.Granted);
		session.AddMember(Late, "Late");
		session.FireMemberAdded(Late);
		Assert.True(roster.IsGranted(Late));
		Assert.True(roster.RemoveFromWhitelist(Guest, out _));
		Assert.True(roster.IsGranted(Guest));
		roster.RestoreSessionGrants([]);
		Assert.Equal([Late], roster.Granted);
	}

	[Fact]
	public void ContinueDoesNotAnnounceAnUnverifiedDirectMember()
	{
		var session = new FakeSessionControl { Role = SessionRole.Host, LocalSteamId = Host, HostSteamId = Host, SessionActive = true };
		var transport = new FakeTransportIdentity { IsIpDirect = true, LocalPeerId = Host };
		transport.VerifiedFingerprints[Guest] = "verified";
		using var roster = new CheatPermissions(session, transport, NullLogger<CheatPermissions>.Instance);
		session.AddMember(Guest, "Member");
		Assert.True(roster.AddToWhitelist(Guest, out _));
		transport.VerifiedFingerprints.Clear();

		roster.RestoreSessionGrants([Guest]);

		Assert.Empty(roster.Granted);
	}

	[Fact]
	public void RestoringTheSameCharacterCannotCarryAnOperatorGrantAcrossTransports()
	{
		var transport = new FakeTransportIdentity { LocalPeerId = Host, IsIpDirect = true };
		transport.VerifiedFingerprints[Guest] = "verified";
		transport.Owners[Guest] = [$"steam-{Other}"];
		var session = new FakeSessionControl { Role = SessionRole.Host, LocalSteamId = Host, HostSteamId = Host, SessionActive = true };
		using var roster = new CheatPermissions(session, transport, NullLogger<CheatPermissions>.Instance);
		session.AddMember(Guest, "Twin");
		roster.RestoreSessionGrants([Other]);
		Assert.Empty(roster.Granted);
		Assert.False(roster.IsGranted(Guest));
		Assert.True(roster.Grant(Guest, out _));
		var archived = roster.CaptureSessionGrants();
		Assert.Empty(archived);

		transport.IsIpDirect = false;
		session.AddMember(Other, "Renamed");
		roster.RestoreSessionGrants(archived);
		Assert.False(roster.IsGranted(Other));
		Assert.False(roster.IsGranted(Guest));
	}

	[Fact]
	public void RestoringFromIpDirect_DropsArchivedSessionGrants()
	{
		var transport = new FakeTransportIdentity { LocalPeerId = Host, IsIpDirect = true };
		transport.VerifiedFingerprints[Guest] = "verified";
		var session = new FakeSessionControl { Role = SessionRole.Host, LocalSteamId = Host, HostSteamId = Host, SessionActive = true };
		using var roster = new CheatPermissions(session, transport, NullLogger<CheatPermissions>.Instance);
		session.AddMember(Guest, "bob");
		Assert.True(roster.Grant(Guest, out _));

		roster.RestoreSessionGrants([Guest]);

		Assert.Empty(roster.Granted);
		Assert.False(roster.IsGranted(Guest));
	}

	private static CheatPermissions Roster(out FakeSessionControl session, bool ipDirect = false)
	{
		session = new FakeSessionControl { Role = SessionRole.Host, LocalSteamId = Host, HostSteamId = Host, SessionActive = true };
		return new CheatPermissions(
			session,
			new FakeTransportIdentity { IsIpDirect = ipDirect, LocalPeerId = Host },
			NullLogger<CheatPermissions>.Instance);
	}
}
