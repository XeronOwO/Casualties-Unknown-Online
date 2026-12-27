using CasualtiesUnknownOnline.GameAdapter.Character;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Character;

public sealed class DrillMotorTests
{
	[Fact]
	public void ALongFrameCanBridgeOnlyTheStrokeItOverran()
	{
		Assert.True(DrillMotor.InStroke(1.31f, 1.26f, -0.15f, 0.31f));
		Assert.False(DrillMotor.InStroke(1.32f, 1.26f, -0.16f, 0.01f));
		Assert.False(DrillMotor.InStroke(1.63f, 1.26f, -0.47f, 0.31f));
		Assert.True(DrillMotor.InStroke(1.2f, 1.26f, -0.04f, 0.01f));
	}

	[Fact]
	public void ADroppedFrameCannotConsumeTheWholeAudibleTail()
	{
		Assert.Equal(0.013f, DrillMotor.FadeStep(0.01f), 5);
		Assert.Equal(0.13f, DrillMotor.FadeStep(0.27f), 5);
		Assert.Equal(0f, DrillMotor.FadeStep(0f));
	}
}
