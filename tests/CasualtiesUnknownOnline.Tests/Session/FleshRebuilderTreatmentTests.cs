using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class FleshRebuilderTreatmentTests
{
	[Fact]
	public void TreatFirstEyeThenFaceThenSecondEyeBeforeTissue()
	{
		var original = Body();
		var eye = FleshRebuilderTreatment.Merge(original, 0, FleshRebuilderEffect.RestoreFirstEye)!;
		Assert.True(original.Health!.BothEyesGone);
		Assert.False(eye.Health!.BothEyesGone);
		Assert.True(eye.Health.Disfigured);
		Assert.True(eye.Health.EyeGone);
		Assert.Equal(28f, eye.Limbs[0].SkinHealth);
		Assert.Null(FleshRebuilderTreatment.Merge(eye, 0, FleshRebuilderEffect.RestoreFirstEye));

		var face = FleshRebuilderTreatment.Merge(eye, 0, FleshRebuilderEffect.RestoreFace)!;
		Assert.False(face.Health!.Disfigured);
		Assert.True(face.Health.EyeGone);
		var secondEye = FleshRebuilderTreatment.Merge(face, 0, FleshRebuilderEffect.RestoreSecondEye)!;
		Assert.False(secondEye.Health!.EyeGone);
		Assert.Equal(28f, secondEye.Limbs[0].SkinHealth);
		Assert.Equal(79f, secondEye.Limbs[0].MuscleHealth);

		var tissue = FleshRebuilderTreatment.Merge(secondEye, 0, FleshRebuilderEffect.RestoreTissue)!;
		var head = tissue.Limbs[0];
		Assert.Equal(100f, head.SkinHealth);
		Assert.Equal(100f, head.MuscleHealth);
		Assert.True(head.Infected);
		Assert.Equal(50f, head.InfectionAmount);
		Assert.Equal(8f, head.BleedAmount);
		Assert.Equal(9f, head.Pain);
		Assert.Equal(17f, tissue.Limbs[1].SkinHealth);
		Assert.Equal(7f, tissue.Limbs[1].BleedAmount);
		Assert.Equal(4.3f, tissue.Health!.BloodVolume);
		Assert.Equal(2.4f, tissue.Health.TotalBleedSpeed);
		Assert.Equal(11ul, Assert.Single(tissue.Items).InstanceId);
		Assert.Equal(28f, original.Limbs[0].SkinHealth);
	}

	[Theory]
	[InlineData(0)] // Wrong priority from an earlier body state.
	[InlineData(1)] // Off-head gesture.
	[InlineData(2)] // No matching limb.
	[InlineData(3)] // Patient died.
	[InlineData(4)] // Head replaced or severed.
	[InlineData(5)] // Malformed duplicate row.
	[InlineData(6)] // No effect from the patient.
	public void RefuseAnInapplicableProposalWithoutWritingBody(int scenario)
	{
		var body = Body();
		var index = scenario is 1 or 2 ? scenario : 0;
		var effect = scenario switch
		{
			0 => FleshRebuilderEffect.RestoreFace,
			6 => FleshRebuilderEffect.None,
			_ => FleshRebuilderEffect.RestoreFirstEye,
		};
		if (scenario == 3)
		{
			body.Health!.Alive = false;
		}
		else if (scenario == 4)
		{
			body.Limbs[0].Dismembered = true;
		}
		else if (scenario == 5)
		{
			body.Limbs.Add(new CharacterLimbMsg { Index = 0, IsHead = true });
		}

		Assert.Null(FleshRebuilderTreatment.Merge(body, index, effect));
		Assert.True(body.Health!.BothEyesGone);
		Assert.Equal(28f, body.Limbs[0].SkinHealth);
	}

	private static CharacterDataMsg Body() => new()
	{
		Health = new CharacterHealthMsg { Alive = true, BothEyesGone = true, EyeGone = true, Disfigured = true, BloodVolume = 4.3f, TotalBleedSpeed = 2.4f },
		Limbs = [new CharacterLimbMsg { Index = 0, IsHead = true, SkinHealth = 28f, MuscleHealth = 79f, BleedAmount = 8f, Pain = 9f },
			new CharacterLimbMsg { Index = 1, SkinHealth = 17f, BleedAmount = 7f }],
		Items = [new CharacterItemMsg { InstanceId = 11 }],
	};
}
