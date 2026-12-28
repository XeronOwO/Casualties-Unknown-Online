using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

public sealed class StartingGiftTests
{
	[Fact]
	public void NoSiteOrUnverifiedPeer_CannotCreateAnAllocation()
	{
		var identity = new FakeTransportIdentity { LocalPeerId = 7 };
		var gifts = new StartingGifts(identity);
		Assert.Null(gifts.Owner(7));
		Assert.Null(gifts.Capture());
		Assert.False(gifts.Reserve(PlayerKey.ForSteam(7), 1));
		gifts.Start(8f, -2f);
		Assert.Equal(PlayerKey.ForSteam(7), gifts.Owner(0));
		identity.Owners[9] = [];
		Assert.Null(gifts.Owner(9));
		Assert.False(gifts.Reserve("invalid", 1));
		Assert.False(gifts.Reserve(gifts.Owner(7)!, 0));
	}

	[Fact]
	public void SameSite_OneWorldObjectPerOwner_AcrossAliasChangesAndContinue()
	{
		var identity = new FakeTransportIdentity();
		var gifts = new StartingGifts(identity);
		gifts.Start(12f, 5f);
		gifts.Start(2f, 9f);
		Assert.True(gifts.Reserve(gifts.Owner(1)!, 11));
		Assert.True(gifts.Reserve(gifts.Owner(2)!, 12));
		Assert.False(gifts.Reserve(gifts.Owner(1)!, 13));
		Assert.False(gifts.Reserve(gifts.Owner(3)!, 12));
		gifts.Collected(11);
		var saved = gifts.Capture();
		gifts.Collected(12);
		gifts.Restore(saved);
		Assert.Equal((12f, 5f), gifts.Site);
		Assert.True(gifts.TryFind(gifts.Owner(1)!, out var claimed));
		Assert.Equal(0UL, claimed);
		Assert.False(gifts.Reserve(gifts.Owner(1)!, 14));
		identity.Owners[9] = [PlayerKey.ForDirect(new string('a', 64)), PlayerKey.ForSteam(2)];
		Assert.True(gifts.TryFind(gifts.Owner(9)!, out var restored));
		Assert.Equal(12UL, restored);
		Assert.True(gifts.AllowsPickup(12, 9, 9));
		identity.Owners[10] = [PlayerKey.ForSteam(1), PlayerKey.ForSteam(2)];
		Assert.Null(gifts.Owner(10));
		Assert.False(gifts.AllowsPickup(12, 10, 10));
		Assert.True(gifts.Reserve(gifts.Owner(3)!, 13));
	}

	[Fact]
	public void HostRejectsTakingAnotherGift_AndReleasesItOnlyOnSuccessfulPickup()
	{
		var kernel = new ItemKernelAuthority(NullLogger<ItemKernelAuthority>.Instance, new FakeTransportIdentity());
		kernel.Gifts.Start(0f, 0f);
		Assert.True(kernel.Gifts.Reserve(kernel.Gifts.Owner(2)!, 11));
		Assert.False(kernel.TryPickup(2, 11, new ActorId(2), out _, out _));
		kernel.ObserveSpawn(1, 11, "present", 0f, 0f);
		Assert.False(kernel.TryPickup(1, 11, new ActorId(1), out _, out var rejection));
		Assert.Equal(RejectionReason.NotAuthorized, rejection!.Reason);
		Assert.False(kernel.TryPickup(2, 11, new ActorId(3), out _, out _));
		Assert.True(kernel.TryPickup(2, 11, new ActorId(2), out _, out _));
		Assert.True(kernel.TryDrop(2, 11, ItemLocation.World(1f, 1f), new CharacterItemMsg { ItemId = "present" }, out _, out _));
		Assert.True(kernel.TryPickup(1, 11, new ActorId(1), out _, out _));
		Assert.False(kernel.Gifts.Reserve(kernel.Gifts.Owner(2)!, 12));
		kernel.ResetSessionState();
		Assert.Null(kernel.Gifts.Capture());
	}

	[Fact]
	public void OrdinaryPresents_DoNotEstablishASiteOrRequireAnAllocation()
	{
		var kernel = new ItemKernelAuthority(NullLogger<ItemKernelAuthority>.Instance);
		kernel.ObserveSpawn(1, 22, "present", 1f, 2f);
		Assert.True(kernel.TryPickup(3, 22, new ActorId(3), out _, out _));
		Assert.Null(kernel.Gifts.Site);
	}
}
