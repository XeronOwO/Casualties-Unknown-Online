extern alias GameRef;

using System.Runtime.CompilerServices;
using CasualtiesUnknownOnline.GameAdapter.World;
using HarmonyLib;
using Xunit;
using Cannon = GameRef::SoundCannon;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public class SoundCannonCueTests
{
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void SpentCannotStartOrCancelAnotherPlayersNativeCharge(bool charging)
	{
		var cannon = (Cannon)RuntimeHelpers.GetUninitializedObject(typeof(Cannon));
		var fields = Traverse.Create(cannon);
		fields.Field("charging").SetValue(charging);
		fields.Field("chargeTime").SetValue(4.9f);

		TrapStateActions.ApplySoundCannon(cannon);
		TrapStateActions.ApplySoundCannon(cannon);

		Assert.True(fields.Field("spent").GetValue<bool>());
		Assert.Equal(charging, fields.Field("charging").GetValue<bool>());
		Assert.Equal(4.9f, fields.Field("chargeTime").GetValue<float>());
	}

	[Fact]
	public void LocalAndRelayedWarningsShareOnePlaybackPerCannon()
	{
		var first = (Cannon)RuntimeHelpers.GetUninitializedObject(typeof(Cannon));
		var second = (Cannon)RuntimeHelpers.GetUninitializedObject(typeof(Cannon));
		Assert.True(SoundCannonCue.TryHear(first));
		Assert.False(SoundCannonCue.TryHear(first));
		Assert.True(SoundCannonCue.TryHear(second));
	}
}
