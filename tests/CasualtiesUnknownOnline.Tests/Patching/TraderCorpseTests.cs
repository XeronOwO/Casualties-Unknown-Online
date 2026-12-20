extern alias GameRef;

using System.Runtime.CompilerServices;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using Xunit;
using Building = GameRef::BuildingEntity;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Collection(GameAssemblyCollection.Name)]
[Trait("Category", "Integration")]
public class TraderCorpseTests
{
	[Theory]
	[InlineData(true, 15f, false)]
	[InlineData(false, 15f, false)]
	[InlineData(true, 200f, true)]
	[InlineData(false, 1250f, true)]
	public void OnlyTheHostRollsLootButEitherPlayerCanHitTheCorpse(bool host, float health, bool protectedAfter)
	{
		var building = (Building)RuntimeHelpers.GetUninitializedObject(typeof(Building));
		typeof(Building).GetField("_health", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
			.SetValue(building, health);
		building.cantHit = true;

		Assert.Equal(host, TraderPatches.TraderDropInventoryPatch.PrepareDrop(building, host));
		Assert.Equal(protectedAfter, building.cantHit);
		Assert.Equal(health, building.health);
	}
}
