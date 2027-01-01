extern alias GameRef;

using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;
using BuildingEntity = GameRef::BuildingEntity;
using Item = GameRef::Item;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Collection(GameAssemblyCollection.Name)]
[Trait("Category", "Integration")]
public sealed class GeneratedItemPlacementTests
{
	private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
	private static readonly Type Probe = GameAssemblyHost.Adapter.GetType("CasualtiesUnknownOnline.GameAdapter.Patches.WorldGenPlacementProbePatch", true)!;

	[Fact]
	public void DeferredStart_LeavesOnlyTheDistributedItemForSnapshotBinding()
	{
		var distributed = New<Item>();
		var runtime = New<Item>();
		distributed.id = runtime.id = "antirad";
		Mark(null, distributed);

		Assert.True(WasDistributed(distributed));
		Assert.False(WasDistributed(runtime));

		// No scene, id allocator or report sink. A marked Start must exit before consulting any of them.
		var sync = GameAssemblyHost.Adapter.GetType("CasualtiesUnknownOnline.GameAdapter.Items.ItemWorldSync", true)!;
		sync.GetMethod("OnItemInstantiated", BindingFlags.Instance | BindingFlags.NonPublic)!
			.Invoke(RuntimeHelpers.GetUninitializedObject(sync), [distributed]);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void Placement_TracksAnItemIndependentlyOfTheBuildingAndEnemyVerdict(bool animal)
	{
		var entity = New<BuildingEntity>();
		entity.animal = animal;
		var item = New<Item>();
		Mark(entity, item);

		Assert.Equal(!animal, WasDistributed(entity));
		Assert.True(WasDistributed(item));
	}

	[Fact]
	public void LiveModifier_SendsBothRadiationSourcesAndMedicineThroughRuntimeReplication()
	{
		var barrel = New<BuildingEntity>();
		var medicine = New<Item>();
		Mark(barrel, medicine, generating: false);
		Assert.False(WasDistributed(barrel));
		Assert.False(WasDistributed(medicine));
	}

	private static T New<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
	private static void Mark(BuildingEntity? entity, Item? item, bool generating = true) =>
		Probe.GetMethod("MarkDistributedComponents", Static)!.Invoke(null, [entity, item, generating]);
	private static bool WasDistributed(object component) => (bool)Probe.GetMethod("WasDistributedByGeneration", Static)!.Invoke(null, [component])!;
}
