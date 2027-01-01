using System;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Character;

/// <summary>
/// The minimal reconciliation: the host compares the report's three claimed values with the model
/// values it last wrote, BEFORE the report is filtered, and names every disagreement beyond the
/// recorded tolerances. The host's value still stands; the comparison is the only detector of a
/// wrong model (ruling item 5).
/// </summary>
public class VitalsReconciliationTests
{
	[Fact]
	public void AMatchingReportProducesNoDifference() =>
		Assert.Empty(VitalsReconciliation.Compare(Snapshot(80f, 0.5f, bleed: 5f), Snapshot(80f, 0.5f, bleed: 5f)));

	[Fact]
	public void ADifferenceInsideTheToleranceIsNotReported()
	{
		var differences = VitalsReconciliation.Compare(
			Snapshot(80f, 0.5f, bleed: 5f),
			Snapshot(80f + (VitalsReconciliation.BloodTolerance / 2f), 0.5f, bleed: 5f));

		Assert.Empty(differences);
	}

	[Fact]
	public void EveryOwnedValueIsNamedWithBothSides()
	{
		var differences = VitalsReconciliation.Compare(
			Snapshot(80f, 0.5f, bleed: 5f),
			Snapshot(70f, 0.2f, bleed: 2f));

		Assert.Contains(differences, line => line.Contains("blood volume", StringComparison.Ordinal)
			&& line.Contains("model 80.00", StringComparison.Ordinal)
			&& line.Contains("reported 70.00", StringComparison.Ordinal));
		Assert.Contains(differences, line => line.Contains("total bleeding speed", StringComparison.Ordinal));
		Assert.Contains(differences, line => line.Contains("limb 0 bleed", StringComparison.Ordinal));
	}

	[Fact]
	public void AnUnexpectedDropIncludesIndependentInputsBeforePreservation()
	{
		var model = Snapshot(96f, 0.65f, 99.77f);
		model.Limbs[0].SkinHealth = 0f;
		var reported = Snapshot(96f, 0.40f, 62.92f);
		reported.Limbs[0].SkinHealth = 37.08f;
		reported.Limbs[0].DressingApplied = 3f;
		reported.Limbs[0].BleedingStopped = 1f;
		reported.Health!.InternalBleeding = 4f;
		var differences = VitalsReconciliation.Compare(model, reported);
		Assert.Contains(differences, line => line.Contains("skin 0.00 to 37.08", StringComparison.Ordinal)
			&& line.Contains("direct care 0.00 to 1.00", StringComparison.Ordinal)
			&& line.Contains("wrap total 0.00 to 3.00", StringComparison.Ordinal));
		Assert.Contains(differences, line => line.Contains("internal bleeding 0.00 to 4.00", StringComparison.Ordinal));
		Assert.Equal(99.77f, model.Limbs[0].BleedAmount);
		Assert.Equal(62.92f, reported.Limbs[0].BleedAmount);
	}

	[Fact]
	public void RecoveryRequiresACompleteComparisonForTheSameMemberAndSession()
	{
		var log = new RecordingLogger<VitalsReconciliation>();
		var tracker = new VitalsReconciliation();
		var model = Snapshot(96f, 0.65f, 99f);
		var differing = Snapshot(96f, 0.4f, 62f);
		var partial = Snapshot(96f, 0.65f, 99f);
		partial.Limbs.Clear();

		tracker.Observe(1, model, differing, log);
		tracker.Observe(1, model, differing, log);
		tracker.Observe(1, model, new CharacterDataMsg(), log);
		tracker.Observe(1, model, partial, log);
		tracker.Observe(1, partial, partial, log);
		tracker.Observe(2, model, model, log);
		Assert.Collection(log.Entries,
			entry => Assert.Equal(LogLevel.Warning, entry.Level),
			entry => Assert.Equal(LogLevel.Warning, entry.Level));

		tracker.Observe(1, model, model, log);
		tracker.Observe(1, model, model, log);
		tracker.Observe(1, model, differing, log);
		tracker.Clear();
		tracker.Observe(1, model, model, log);
		var recovery = Assert.Single(log.Entries, entry => entry.Level == LogLevel.Information);
		Assert.Contains("agree again", recovery.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void ALimbOnlyOneSideCarriesIsNotAValueDifference()
	{
		var model = Snapshot(80f, 0.5f, bleed: 5f);
		var reported = Snapshot(80f, 0.5f, bleed: 5f);
		reported.Limbs.Add(new CharacterLimbMsg { Index = 3, BleedAmount = 9f });

		Assert.Empty(VitalsReconciliation.Compare(model, reported));
	}

	[Fact]
	public void AMissingHealthBlockIsNotCompared() =>
		Assert.Empty(VitalsReconciliation.Compare(new CharacterDataMsg(), Snapshot(80f, 0.5f, bleed: 5f)));

	private static CharacterDataMsg Snapshot(float blood, float total, float bleed) => new()
	{
		Health = new CharacterHealthMsg { BloodVolume = blood, TotalBleedSpeed = total },
		Limbs = [new CharacterLimbMsg { Index = 0, BleedAmount = bleed, SkinHealth = 50f }],
	};
}
