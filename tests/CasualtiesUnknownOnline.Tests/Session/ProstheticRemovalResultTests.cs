using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class ProstheticRemovalResultTests
{
	[Fact]
	public void OnlyTheSeveredChainAndItsLivingNeighboursChange()
	{
		var current = Body();
		var result = ProstheticRemovalResult.Merge(current, 4, [Severed(5), Adjacent(3), Severed(4)]);
		Assert.NotNull(result);
		Assert.False(current.Limbs[4].Dismembered);
		Assert.Equal(23f, current.Limbs[3].BleedAmount);
		Assert.True(result.Limbs[4].Dismembered);
		Assert.True(result.Limbs[5].Dismembered);
		Assert.False(result.Limbs[4].HasProsthetic);
		Assert.Null(result.Limbs[4].ProstheticItemId);
		Assert.Empty(result.Limbs[4].Components);
		Assert.Equal(80f, result.Limbs[3].SkinHealth);
		Assert.Equal(92.5f, result.Limbs[3].MuscleHealth);
		Assert.Equal(25f, result.Limbs[3].Pain);
		Assert.Equal(0f, result.Limbs[3].BleedAmount);
		Assert.Equal(18f, result.Limbs[6].BleedAmount);
		Assert.False(result.Limbs[6].Dismembered);
		Assert.Equal(73f, result.Health!.BloodVolume);
		Assert.Equal(0.9f, result.Health.TotalBleedSpeed);
		Assert.Equal(19f, result.Health.TraumaAmount);
	}

	[Fact]
	public void NativeTailCanSubtractTenFromTheAlreadySeveredAdjacentLimb()
	{
		var lower = Severed(5);
		lower.BleedAmount = -10f;
		var result = ProstheticRemovalResult.Merge(Body(), 4, [Severed(4), lower, Adjacent(3)]);
		Assert.NotNull(result);
		Assert.Equal(0f, result.Limbs[5].BleedAmount);
	}

	[Fact]
	public void MissingDuplicateUnrelatedAndNonfiniteRowsRefuseTheWholeResult()
	{
		var current = Body();
		Assert.Null(ProstheticRemovalResult.Merge(current, 4, [Severed(4), Adjacent(3)]));
		Assert.Null(ProstheticRemovalResult.Merge(current, 4, [Severed(4), Severed(4), Adjacent(3)]));
		Assert.Null(ProstheticRemovalResult.Merge(current, 4, [Severed(4), Severed(5), Adjacent(6)]));
		var nonfinite = Adjacent(3);
		nonfinite.SkinHealth = float.NaN;
		Assert.Null(ProstheticRemovalResult.Merge(current, 4, [Severed(4), Severed(5), nonfinite]));
		var stillAttached = Severed(4);
		stillAttached.HasProsthetic = true;
		Assert.Null(ProstheticRemovalResult.Merge(current, 4, [stillAttached, Severed(5), Adjacent(3)]));
		Assert.Equal(23f, current.Limbs[3].BleedAmount);
		Assert.False(current.Limbs[4].Dismembered);
	}

	[Fact]
	public void NativeReceiptCannotHealOrInflictExtraDamageOnSurvivingTissue()
	{
		var current = Body();
		current.Limbs[3].SkinHealth = 76f;
		var adjacency = Adjacent(3);
		adjacency.MuscleHealth = -950f;
		var result = ProstheticRemovalResult.Merge(current, 4, [Severed(4), Severed(5), adjacency]);
		Assert.NotNull(result);
		Assert.Equal(76f, result.Limbs[3].SkinHealth);
		Assert.Equal(92.5f, result.Limbs[3].MuscleHealth);
	}

	private static CharacterDataMsg Body()
	{
		var data = new CharacterDataMsg { Health = new CharacterHealthMsg { Alive = true, BloodVolume = 73f, TotalBleedSpeed = 0.9f, TraumaAmount = 19f } };
		for (var index = 0; index <= 6; index++)
		{
			data.Limbs.Add(new CharacterLimbMsg { Index = index, SkinHealth = 100f, MuscleHealth = 100f });
		}

		data.Limbs[3].BleedAmount = 23f;
		data.Limbs[6].BleedAmount = 18f;
		data.Limbs[4].DistanceToHeart = 1;
		data.Limbs[5].DistanceToHeart = 2;
		data.Limbs[3].ConnectedLimbIndices = [4];
		data.Limbs[4].ConnectedLimbIndices = [3, 5];
		data.Limbs[5].ConnectedLimbIndices = [4];
		data.Limbs[4].HasProsthetic = true;
		data.Limbs[4].ProstheticItemId = "peg";
		data.Limbs[4].Components = [new ComponentStateMsg { TypeName = "SplintLimb" }];
		return data;
	}

	private static CharacterLimbMsg Severed(int index) => new() { Index = index, Dismembered = true };

	private static CharacterLimbMsg Adjacent(int index) => new() { Index = index, SkinHealth = 80f, MuscleHealth = 92.5f, Pain = 25f };
}
