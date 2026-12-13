using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Tests.Fakes;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class RemoteItemPairPlanTests
{
	private static readonly IConsumeSemantics Definitions = FakeConsumeSemantics.Instance;

	private static readonly ItemData Source = ItemData.Empty with
	{
		Condition = 0.75f,
		Favourited = true,
		SlotIndex = 1,
		Label = "spare",
		ColorSwatch = 3,
		Components = [new("BoughtItem", [])],
	};

	private static readonly ItemData Target = ItemData.Empty with
	{
		SlotIndex = 4,
		Label = "main",
		ColorSwatch = 7,
		Components = [new("CustomItemBehaviour", [])],
	};

	[Theory]
	[InlineData("smallbattery", 0f, 50f)]
	[InlineData("mediumbattery", 0.625f, 100f)]
	public void LoadBattery_AddsTheConfirmedEmptySocketAndPreservesTheDevice(string id, float condition, float ratedCapacity)
	{
		var source = Source with { Condition = condition };
		Assert.True(RemoteItemPairPlan.TryBuild(Definitions, RemoteInventoryIntentKind.LoadBattery,
			id, "flashlight", source, Target, out var remaining, out var filled));
		Assert.Equal(source, remaining);
		Assert.Equal(Target with { Condition = condition, Components = filled.Components }, filled);
		Assert.Equal(2, filled.Components.Count);
		Assert.Same(Assert.Single(Target.Components), filled.Components[0]);
		var battery = filled.Components[1];
		Assert.Equal("BatteryItem", battery.TypeName);
		Assert.Equal(ratedCapacity, Assert.Single(battery.Fields, f => f.Name == "maxCharge" && f.Kind == ItemComponentFieldKind.Float).FloatValue);
		Assert.Equal(id, Assert.Single(battery.Fields, f => f.Name == "batteryType" && f.Kind == ItemComponentFieldKind.String).StringValue);
		Assert.True(Assert.Single(battery.Fields, f => f.Name == "batteryWasFavourited" && f.Kind == ItemComponentFieldKind.Bool).BoolValue);
	}

	[Fact]
	public void LoadBattery_ReplacesOnlyChargeTypeAndCellFavouriteInPlace()
	{
		var preset = new ItemComponentField("preset", ItemComponentFieldKind.Enum, 0f, 1, false, "", []);
		var socket = new ItemComponentState("BatteryItem",
		[
			new("maxCharge", ItemComponentFieldKind.Float, 0f, 0, false, "", []),
			new("batteryType", ItemComponentFieldKind.String, 0f, 0, false, "", []),
			new("batteryWasFavourited", ItemComponentFieldKind.Bool, 0f, 0, true, "", []),
			preset,
		]);
		var target = Target with { Favourited = true, Components = [socket, .. Target.Components] };
		Assert.True(RemoteItemPairPlan.TryBuild(Definitions, RemoteInventoryIntentKind.LoadBattery,
			"smallbattery", "flashlight", Source with { Favourited = false }, target, out _, out var filled));
		Assert.True(filled.Favourited);
		Assert.Same(target.Components[1], filled.Components[1]);
		Assert.Collection(filled.Components[0].Fields,
			f => Assert.Equal(50f, f.FloatValue), f => Assert.Equal("smallbattery", f.StringValue),
			f => Assert.False(f.BoolValue), f => Assert.Same(preset, f));
		Assert.Empty(socket.Fields[1].StringValue);
		Assert.True(socket.Fields[2].BoolValue);
	}

	[Fact]
	public void LoadBattery_AnInstalledDepletedCellStillOccupiesTheSocket()
	{
		var target = Target with
		{
			Components = [new("BatteryItem", [new("batteryType", ItemComponentFieldKind.String, 0f, 0, false, "smallbattery", [])])],
		};
		Refused(RemoteInventoryIntentKind.LoadBattery, "mediumbattery", "flashlight", Source, target);
	}

	[Theory]
	[InlineData("largebattery", "flashlight")]
	[InlineData("wrench", "flashlight")]
	[InlineData("bandage", "flashlight")]
	[InlineData("smallbattery", "bandage")]
	[InlineData("smallbattery", "unknown")]
	public void LoadBattery_RequiresMatchingDefinitionsAndSufficientCapacity(string sourceId, string targetId) =>
		Refused(RemoteInventoryIntentKind.LoadBattery, sourceId, targetId, Source, Target);

	[Theory]
	[InlineData(0.75f, 0.5f, 0.25f, 1f)]
	[InlineData(0.25f, 0.5f, 0f, 0.75f)]
	[InlineData(0.5f, 0.5f, 0f, 1f)]
	public void CombineItems_OnlyMovesConditionAndLeavesZeroConditionForNativeCleanup(float from, float to, float left, float total)
	{
		Assert.True(RemoteItemPairPlan.TryBuild(Definitions, RemoteInventoryIntentKind.CombineItems,
			"bandage", "bandage", Source with { Condition = from }, Target with { Condition = to }, out var remaining, out var filled));
		Assert.Equal(Source with { Condition = left }, remaining);
		Assert.Equal(Target with { Condition = total }, filled);
	}

	[Theory]
	[InlineData("bandage", "rippeddressing")]
	[InlineData("waterbottle", "waterbottle")]
	[InlineData("flashlight", "flashlight")]
	[InlineData("unknown", "unknown")]
	public void CombineItems_RequiresOneOrdinaryMergeDefinition(string sourceId, string targetId) =>
		Refused(RemoteInventoryIntentKind.CombineItems, sourceId, targetId, Source, Target with { Condition = 0.5f });

	[Theory]
	[InlineData(0f, 0.25f)]
	[InlineData(0.25f, 0f)]
	[InlineData(0.25f, 1f)]
	[InlineData(float.NaN, 0.25f)]
	[InlineData(0.25f, float.PositiveInfinity)]
	[InlineData(1.01f, 0.25f)]
	[InlineData(0.25f, -0.5f)]
	public void CombineItems_RejectsInvalidAndNoOpPairs(float from, float to) =>
		Refused(RemoteInventoryIntentKind.CombineItems, "bandage", "bandage", Source with { Condition = from }, Target with { Condition = to });

	[Fact]
	public void CombineItems_RefusesLiquidPayloadsAndOtherGestures()
	{
		var target = Target with { Condition = 0.5f };
		var wet = Source with { Liquids = [new("water", 1f)] };
		Refused(RemoteInventoryIntentKind.CombineItems, "bandage", "bandage", wet, target);
		Refused(RemoteInventoryIntentKind.CombineItems, "bandage", "bandage", Source, wet);
		Refused(RemoteInventoryIntentKind.QuickTransferLiquid, "bandage", "bandage", Source, target);
	}

	private static void Refused(RemoteInventoryIntentKind kind, string sourceId, string targetId, ItemData source, ItemData target)
	{
		Assert.False(RemoteItemPairPlan.TryBuild(Definitions, kind, sourceId, targetId, source, target, out var remaining, out var filled));
		Assert.Equal(source, remaining);
		Assert.Equal(target, filled);
	}
}
