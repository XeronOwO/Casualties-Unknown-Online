using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

public sealed class ItemDestroyReportPolicyTests
{
	[Theory]
	[InlineData(0f, true, true, true)]
	[InlineData(-0.1f, true, true, true)]
	[InlineData(0.01f, true, true, false)]
	[InlineData(0f, false, true, false)]
	[InlineData(0f, true, false, false)]
	[InlineData(float.NaN, true, true, false)]
	[InlineData(float.NegativeInfinity, true, true, false)]
	public void OnlyAnExhaustedNativeUseEndsWithOneRemoval(float condition, bool usable, bool destroyAtZero, bool spent) =>
		Assert.Equal(spent, ItemUseSync.EndsWithNativeRemoval(condition, usable, destroyAtZero));

	[Fact]
	public void ATerminalRowIsAlreadySettled()
	{
		var rows = new Dictionary<ulong, ItemState>
		{
			[7] = new(new ItemIdentity(7, "casualties_unknown:widget"), 2, ItemLocation.Terminal()),
		};

		Assert.True(ItemWorldSync.IsAlreadyTerminal(rows, 7));
	}

	[Fact]
	public void ALiveRowStillNeedsTheDestroyReport()
	{
		var rows = new Dictionary<ulong, ItemState>
		{
			[7] = new(new ItemIdentity(7, "casualties_unknown:widget"), 2, ItemLocation.World(1, 2)),
		};

		Assert.False(ItemWorldSync.IsAlreadyTerminal(rows, 7));
		Assert.False(ItemWorldSync.IsAlreadyTerminal(rows, 8));
	}
}
