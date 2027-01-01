using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Character;

/// <summary>
/// The snapshot half of the host-owned vitals seam: the write of the clone's values, the
/// comparison that recognizes an authoritative write, and the report filter that keeps a member
/// from stating them. The Game Adapter's body half (read/copy/restore on the clone) is pinned by
/// the patch/stage source pins; the real-store round trip is <see cref="PlayerVitalsOwnershipTests"/>.
/// </summary>
public class ContinuousVitalsTests
{
	[Fact]
	public void Write_PutsTheClonesValuesIntoTheSnapshotByLimbIndex()
	{
		var data = Snapshot(blood: 0f, total: 0f, bleeds: [(0, 0f), (1, 0f)]);
		var bleeds = new[] { 3.5f, 7f, 99f };

		ContinuousVitals.Write(data, bloodVolume: 55f, totalBleedSpeed: 0.25f, bleeds);

		Assert.Equal(55f, data.Health!.BloodVolume, 3);
		Assert.Equal(0.25f, data.Health.TotalBleedSpeed, 3);
		Assert.Equal(3.5f, data.Limbs[0].BleedAmount, 3);
		Assert.Equal(7f, data.Limbs[1].BleedAmount, 3);
	}

	[Fact]
	public void Write_IgnoresALimbIndexTheBufferDoesNotCover()
	{
		var data = Snapshot(blood: 0f, total: 0f, bleeds: [(0, 1f), (9, 2f)]);

		ContinuousVitals.Write(data, 1f, 1f, [4f]);

		Assert.Equal(4f, data.Limbs[0].BleedAmount, 3);
		Assert.Equal(2f, data.Limbs[1].BleedAmount, 3);
	}

	[Fact]
	public void Differs_SeesEachOwnedValueBeyondTheEpsilon()
	{
		var data = Snapshot(blood: 80f, total: 0.5f, bleeds: [(0, 5f)]);

		Assert.False(ContinuousVitals.Differs(data, 80f, 0.5f, [5f]));
		Assert.True(ContinuousVitals.Differs(data, 80.01f, 0.5f, [5f]));
		Assert.True(ContinuousVitals.Differs(data, 80f, 0.51f, [5f]));
		Assert.True(ContinuousVitals.Differs(data, 80f, 0.5f, [5.01f]));
	}

	[Fact]
	public void Differs_IgnoresADifferenceInsideTheEpsilon()
	{
		var data = Snapshot(blood: 80f, total: 0.5f, bleeds: [(0, 5f)]);

		Assert.False(ContinuousVitals.Differs(data, 80.0004f, 0.5004f, [5.0004f]));
	}

	[Fact]
	public void Differs_IgnoresALimbTheBufferDoesNotCover()
	{
		var data = Snapshot(blood: 80f, total: 0.5f, bleeds: [(0, 5f), (9, 100f)]);

		Assert.False(ContinuousVitals.Differs(data, 80f, 0.5f, [5f]));
	}

	[Fact]
	public void Preserve_KeepsAllThreeOwnedValues()
	{
		var previous = Snapshot(blood: 80f, total: 0.5f, bleeds: [(0, 5f)]);
		var next = Snapshot(blood: 10f, total: 9f, bleeds: [(0, 0f)]);

		ContinuousVitals.Preserve(previous, next);

		Assert.Equal(80f, next.Health!.BloodVolume, 3);
		Assert.Equal(0.5f, next.Health.TotalBleedSpeed, 3);
		Assert.Equal(5f, next.Limbs[0].BleedAmount, 3);
	}

	[Fact]
	public void Preserve_ZeroesALimbThePreviousSnapshotDidNotCarry()
	{
		var previous = Snapshot(blood: 80f, total: 0f, bleeds: [(0, 5f)]);
		var next = Snapshot(blood: 80f, total: 0f, bleeds: [(0, 5f), (1, 4f)]);

		ContinuousVitals.Preserve(previous, next);

		Assert.Equal(0f, next.Limbs[1].BleedAmount, 3);
	}

