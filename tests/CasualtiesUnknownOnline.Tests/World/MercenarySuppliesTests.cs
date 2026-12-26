using System.Linq;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

public sealed class MercenarySuppliesTests
{
	[Fact]
	public void ANewSiteCountsEachParticipantOnceDuringTheLayerTransition()
	{
		var playing = new MemberPresenceTable.MemberPresence { SteamId = 2, Handshaken = true, InWorld = true };
		var loading = new MemberPresenceTable.MemberPresence { SteamId = 3, Handshaken = true };
		var departed = new MemberPresenceTable.MemberPresence { SteamId = 4, Handshaken = true, CompletedWorldEntry = true };
		var pending = new MemberPresenceTable.MemberPresence { SteamId = 5 };
		var self = new MemberPresenceTable.MemberPresence { SteamId = 1, Handshaken = true, InWorld = true };
		Assert.Equal(1, MercenarySupplies.ChipsPerSite(false, 1, [playing, loading]));
		Assert.Equal(1, MercenarySupplies.ChipsPerSite(true, 1, []));
		Assert.Equal(2, MercenarySupplies.ChipsPerSite(true, 1, [playing]));
		Assert.Equal(3, MercenarySupplies.ChipsPerSite(true, 1, [playing, loading, self, playing, departed, pending]));
	}

	[Fact]
	public void LargePartiesHaveOneChipPerDistinctMember()
	{
		var members = Enumerable.Range(1, 32).Select(id => new MemberPresenceTable.MemberPresence
		{
			SteamId = (ulong)id,
			Handshaken = true,
			InWorld = true,
		});
		Assert.Equal(32, MercenarySupplies.ChipsPerSite(true, 1, members.Reverse()));
	}

	[Theory]
	[InlineData(1, "regenerationchip")]
	[InlineData(2, "capacitorchip")]
	[InlineData(3, "swapchip")]
	[InlineData(4, "rejuvenationchip")]
	[InlineData(6, "aichip")]
	[InlineData(8, "kineticchip")]
	public void OnlyTheNativeIngredientForThisDepthCanBelongToTheSite(int depth, string id)
	{
		Assert.True(MercenarySupplies.IsSiteChip(depth, id));
		Assert.False(MercenarySupplies.IsSiteChip(0, id));
		Assert.False(MercenarySupplies.IsSiteChip(depth, "nanotechscanner"));
		Assert.False(MercenarySupplies.IsSiteChip(depth, "manualdefibrillator"));
		Assert.False(MercenarySupplies.IsSiteChip(depth, "mercscarf"));
	}
}
