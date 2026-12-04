using System.Linq;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class CharacterReconnectAdoptionTests
{
	private const ulong NewPeer = 3001;
	private const ulong OldPeer = 2001;
	private const ulong OtherPeer = 4001;
	private const string OldIdentity = "11111111111111111111111111111111";
	private const string OtherIdentity = "22222222222222222222222222222222";

	private static ReconnectCandidate Candidate(ulong peer, string name = "Guest", string identity = "", bool inWorld = false, bool handshaken = true) =>
		new(peer, name, handshaken, inWorld, identity);

	private static ulong? Find(ReconnectCandidate returning, ReconnectCandidate[] members, params ReconnectCandidate[] saved) =>
		CharacterReconnectAdoption.FindSource(returning, members, saved.ToDictionary(row => row.PeerId));

	[Fact]
	public void OneLegacySameNameOutOfWorld_IsTheReconnect()
	{
		var old = Candidate(OldPeer, " guest ");
		Assert.Equal(OldPeer, Find(Candidate(NewPeer), [old], old));
	}

	[Fact]
	public void OldOwnerStillInWorld_RefusesEvenWithoutASnapshot()
	{
		var old = Candidate(OldPeer, identity: OldIdentity, inWorld: true);
		var departed = Candidate(OtherPeer, identity: OldIdentity);
		Assert.Null(Find(Candidate(NewPeer, identity: OldIdentity), [old], departed));
	}

	[Fact]
	public void PresentAndDepartedMatches_AreAmbiguous()
	{
		var old = Candidate(OldPeer, identity: OldIdentity);
		var departed = Candidate(OtherPeer, identity: OldIdentity);
		Assert.Null(Find(Candidate(NewPeer, identity: OldIdentity), [old], old, departed));
	}

	[Fact]
	public void OldPresenceWithoutASavedCharacter_IsNotAdopted() =>
		Assert.Null(Find(Candidate(NewPeer), [Candidate(OldPeer)]));

	[Fact]
	public void EmptyLegacyDisplayName_NeverMatches()
	{
		var old = Candidate(OldPeer, " ");
		Assert.Null(Find(Candidate(NewPeer, " "), [old], old));
	}

	[Fact]
	public void OldPresenceNotHandshaken_IsNotAdopted()
	{
		var old = Candidate(OldPeer, handshaken: false);
		Assert.Null(Find(Candidate(NewPeer), [old], old));
	}

	[Fact]
	public void OwnEarlyReport_DoesNotShadowItsDepartedRow()
	{
		var returning = Candidate(NewPeer, "Renamed", OldIdentity);
		var old = Candidate(OldPeer, "Original", OldIdentity);
		var other = Candidate(OtherPeer, "Renamed", OtherIdentity, inWorld: true);
		Assert.Equal(OldPeer, Find(returning, [returning, other], old, other, returning));
	}

	[Theory]
	[InlineData(OldIdentity, OtherIdentity)]
	[InlineData(OldIdentity, "")]
	[InlineData("", OtherIdentity)]
	public void KnownIdentityCannotBeOverriddenBySameName(string oldId, string newId)
	{
		var old = Candidate(OldPeer, identity: oldId);
		var returning = Candidate(NewPeer, identity: newId);
		Assert.Null(Find(returning, [old], old));
		Assert.Null(Find(returning, [], old));
	}
}