	[Fact]
	public void TreatmentSurvivesVitalsCorrectionsAndDoesNotPayTwiceAfterAnInjury()
	{
		var data = Snapshot(90f, 0f, [(1, 10f), (2, 7f)]);
		var cautery = new CharacterLimbMsg { Index = 1, BleedAmount = 2, BleedingStopped = 8 };
		var other = new CharacterLimbMsg { Index = 2 };
		Runtime.Session.EntitySync.EnemyTerminalStateApplier.ApplyLimbState(data, new LimbStateEventMsg { Limbs = [cautery, other] });
		Assert.Equal(2f, data.Limbs[0].BleedAmount);
		Assert.Equal(7f, data.Limbs[1].BleedAmount);
		Assert.Equal(0, data.Limbs[0].BandageSlowAmount);
		var delayed = new CharacterLimbMsg { Index = 1, BleedAmount = 10f };
		Runtime.Session.EntitySync.EnemyTerminalStateApplier.ApplyLimbState(data, new LimbStateEventMsg { Limbs = [delayed] });
		Assert.Equal(2f, data.Limbs[0].BleedAmount);
		Assert.Equal(8f, data.Limbs[0].BleedingStopped);

		var wounded = new CharacterLimbMsg { Index = 1, BleedAmount = 11f, BleedingStopped = 8f };
		Runtime.Session.EntitySync.EnemyTerminalStateApplier.ApplyLimbState(data, new LimbStateEventMsg { Limbs = [wounded] });
		var stale = Snapshot(20f, 0f, [(1, 0f)]);
		ContinuousVitals.Preserve(data, stale);
		Assert.Equal(8f, stale.Limbs[0].BleedingStopped);
		ContinuousVitals.Preserve(stale, data);
		Assert.Equal(11f, data.Limbs[0].BleedAmount);
		Assert.Equal(90f, data.Health!.BloodVolume);
	}

	[Fact]
	public void RegularReportsRecoverOnlyTheUnseenTreatmentEvenIfAnInjuryArrivedFirst()
	{
		var before = Snapshot(60f, 1f, [(1, 17f)]);
		before.Limbs[0].BleedingStopped = 3;
		var report = Snapshot(1f, 0f, [(1, 2f)]);
		report.Limbs[0].BleedingStopped = 11;
		ContinuousVitals.Preserve(before, report);
		Assert.Equal(9f, report.Limbs[0].BleedAmount);
		var duplicate = new CharacterLimbMsg { Index = 1, BleedAmount = 2, BleedingStopped = 11 };
		Runtime.Session.EntitySync.EnemyTerminalStateApplier.ApplyLimbState(report, new LimbStateEventMsg { Limbs = [duplicate] });
		Assert.Equal(9f, report.Limbs[0].BleedAmount);
		Assert.Equal(60f, report.Health!.BloodVolume);
	}

	[Fact]
	public void AStaleTotalOrAnImpossibleDoseCannotTreatAnotherWound()
	{
		var before = Snapshot(90f, 0f, [(1, 14f)]);
		before.Limbs[0].BleedingStopped = 15;
		foreach (var total in new[] { 0f, float.NaN, 116f, float.PositiveInfinity })
		{
			var next = Snapshot(90f, 0f, [(1, 0f)]);
			next.Limbs[0].BleedingStopped = total;
			ContinuousVitals.Preserve(before, next);
			Assert.Equal(14f, next.Limbs[0].BleedAmount);
			Assert.Equal(15f, next.Limbs[0].BleedingStopped);
		}
		Runtime.Session.EntitySync.EnemyTerminalStateApplier.ApplyLimb(before, new CharacterLimbMsg { Index = 1, BleedAmount = 17 });
		Assert.Equal(15f, before.Limbs[0].BleedingStopped);
	}

	[Fact]
	public void ADelayedReportAfterScriptedHealingCannotUndoTheWoundOrBloodChanges()
	{
		var model = Snapshot(80f, 0.4f, [(1, 44f), (2, 6f)]);
		model.Limbs[0].DressingApplied = 5f;
		model.Limbs[0].BandageSlowAmount = 1.25f;
		ContinuousVitals.ApplyStationHealing(model);
		ContinuousVitals.ApplyCrystalHealing(model);

		var delayed = Snapshot(80f, 0.4f, [(2, 6f), (1, 44f)]);
		ContinuousVitals.Preserve(model, delayed);
		Assert.Equal(82f, delayed.Health!.BloodVolume);
		Assert.Equal(0f, delayed.Limbs[0].BleedAmount);
		Assert.Equal(12f, delayed.Limbs[1].BleedAmount);
		Assert.Equal(5f, delayed.Limbs[1].DressingApplied);
		Assert.Equal(1.25f, delayed.Limbs[1].BandageSlowAmount);
	}

