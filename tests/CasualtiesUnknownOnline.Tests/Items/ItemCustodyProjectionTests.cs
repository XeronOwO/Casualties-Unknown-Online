using CasualtiesUnknownOnline.GameAdapter.Items;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

public sealed class ItemCustodyProjectionTests
{
	[Theory]
	[InlineData(true, true, false, false, false)]
	[InlineData(false, false, false, false, false)]
	[InlineData(false, true, true, false, false)]
	[InlineData(false, true, false, true, false)]
	[InlineData(false, true, false, false, true)]
	public void DefersWhileWorldOrInventoryHandoverIsUnsettled(
		bool worldItemsPending,
		bool localInWorld,
		bool restorePending,
		bool wipePending,
		bool registrationDue)
	{
		Assert.True(ItemCustodyProjection.ShouldDefer(
			worldItemsPending, localInWorld, restorePending, wipePending, registrationDue));
	}

	[Fact]
	public void SamplesOnlyAfterTheSettledWorldHasACompletedInventoryRegistration()
	{
		Assert.False(ItemCustodyProjection.ShouldDefer(
			worldItemsPending: false,
			localInWorld: true,
			restorePending: false,
			wipePending: false,
			registrationDue: false));
	}
}
