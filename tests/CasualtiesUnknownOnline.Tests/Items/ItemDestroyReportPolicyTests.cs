using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

public sealed class ItemDestroyReportPolicyTests
{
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
