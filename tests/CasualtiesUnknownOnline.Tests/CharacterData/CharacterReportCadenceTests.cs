using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.CharacterData;

public class CharacterReportCadenceTests
{
	[Fact]
	public void GrantReportsCoalesceAcrossOnePassAndWaitForAnOverflowDrop()
	{
		var cadence = new CharacterReportCadence();
		Assert.Equal(CharacterReportCadence.Kind.Periodic, cadence.Take(0, false, false));
		cadence.RequestInventoryReport();
		cadence.RequestInventoryReport();
		Assert.Equal(CharacterReportCadence.Kind.None, cadence.Take(15, false, true));
		Assert.Equal(CharacterReportCadence.Kind.Immediate, cadence.Take(30, false, false));
		Assert.Equal(CharacterReportCadence.Kind.None, cadence.Take(45, false, false));
	}

	[Fact]
	public void RegistrationAndDropHoldsDoNotSpendADueReport()
	{
		var cadence = new CharacterReportCadence();
		Assert.Equal(CharacterReportCadence.Kind.None, cadence.Take(10, immediate: false, inventoryPending: true));
		Assert.Equal(CharacterReportCadence.Kind.Periodic, cadence.Take(100, immediate: false, inventoryPending: false));
		Assert.Equal(CharacterReportCadence.Kind.None, cadence.Take(1099, immediate: false, inventoryPending: false));
		Assert.Equal(CharacterReportCadence.Kind.None, cadence.Take(1100, immediate: false, inventoryPending: true));
		Assert.Equal(CharacterReportCadence.Kind.None, cadence.Take(1120, immediate: true, inventoryPending: true));
		Assert.Equal(CharacterReportCadence.Kind.Periodic, cadence.Take(1150, immediate: false, inventoryPending: false));
		Assert.Equal(CharacterReportCadence.Kind.None, cadence.Take(1151, immediate: false, inventoryPending: false));
	}

	[Fact]
	public void DeferredMovesShareOneFreshCaptureAndKeepThePeriodicDeadline()
	{
		var cadence = new CharacterReportCadence();
		Assert.Equal(CharacterReportCadence.Kind.Periodic, cadence.Take(0, immediate: false, inventoryPending: false));
		Assert.Equal(CharacterReportCadence.Kind.None, cadence.Take(80, immediate: true, inventoryPending: true));
		Assert.Equal(CharacterReportCadence.Kind.None, cadence.Take(90, immediate: true, inventoryPending: true));
		Assert.Equal(CharacterReportCadence.Kind.Immediate, cadence.Take(100, immediate: false, inventoryPending: false));
		Assert.Equal(CharacterReportCadence.Kind.None, cadence.Take(101, immediate: false, inventoryPending: false));
		Assert.Equal(CharacterReportCadence.Kind.Immediate, cadence.Take(999, immediate: true, inventoryPending: false));
		Assert.Equal(CharacterReportCadence.Kind.Periodic, cadence.Take(1000, immediate: false, inventoryPending: false));
	}

	[Fact]
	public void AnImmediateMoveCannotConsumeThePeriodicFitRetry()
	{
		var cadence = new CharacterReportCadence();
		Assert.Equal(CharacterReportCadence.Kind.Immediate, cadence.Take(0, immediate: true, inventoryPending: false));
		Assert.Equal(CharacterReportCadence.Kind.Periodic, cadence.Take(0, immediate: false, inventoryPending: false));
		Assert.Equal(CharacterReportCadence.Kind.Immediate, cadence.Take(1000, immediate: true, inventoryPending: false));
		Assert.Equal(CharacterReportCadence.Kind.Periodic, cadence.Take(1000, immediate: false, inventoryPending: false));
	}

	[Fact]
	public void NewBodyIsDueImmediatelyEvenOnANegativeClock()
	{
		var cadence = new CharacterReportCadence();
		Assert.Equal(CharacterReportCadence.Kind.Periodic, cadence.Take(-600, immediate: false, inventoryPending: false));
		Assert.Equal(CharacterReportCadence.Kind.None, cadence.Take(-550, immediate: true, inventoryPending: true));
		cadence.Reset();
		Assert.Equal(CharacterReportCadence.Kind.Periodic, cadence.Take(-500, immediate: false, inventoryPending: false));
		Assert.Equal(CharacterReportCadence.Kind.None, cadence.Take(499, immediate: false, inventoryPending: false));
		Assert.Equal(CharacterReportCadence.Kind.Periodic, cadence.Take(500, immediate: false, inventoryPending: false));
	}

	[Fact]
	public void TickCountWrapKeepsTheRemainingInterval()
	{
		const int start = int.MaxValue - 400;
		var cadence = new CharacterReportCadence();
		Assert.Equal(CharacterReportCadence.Kind.Periodic, cadence.Take(start, immediate: false, inventoryPending: false));
		Assert.Equal(CharacterReportCadence.Kind.None, cadence.Take(unchecked(start + 999), immediate: false, inventoryPending: false));
		Assert.Equal(CharacterReportCadence.Kind.Periodic, cadence.Take(unchecked(start + 1000), immediate: false, inventoryPending: false));
	}
}