	[Fact]
	public void SlowWrapCreditsEveryNewPortionOnlyOnceEvenIfTheLocalDoseExpired()
	{
		var prior = Snapshot(90f, 0f, [(1, 22f), (2, 22f)]);
		prior.Limbs[0].DressingApplied = 2f;
		prior.Limbs[0].BandageSlowAmount = 0.25f;
		var next = Snapshot(90f, 0f, [(2, 0f), (1, 0f)]);
		next.Limbs[1].DressingApplied = 3.25f;
		ContinuousVitals.Preserve(prior, next);
		Assert.Equal(1.5f, next.Limbs[1].BandageSlowAmount);
		Assert.Equal(22f, next.Limbs[1].BleedAmount);
		Assert.Equal(0f, next.Limbs[0].BandageSlowAmount);

		next.Limbs[1].BandageSlowAmount = 0.75f;
		var repeat = Snapshot(90f, 0f, [(1, 22f)]);
		repeat.Limbs[0].DressingApplied = 3.25f;
		ContinuousVitals.Preserve(next, repeat);
		Assert.Equal(0.75f, repeat.Limbs[0].BandageSlowAmount);
	}

	[Theory]
	[InlineData(false, 0f)]
	[InlineData(false, 3f)]
	[InlineData(true, 0f)]
	[InlineData(true, 3f)]
	public void ADelayedSampleCannotUndoDressingOrChargeTheSamePortionAgain(bool injury, float staleTotal)
	{
		var saved = Snapshot(95f, 0.4f, [(2, 62.89f)]);
		saved.Limbs[0].DressingApplied = 5f;
		saved.Limbs[0].BandageSlowAmount = 1.25f;
		var late = Snapshot(99f, 0.65f, [(2, 62.89f)]);
		late.Limbs[0].DressingApplied = staleTotal;
		late.Limbs[0].BandageSlowAmount = staleTotal;
		if (injury)
		{
			Runtime.Session.EntitySync.EnemyTerminalStateApplier.ApplyLimbState(saved, new LimbStateEventMsg { Limbs = late.Limbs });
			late = saved;
		}
		else
		{
			ContinuousVitals.Preserve(saved, late);
		}
		Assert.Equal(5f, late.Limbs[0].DressingApplied);
		Assert.Equal(1.25f, late.Limbs[0].BandageSlowAmount);

		var current = Snapshot(95f, 0.4f, [(2, 62.89f)]);
		current.Limbs[0].DressingApplied = 5.5f;
		ContinuousVitals.Preserve(late, current);
		Assert.Equal(1.75f, current.Limbs[0].BandageSlowAmount);
	}

	[Fact]
	public void InjuryBetweenReportsAndAVisibleDoseAreNotTwoMoreWraps()
	{
		var data = Snapshot(90f, 0f, [(1, 22f)]);
		var eventLimb = new CharacterLimbMsg { Index = 1, BleedAmount = 24f, DressingApplied = 4f, BandageSlowAmount = 3.5f };
		Runtime.Session.EntitySync.EnemyTerminalStateApplier.ApplyLimbState(data, new LimbStateEventMsg { Limbs = [eventLimb] });
		Assert.Equal(4f, data.Limbs[0].BandageSlowAmount);
		var next = Snapshot(90f, 0f, [(1, 20f)]);
		next.Limbs[0].DressingApplied = 4f;
		next.Limbs[0].BandageSlowAmount = 3.5f;
		ContinuousVitals.Preserve(data, next);
		Assert.Equal(4f, next.Limbs[0].BandageSlowAmount);
		Assert.Equal(24f, next.Limbs[0].BleedAmount);
	}

	[Theory]
	[InlineData(true, false)]
	[InlineData(false, true)]
	public void ReplacementLimbsDoNotInheritDressing(bool dismembered, bool prosthetic)
	{
		var old = new CharacterLimbMsg { DressingApplied = 9f, BandageSlowAmount = 3f };
		var next = new CharacterLimbMsg { DressingApplied = 10f, Dismembered = dismembered, HasProsthetic = prosthetic };
		ContinuousVitals.MergeDressing(old, next);
		Assert.Equal(0f, next.BandageSlowAmount);
	}

	private static CharacterDataMsg Snapshot(float blood, float total, (int Index, float Bleed)[] bleeds)
	{
		var data = new CharacterDataMsg
		{
			Health = new CharacterHealthMsg { BloodVolume = blood, TotalBleedSpeed = total },
		};

		foreach (var (index, bleed) in bleeds)
		{
			data.Limbs.Add(new CharacterLimbMsg { Index = index, BleedAmount = bleed, SkinHealth = 50f });
		}

		return data;
	}
}
