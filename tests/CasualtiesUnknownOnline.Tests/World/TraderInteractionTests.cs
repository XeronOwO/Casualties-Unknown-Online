using System;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>Shared merchant state and the private outcome for each acting character.</summary>
public class TraderInteractionTests
{
	[Theory]
	[InlineData(10, 0)]
	[InlineData(0, 100)]
	public void AnUnavailableBargainCannotChangePrices(int attempts, int hostility)
	{
		var state = TradeStockMachineTests.NewStock() with { HaggleAmount = attempts, Hostility = hostility };

		var result = TradeStockMachine.Haggle(state, 20f, 20f, 6);

		Assert.Equal(state.Reputation, result.Reputation);
		Assert.Equal(state.HaggleAmount, result.HaggleAmount);
	}

	[Theory]
	[InlineData(0, 15, TraderReaction.BargainWon)]
	[InlineData(0, -15, TraderReaction.BargainLost)]
	[InlineData(0, 0, TraderReaction.BargainLost)]
	[InlineData(6, 14, TraderReaction.BargainWon)]
	[InlineData(7, 24, TraderReaction.NoReply)]
	[InlineData(9, -10, TraderReaction.NoReply)]
	public void BargainUsesOneRollForPricesAndTheSkillAward(int attempts, float roll, TraderReaction expected)
	{
		var stock = TradeStockMachineTests.NewStock() with { HaggleAmount = attempts };
		var request = new TraderActionMsg { Action = TraderActionKind.Haggle };
		var (result, reaction) = TradeStockMachine.Interact(stock, request, roll);
		Assert.Equal(expected, reaction);
		Assert.Equal(attempts + 1, result.HaggleAmount);
		Assert.Equal(stock.Reputation + roll / (attempts + 1), result.Reputation);
	}

	[Theory]
	[InlineData(false, 0, 8, 8, 25)]
	[InlineData(true, 0, 3, 3, 10)]
	[InlineData(false, 59, 8, 60, 25)]
	[InlineData(true, 59, 3, 60, 10)]
	public void BitePricesTheChosenLimbAndCapsLifetimeAndAvailableCreditSeparately(
		bool prosthetic, int previous, int balance, int lifetime, float reputation)
	{
		var stock = TradeStockMachineTests.NewStock() with { Character = 2, ValueGiven = 0, TotalValueGiven = previous };
		var request = new TraderActionMsg { Action = TraderActionKind.Haggle, PlayerFlags = TraderActionMsg.FlagBiteSite };
		if (prosthetic)
		{
			request.PlayerFlags |= TraderActionMsg.FlagProstheticSite;
		}

		var (result, reaction) = TradeStockMachine.Interact(stock, request, 25f, 8);
		Assert.Equal(TraderReaction.Bite, reaction);
		Assert.Equal(balance, result.ValueGiven);
		Assert.Equal(lifetime, result.TotalValueGiven);
		Assert.Equal(stock.Reputation + reputation, result.Reputation);
		Assert.Equal(0f, result.HaggleAmount);
	}

	[Theory]
	[InlineData(0, 0, TraderActionMsg.FlagDune, TraderReaction.None)]
	[InlineData(0, 10, 0, TraderReaction.None)]
	[InlineData(2, 0, 0, TraderReaction.None)]
	[InlineData(2, 0, TraderActionMsg.FlagProstheticSite, TraderReaction.None)]
	[InlineData(2, 0, TraderActionMsg.FlagBiteSite, TraderReaction.NoReply, 60)]
	public void RefusedBargainsCostNeitherALimbNorAnAttempt(int merchant, int attempts, byte flags,
		TraderReaction expected, int lifetime = 0)
	{
		var stock = TradeStockMachineTests.NewStock() with { Character = (byte)merchant, HaggleAmount = attempts, TotalValueGiven = lifetime };
		var request = new TraderActionMsg { Action = TraderActionKind.Haggle, PlayerFlags = flags };
		Assert.Equal((stock, expected), TradeStockMachine.Interact(stock, request, 25f, 8));
	}

	[Theory]
	[InlineData(0, TraderReaction.HugBonus, TraderReaction.HugAccepted, 105)]
	[InlineData(TraderActionMsg.FlagDirty, TraderReaction.HugPush, TraderReaction.HugRefused, 92)]
	[InlineData(TraderActionMsg.FlagDune, TraderReaction.None, TraderReaction.None, 100)]
	public void AnotherHugGetsAReplyWithoutRepeatingTheRewardOrPush(byte flags, TraderReaction first,
		TraderReaction next, float reputation)
	{
		var stock = TradeStockMachineTests.NewStock() with { Reputation = 100f };
		var request = new TraderActionMsg { Action = TraderActionKind.Hug, PlayerFlags = flags };
		var result = TradeStockMachine.Interact(stock, request);
		Assert.Equal(first, result.Reaction);
		Assert.Equal(reputation, result.State.Reputation);
		Assert.Equal((result.State, next), TradeStockMachine.Interact(result.State, request));
	}

	[Fact]
	public void ARefusedRequestCanOnlyBeRetriedByTheSameActorForTheSameOutcome()
	{
		var receipts = new TradeReceipts();
		var request = new TraderActionMsg { Action = TraderActionKind.MoveTo, RequestId = Guid.NewGuid() };
		var first = receipts.Resolve(1, request, _ => null, () => TraderReaction.None);
		var retry = receipts.Resolve(1, request, _ => null, () => TraderReaction.Moved);
		var other = receipts.Resolve(2, request, _ => null, () => TraderReaction.Moved);
		Assert.Equal((byte)TraderActionKind.MoveTo, first?.Receipt.RejectedAction);
		Assert.Same(first?.Receipt, retry?.Receipt);
		Assert.False(retry?.FirstReport);
		Assert.True(other?.FirstReport);
		Assert.Equal(TraderReaction.Moved, other?.Receipt.Reaction);
	}
}
