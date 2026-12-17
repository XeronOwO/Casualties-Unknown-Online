using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class OrganicAmputationResultTests
{
	[Fact]
	public void HostChecksProgressStumpAndFinalFrameAgainstItsOwnChallengeSetting()
	{
		var hard = new AmputationRules(true);
		var current = HealthyArm();
		var partial = OrganicAmputationResult.MergeExposure(current, 3, [current.Limbs[3]], 8f, hard);
		Assert.Equal(4f, partial!.Limbs[3].BleedAmount);
		Assert.Equal(2.4f, OrganicAmputationResult.MergeExposure(current, 3, [current.Limbs[3]], 8f, default)!.Limbs[3].BleedAmount);
		var stump = Adjacent();
		var last = Detached(3, 2f);
		CharacterLimbMsg[] rows = [last, Detached(4), Detached(5), stump];
		Assert.Null(OrganicAmputationResult.Merge(current, 3, rows, 2f, hard));
		stump.BleedAmount = 50f;
		Assert.Null(OrganicAmputationResult.Merge(current, 3, rows, 2f, hard));
		last.BleedAmount = 1f;
		Assert.Null(OrganicAmputationResult.Merge(current, 3, rows, 2f, default));
		var result = OrganicAmputationResult.Merge(current, 3, rows, 2f, hard);
		Assert.Equal(50f, result!.Limbs[1].BleedAmount);
		Assert.Equal(1f, result.Limbs[3].BleedAmount);
	}

	[Fact]
	public void WholeArmCutStoresNativeResultWithoutChangingOtherLimbsOrBodyVitals()
	{
		var current = HealthyArm();
		var result = OrganicAmputationResult.Merge(current, 3, [Detached(3, 1.25f), Detached(4), Detached(5), Adjacent()], 1.25f, default);

		Assert.NotNull(result);
		Assert.All(result.Limbs.GetRange(3, 3), row => Assert.True(row.Dismembered));
		Assert.Equal(66f, result.Limbs[1].SkinHealth);
		Assert.Equal(100f, result.Limbs[1].MuscleHealth);
		Assert.Equal(30.0000019f, result.Limbs[1].BleedAmount);
		Assert.Equal(300f, result.Limbs[1].DisinfectionTime);
		Assert.Equal(0.375f, result.Limbs[3].BleedAmount);
		Assert.Equal(7f, result.Limbs[6].BleedAmount);
		Assert.Equal(78f, result.Health!.BloodVolume);
		Assert.Equal(0.5f, result.Health.TotalBleedSpeed);
		Assert.Equal(12f, result.Health.TraumaAmount);
		Assert.False(current.Limbs[3].Dismembered);
	}

	[Fact]
	public void PartialDuplicateAndUnrelatedReceiptRowsDoNotSettle()
	{
		var current = HealthyArm();
		Assert.Null(OrganicAmputationResult.Merge(current, 3, [Detached(3), Detached(4), Adjacent()], 0f, default));
		Assert.Null(OrganicAmputationResult.Merge(current, 3, [Detached(3), Detached(4), Detached(4), Adjacent()], 0f, default));
		Assert.Null(OrganicAmputationResult.Merge(current, 3, [Detached(3), Detached(4), Detached(6), Adjacent()], 0f, default));
		Assert.Null(OrganicAmputationResult.Merge(current, 3, [Detached(3), Detached(4), Detached(5), Adjacent()], 1.25f, default));
		var unrelatedVitals = Adjacent();
		unrelatedVitals.BleedAmount = 0f;
		Assert.Null(OrganicAmputationResult.Merge(current, 3, [Detached(3), Detached(4), Detached(5), unrelatedVitals], 0f, default));
		Assert.Null(OrganicAmputationResult.Merge(current, 2, [Detached(2)], 0f, default));
		current.Limbs[3].HasProsthetic = true;
		Assert.Null(OrganicAmputationResult.Merge(current, 3, [Detached(3), Detached(4), Detached(5), Adjacent()], 0f, default));
	}

	private static CharacterDataMsg HealthyArm()
	{
		var data = new CharacterDataMsg { Health = new CharacterHealthMsg { Alive = true, BloodVolume = 78f, TotalBleedSpeed = 0.5f, TraumaAmount = 12f } };
		for (var index = 0; index <= 6; index++)
		{
			data.Limbs.Add(new CharacterLimbMsg { Index = index, SkinHealth = 100f, MuscleHealth = 100f });
		}

		data.Limbs[1].IsVital = true;
		data.Limbs[1].ConnectedLimbIndices = [3];
		data.Limbs[3].ConnectedLimbIndices = [1, 4];
		data.Limbs[4].ConnectedLimbIndices = [3, 5];
		data.Limbs[5].ConnectedLimbIndices = [4];
		data.Limbs[3].DistanceToHeart = 1;
		data.Limbs[4].DistanceToHeart = 2;
		data.Limbs[5].DistanceToHeart = 3;
		data.Limbs[6].BleedAmount = 7f;
		return data;
	}

	private static CharacterLimbMsg Detached(int index, float tail = 0f) => new()
	{
		Index = index,
		Dismembered = true,
		SkinHealth = -tail,
		MuscleHealth = -tail,
		BleedAmount = tail * 0.3f,
	};

	private static CharacterLimbMsg Adjacent() => new()
	{
		Index = 1,
		SkinHealth = 66f,
		MuscleHealth = 100f,
		BleedAmount = 30.0000019f,
		DisinfectionTime = 300f,
		Pain = 100f,
	};
}
