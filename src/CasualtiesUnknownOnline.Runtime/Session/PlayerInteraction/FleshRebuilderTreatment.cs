using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Projects the one stock head-treatment branch. Retail's item action evaluates the eye, face
/// and tissue cases in this order and does not write any other limb or continuous vitals.</summary>
internal static class FleshRebuilderTreatment
{
	internal static FleshRebuilderEffect Select(bool bothEyesGone, bool disfigured, bool eyeGone) =>
		bothEyesGone ? FleshRebuilderEffect.RestoreFirstEye
		: disfigured ? FleshRebuilderEffect.RestoreFace
		: eyeGone ? FleshRebuilderEffect.RestoreSecondEye
		: FleshRebuilderEffect.RestoreTissue;

	/// <summary>Refuse a missing or conflicting head before charging the tool load. Preserve current
	/// unrelated wounds, vitals and items; the native branch writes only its one flag or four tissue fields.</summary>
	internal static CharacterDataMsg? Merge(CharacterDataMsg current, int index, FleshRebuilderEffect effect)
	{
		if (current.Health is not { Alive: true } health || index < 0
			|| current.Limbs.Count(row => row.Index == index) != 1
			|| current.Limbs.Find(row => row.Index == index) is not { IsHead: true, Dismembered: false }
			|| effect != Select(health.BothEyesGone, health.Disfigured, health.EyeGone))
		{
			return null;
		}

		var next = CharacterDataClone.Of(current);
		next.Health = health.Copy();
		switch (effect)
		{
			case FleshRebuilderEffect.RestoreFirstEye:
				next.Health.BothEyesGone = false;
				break;
			case FleshRebuilderEffect.RestoreFace:
				next.Health.Disfigured = false;
				break;
			case FleshRebuilderEffect.RestoreSecondEye:
				next.Health.EyeGone = false;
				break;
			case FleshRebuilderEffect.RestoreTissue:
				var head = next.Limbs.Find(row => row.Index == index)!;
				head.MuscleHealth = 100f;
				head.SkinHealth = 100f;
				head.Infected = true;
				head.InfectionAmount = 50f;
				break;
		}

		return next;
	}
}
