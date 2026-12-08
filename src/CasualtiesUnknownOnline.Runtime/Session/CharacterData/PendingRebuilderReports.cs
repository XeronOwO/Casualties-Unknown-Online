using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.Runtime.Session.CharacterData;

/// <summary>Orders owner reports against the last paid treatment. The saved character holds the
/// result; this table identifies which fields an earlier owner report must not replace.</summary>
internal sealed class PendingRebuilderReports
{
	private readonly Dictionary<ulong, Pending> _patients = [];

	internal void Record(ulong owner, ulong epoch, int headIndex, CommittedFleshRebuilderUse use) =>
		_patients[owner] = new(epoch, headIndex, use);

	internal bool IsPending(ulong owner, WorldReportGeneration generation, int deaths) =>
		_patients.TryGetValue(owner, out var pending) && pending.Epoch == generation.RunEpoch && pending.Use.PatientDeaths == deaths;

	internal void Adopt(ulong previousOwner, ulong currentOwner)
	{
		if (previousOwner != currentOwner && _patients.TryGetValue(previousOwner, out var pending))
		{
			_patients.Remove(previousOwner);
			_patients[currentOwner] = pending;
		}
	}

	internal void Clear() => _patients.Clear();

	internal void PreserveSnapshot(ulong owner, WorldReportGeneration? generation, CharacterDataMsg current, CharacterDataMsg report)
	{
		if (!_patients.TryGetValue(owner, out var pending) || generation is not { } active || active.RunEpoch != pending.Epoch)
		{
			return;
		}

		if (WorldReportGeneration.Relate(active, report.Generation) == WorldGenerationRelation.Current
			&& (report.Deaths > pending.Use.PatientDeaths || report.Deaths == pending.Use.PatientDeaths
				&& report.Health?.AppliedRebuilderTreatment == pending.Use.TreatmentId))
		{
			_patients.Remove(owner);
			return;
		}

		// A partial snapshot cannot evict the paid fields by leaving out their carrier.
		report.Health ??= current.Health?.Copy();
		if (pending.Use.Effect == FleshRebuilderEffect.RestoreTissue
			&& !report.Limbs.Exists(row => row.Index == pending.HeadIndex)
			&& current.Limbs.Find(row => row.Index == pending.HeadIndex) is { } head)
		{
			report.Limbs.Add(head.Copy());
		}

		Preserve(pending, current, report.Health, report.Limbs);
	}

	internal void PreserveLimbEvent(WorldReportGeneration? generation, CharacterDataMsg current, LimbStateEventMsg report)
	{
		if (_patients.TryGetValue(report.OwnerSteamId, out var pending) && generation?.RunEpoch == pending.Epoch
			&& report.Health?.AppliedRebuilderTreatment != pending.Use.TreatmentId)
		{
			Preserve(pending, current, report.Health, report.Limbs);
		}
	}

	private static void Preserve(Pending pending, CharacterDataMsg current, CharacterHealthMsg? health, List<CharacterLimbMsg> limbs)
	{
		if (health is not null && current.Health is { } committed)
		{
			health.AppliedRebuilderTreatment = committed.AppliedRebuilderTreatment;
			switch (pending.Use.Effect)
			{
				case FleshRebuilderEffect.RestoreFirstEye:
					health.BothEyesGone = committed.BothEyesGone;
					break;
				case FleshRebuilderEffect.RestoreFace:
					health.Disfigured = committed.Disfigured;
					break;
				case FleshRebuilderEffect.RestoreSecondEye:
					health.EyeGone = committed.EyeGone;
					break;
			}
		}

		if (pending.Use.Effect == FleshRebuilderEffect.RestoreTissue
			&& current.Limbs.Find(row => row.Index == pending.HeadIndex) is { Dismembered: false } saved
			&& limbs.Find(row => row.Index == pending.HeadIndex) is { Dismembered: false } reported)
		{
			reported.SkinHealth = saved.SkinHealth;
			reported.MuscleHealth = saved.MuscleHealth;
			reported.Infected = saved.Infected;
			reported.InfectionAmount = saved.InfectionAmount;
		}
	}

	private readonly record struct Pending(ulong Epoch, int HeadIndex, CommittedFleshRebuilderUse Use);
}
