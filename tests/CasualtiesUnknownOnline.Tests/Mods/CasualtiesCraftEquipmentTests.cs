using System;
using System.Linq;
using CasualtiesCraft;
using CasualtiesUnknownOnline.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class CasualtiesCraftEquipmentTests
{
	[Fact]
	public void OnlyPoweredGearInstallsTheEquipmentBehaviour()
	{
		var items = Catalog.Rows<ItemSpec>("items.json").Select(row => row.Build(key => key, false)).ToArray();
		var gear = items.Where(item => item.SpawnComponents.Contains(typeof(PoweredEquipment).AssemblyQualifiedName!)).ToArray();
		Assert.Equal(new[] { "antigravcoil", "largegravbag", "mindrebootdevice", "rechargebelt" },
			gear.Select(item => item.Id).OrderBy(id => id, StringComparer.Ordinal));
		Assert.All(gear, item => Assert.NotNull(Type.GetType(Assert.Single(item.SpawnComponents))));
		Assert.False(gear.Single(item => item.Id == "rechargebelt").Container!.ItemsVisible);
		Assert.Equal("rechargebelt", Assert.Single(items.Where(item => item.ChargesBatteries)).Id);
		Assert.Equal(new[] { "brainsurgerykit", "makeshiftbow", "metalbow", "titaniumbow" },
			items.Where(item => item.ReportsWear).Select(item => item.Id).Order());
		Assert.Equal(new[] { "portablegrill", "rechargebelt" }, items.Where(item => item.UsesFuel).Select(item => item.Id).Order());
	}

	[Fact]
	public void BeltSpendsOnlyTheEnergyActuallyAcceptedByEachCell()
	{
		var fuel = 0.003f;
		var first = 0.995f;
		var second = 0f;
		EquipmentRules.Charge(ref fuel, ref first, 100f, 2f);
		Assert.Equal(1f, first);
		Assert.Equal(0.002f, fuel, 6);
		EquipmentRules.Charge(ref fuel, ref second, 200f, 2f);
		Assert.Equal(0f, fuel, 6);
		Assert.Equal(0.005f, second, 6);
		EquipmentRules.Charge(ref fuel, ref second, 200f, 1f);
		Assert.Equal(0.005f, second, 6);
	}

	[Theory]
	[InlineData(0f, 1f)]
	[InlineData(-1f, 1f)]
	[InlineData(float.NaN, 1f)]
	[InlineData(float.PositiveInfinity, 1f)]
	[InlineData(50f, 0f)]
	public void EmptySlotsInvalidCellsAndPausedTimeConsumeNothing(float capacity, float seconds)
	{
		var fuel = 1f;
		var charge = 0f;
		EquipmentRules.Charge(ref fuel, ref charge, capacity, seconds);
		Assert.Equal(1f, fuel);
		Assert.Equal(0f, charge);
	}

	[Fact]
	public void DispenserRefillsInOrderAndStopsAtTheLastMillilitreOfFuel()
	{
		var remaining = 128f;
		remaining -= EquipmentRules.Refill(remaining, 0.25f);
		Assert.Equal(53f, remaining);
		remaining -= EquipmentRules.Refill(remaining, 0.5f);
		Assert.Equal(3f, remaining);
		remaining -= EquipmentRules.Refill(remaining, 0f);
		Assert.Equal(0f, remaining);
		Assert.Equal(0f, EquipmentRules.Refill(100f, 1f));
		Assert.Equal(0f, EquipmentRules.Refill(float.NaN, 0f));
	}

	[Fact]
	public void ASecondBlackoutWithinFiveSecondsTriggersTheFasterPulseOnlyOnce()
	{
		var timer = new RebootTimer();
		Assert.False(timer.Tick(1, true, 2.5f));
		Assert.True(timer.Tick(1, true, 0.5f));
		Assert.False(timer.Tick(1, false, 4f));
		Assert.False(timer.Tick(1, true, 0.75f));
		Assert.True(timer.Tick(1, true, 0.25f));
		Assert.False(timer.Tick(1, false, 5f));
		Assert.False(timer.Tick(1, true, 1f));
		Assert.True(timer.Tick(1, true, 2f));
	}

	[Fact]
	public void RecoveryRemovalAndChangingWearerCancelThePendingShock()
	{
		var timer = new RebootTimer();
		Assert.False(timer.Tick(1, true, 2f));
		Assert.False(timer.Tick(1, false, 2f));
		Assert.False(timer.Tick(1, true, 2f));
		Assert.False(timer.Tick(0, true, 5f));
		Assert.False(timer.Tick(1, true, 2f));
		Assert.False(timer.Tick(2, true, 2f));
		Assert.True(timer.Tick(2, true, 1f));
		Assert.False(timer.Tick(1, true, 1f));
	}

	[Theory]
	[InlineData(false, ModItemLocation.Carried, 1, true, true)]
	[InlineData(true, ModItemLocation.Applied, 2, false, false)]
	[InlineData(false, ModItemLocation.Applied, 1, true, true)]
	[InlineData(true, ModItemLocation.Contained, 1, false, false)]
	[InlineData(false, ModItemLocation.World, 0, false, false)]
	[InlineData(true, ModItemLocation.World, 0, false, true)]
	[InlineData(true, ModItemLocation.World, 0, true, false)]
	[InlineData(true, ModItemLocation.Terminal, 0, false, false)]
	public void OnlyTheMatchingLiveOwnerOrWorldHostTicksTheGear(bool host, ModItemLocation location,
		int owner, bool onLocalBody, bool allowed)
	{
		Assert.Equal(allowed, EquipmentRules.CanSimulate(host, location, (ulong)owner, 1, onLocalBody));
	}
}
