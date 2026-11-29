using System;
using System.Linq;
using System.Reflection;
using Xunit;
using System.Collections;

namespace CasualtiesUnknownOnline.Tests.Patching;

/// <summary>
/// The building-death drop provenance contract: a new CallContext origin, a pure
/// MonoBehaviour marker, and the two patch shapes that create it
/// (BuildingEntity.CheckDamage opens the scope around the local death branch and publishes the cell the
/// dying entity stood on; Item.Awake marks the item while the scope is still active and stamps that
/// cell). The marker is what tells a trap drop from a block drop and what pairs a support-loss drop
/// with the break that killed it — the scope's own publication is pinned by
/// <c>CallContextCompositionTests.TheBuildingDeathScope_PublishesTheSupportCell</c>.
/// </summary>
[Trait("Category", "Integration")]
public class BuildingDeathDropProvenanceTests
{
	private static readonly Type Marker = GameAssemblyHost.Adapter.GetType(
		"CasualtiesUnknownOnline.GameAdapter.Items.BuildingDeathDropOrigin",
		throwOnError: true)!;

	private static readonly Type ItemPatches = GameAssemblyHost.Adapter.GetType(
		"CasualtiesUnknownOnline.GameAdapter.Patches.ItemPatches",
		throwOnError: true)!;

	private static readonly Type CallContext = GameAssemblyHost.Adapter.GetType(
		"CasualtiesUnknownOnline.GameAdapter.CallContext",
		throwOnError: true)!;

	private static readonly Type BuildingEntityPatch = GameAssemblyHost.Adapter.GetType(
		"CasualtiesUnknownOnline.GameAdapter.Patches.BuildingEntityCheckDamagePatch",
		throwOnError: true)!;

	[Fact]
	public void Classifier_DistinguishesOriginMarkers()
	{
		var classifier = GameAssemblyHost.Adapter.GetType(
			"CasualtiesUnknownOnline.GameAdapter.Items.ItemDropProvenanceClassifier",
			throwOnError: true)!;
		var classify = classifier.GetMethod("Classify", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("ItemDropProvenanceClassifier.Classify not found.");

		Assert.Equal("Normal", ((Enum)classify.Invoke(null, [false, false])!).ToString());
		Assert.Equal("BlockDrop", ((Enum)classify.Invoke(null, [true, false])!).ToString());
		Assert.Equal("BuildingDeathDrop", ((Enum)classify.Invoke(null, [false, true])!).ToString());
		Assert.Equal("BlockDrop", ((Enum)classify.Invoke(null, [true, true])!).ToString());
	}

	[Fact]
	public void CallContext_HasTheBuildingDeathDropOrigin()
	{
		var origin = CallContext.GetNestedType("Origin", BindingFlags.NonPublic | BindingFlags.Public)
			?? throw new InvalidOperationException("CallContext.Origin not found.");
		Assert.True(Enum.GetNames(origin).Contains("BuildingDeathDrop"),
			$"CallContext.Origin must declare BuildingDeathDrop, got [{string.Join(", ", Enum.GetNames(origin))}]");
	}

	[Fact]
	public void Marker_CarriesTheSpawnPositionAndTheSupportCell()
	{
		Assert.True(Marker.BaseType?.FullName == "UnityEngine.MonoBehaviour",
			$"BuildingDeathDropOrigin must be a MonoBehaviour marker, got base {Marker.BaseType?.FullName}");
		var fields = Marker.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		Assert.Equal(2, fields.Length);
		Assert.Equal("UnityEngine.Vector2", fields.Single(field => field.Name == "SpawnPosition").FieldType.FullName);

		// The support cell is nullable on purpose: a building that does not depend on its
		// ground publishes no cell at all, and a default Vector2Int would be the real
		// cell (0,0) — a drop would then be paired with a break it has nothing to do with.
		var supportCell = fields.Single(field => field.Name == "SupportCell");
		Assert.Equal("UnityEngine.Vector2Int", Nullable.GetUnderlyingType(supportCell.FieldType)?.FullName);
	}

	[Fact]
	public void AwakePatch_MarksInsideTheBuildingDeathScope()
	{
		var awakePatch = ItemPatches.GetNestedType("ItemAwakePatch", BindingFlags.NonPublic | BindingFlags.Public)
			?? throw new InvalidOperationException("ItemPatches.ItemAwakePatch not found.");
		var postfix = awakePatch.GetMethod("Postfix", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
			?? throw new InvalidOperationException("ItemPatches.ItemAwakePatch.Postfix not found.");
		var parameters = postfix.GetParameters();
		Assert.True(parameters.Length == 1
			&& parameters[0].Name == "__instance"
			&& parameters[0].ParameterType.FullName == "Item",
			$"Postfix must have exactly one Item __instance, got {parameters.Length} parameter(s)");
	}

	[Fact]
	public void BuildingEntityPatch_PreservesLocalDeathScopeShape()
	{
		var prefix = BuildingEntityPatch.GetMethod("Prefix", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
			?? throw new InvalidOperationException("BuildingEntityCheckDamagePatch.Prefix not found.");
		Assert.True(prefix.GetParameters().Any(p => p.Name == "__state" && p.ParameterType.IsByRef),
			"Prefix must expose out __state so Postfix can dispose the BuildingDeathDrop scope.");
	}

	[Fact]
	public void PatchInventory_DeclaresTheItemAwakeContract()
	{
		var inventory = GameAssemblyHost.Adapter.GetType("CasualtiesUnknownOnline.GameAdapter.Patches.PatchInventory")
			?? throw new InvalidOperationException("PatchInventory type not found.");
		var build = inventory.GetMethod("BuildContracts", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
			?? throw new InvalidOperationException("PatchInventory.BuildContracts not found.");
		var contracts = ((IEnumerable)build.Invoke(null, null)!).Cast<object>().ToList();

		var hasAwake = contracts.Any(c =>
		{
			var type = c.GetType();
			return (type.GetProperty("TargetType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(c) as string) == "Item"
				&& (type.GetProperty("MethodName", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(c) as string) == "Awake";
		});
		Assert.True(hasAwake, "PatchInventory must declare the Item.Awake patch contract.");
	}
}
