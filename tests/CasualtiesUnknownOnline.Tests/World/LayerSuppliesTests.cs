using System.Linq;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

public sealed class LayerSuppliesTests
{
	[Fact]
	public void ANewSiteCountsEachParticipantOnceDuringTheLayerTransition()
	{
		var playing = new MemberPresenceTable.MemberPresence { SteamId = 2, Handshaken = true, InWorld = true };
		var loading = new MemberPresenceTable.MemberPresence { SteamId = 3, Handshaken = true };
		var departed = new MemberPresenceTable.MemberPresence { SteamId = 4, Handshaken = true, CompletedWorldEntry = true };
		var pending = new MemberPresenceTable.MemberPresence { SteamId = 5 };
		var self = new MemberPresenceTable.MemberPresence { SteamId = 1, Handshaken = true, InWorld = true };
		Assert.Equal(1, LayerSupplies.CopiesPerSite(false, 1, [playing, loading]));
		Assert.Equal(1, LayerSupplies.CopiesPerSite(true, 1, []));
		Assert.Equal(2, LayerSupplies.CopiesPerSite(true, 1, [playing]));
		Assert.Equal(3, LayerSupplies.CopiesPerSite(true, 1, [playing, loading, self, playing, departed, pending]));
	}

	[Theory]
	[InlineData(11, "saline", true)]
	[InlineData(10, "saline", false)]
	[InlineData(11, "waterbottle", false)]
	[InlineData(11, "capacitorchip", false)]
	public void OnlyTheLaboratoryCanStackSurgeryInjectors(int depth, string item, bool canStack)
	{
		Assert.Equal(canStack, LayerSupplies.CanStack(depth, item));
		Assert.False(LayerSupplies.IsSiteChip(depth, item));
	}

	[Fact]
	public void LargePartiesHaveOneCopyPerDistinctMember()
	{
		var members = Enumerable.Range(1, 32).Select(id => new MemberPresenceTable.MemberPresence
		{
			SteamId = (ulong)id,
			Handshaken = true,
			InWorld = true,
		});
		Assert.Equal(32, LayerSupplies.CopiesPerSite(true, 1, members.Reverse()));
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
		Assert.True(LayerSupplies.IsSiteChip(depth, id));
		Assert.True(LayerSupplies.CanStack(depth, id));
		Assert.False(LayerSupplies.IsSiteChip(0, id));
		Assert.False(LayerSupplies.IsSiteChip(depth, "nanotechscanner"));
		Assert.False(LayerSupplies.IsSiteChip(depth, "manualdefibrillator"));
		Assert.False(LayerSupplies.IsSiteChip(depth, "mercscarf"));
	}
}
