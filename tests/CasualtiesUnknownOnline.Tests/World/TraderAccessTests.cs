using System;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Xunit;
using static CasualtiesUnknownOnline.Tests.World.TradeStockMachineTests;

namespace CasualtiesUnknownOnline.Tests.World;

public sealed class TraderAccessTests
{
	[Theory]
	[InlineData(200f, 0f)]
	[InlineData(900f, 100f)]
	public void UnavailableTraderCannotSellOrPenalize(float health, float hostility)
	{
		var state = NewStock() with { BuildHealth = health, Hostility = hostility };
		Assert.Equal((false, state), TradeStockMachine.TryPurchase(state, 0, 5));
		Assert.Equal((false, state), TradeStockMachine.TryPurchase(state, 0, 150));
		Assert.Equal((false, state), TradeStockMachine.TryPurchase(state, 0, 5, declinedByBuyer: true));
		Assert.Equal(state, TradeStockMachine.Threaten(state, false, 0.8f, 2));
	}

	[Fact]
	public void ADeclineCannotChargeOrPenalizeAnExpiredListing()
	{
		var state = NewStock() with { Items = [] };
		Assert.Equal((false, state), TradeStockMachine.TryPurchase(state, 0, 10, declinedByBuyer: true));
	}

	[Fact]
	public void ThreatBelowTheNativeButtonThresholdCannotRollAgain()
	{
		var state = NewStock() with { Reputation = 38.67f };
		var warning = TradeStockMachine.Threaten(state, false, 0.5f, 2);
		Assert.Equal(11.601f, warning.Reputation, 3);
		Assert.Equal(warning, TradeStockMachine.Threaten(warning, false, 0.2f, 2));
	}

	// ---- Threaten (TraderScript.cs:517-545) ----

	[Fact]
	public void Threaten_CutsReputationFirst()
	{
		var state = NewStock();

		var result = TradeStockMachine.Threaten(state, hasGun: false, outcomeRoll: 0.5f, freeRoll: 0);

		Assert.True(Math.Abs(15f - result.Reputation) < 0.001f, "×0.3 BEFORE the outcome branches (float 50 × 0.3 = 15.000001)");
		Assert.True(0f == result.Hostility, "0.5 is in the no-outcome band");
		Assert.Equal(1, result.FreeAmount);
	}

	[Fact]
	public void Threaten_HighRollWithGun_GrantsFreeItems()
	{
		var strong = NewStock() with { Reputation = 200f };

		// Without the gun, roll 0.8 stays 0.8 → free items (200×0.3=60 > 30).
		var result = TradeStockMachine.Threaten(strong, hasGun: false, outcomeRoll: 0.8f, freeRoll: 3);

		Assert.Equal(1 + 3, result.FreeAmount);

		// With the gun, roll 0.2 lerps to 0.4 — below 0.6, no free items.
		var gunned = TradeStockMachine.Threaten(strong, hasGun: true, outcomeRoll: 0.2f, freeRoll: 3);
		Assert.Equal(1, gunned.FreeAmount);
	}

	[Fact]
	public void Threaten_LowRoll_Hostility()
	{
		var state = NewStock();

		var result = TradeStockMachine.Threaten(state, hasGun: false, outcomeRoll: 0.2f, freeRoll: 0);

		Assert.Equal(100f, result.Hostility);
		Assert.True(Math.Abs(15f - result.Reputation) < 0.001f, "50 × 0.3 = 15.000001 in float");
	}

	[Fact]
	public void Threaten_ActingDuneMultipliesTheAdjustedRoll()
	{
		var state = NewStock() with { Reputation = 150f };
		var result = TradeStockMachine.Threaten(state, true, 0.3f, 3, dune: true);
		Assert.Equal(4, result.FreeAmount);
	}

	[Fact]
	public void Threaten_Cannibal_HalvesTheRoll()
	{
		var state = NewStock() with { Character = 2, Reputation = 200f };

		// 0.8 → ×0.5 = 0.4 — under 0.6, so no free items despite the strong rep.
		var result = TradeStockMachine.Threaten(state, hasGun: false, outcomeRoll: 0.8f, freeRoll: 3);

		Assert.Equal(1, result.FreeAmount);
	}

	[Fact]
	public void Threaten_StrongRollButWeakReputation_NoFreeItems()
	{
		var state = NewStock(); // rep 50 × 0.3 = 15 ≤ 30

		var result = TradeStockMachine.Threaten(state, hasGun: false, outcomeRoll: 0.8f, freeRoll: 3);

		Assert.True(1 == result.FreeAmount, "the roll succeeded but the reputation gate (rep > 30) failed");
	}
}
