using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;

namespace CasualtiesUnknownOnline.Runtime.Session.EntitySync;

/// <summary>
/// Pure application of an enemy attack/proximity event's terminal state onto a
/// <see cref="CharacterDataMsg"/> (exact rebuild, never a delta). The host's
/// <see cref="CharacterDataStore"/> uses it to merge the event into the saved
/// snapshot before the next 1 Hz report; the Game Adapter's clone fact table
/// uses the same machine so both records can never diverge in interpretation.
/// </summary>
public static class EnemyTerminalStateApplier
{
	public static void ApplyBite(CharacterDataMsg data, EnemyBiteMsg msg)
	{
		var health = EnsureHealth(data);
		ApplyLimb(data, msg.Limb);
		health.VenomTotal = msg.VenomTotal;
		health.Adrenaline = msg.Adrenaline;
		health.Happiness = msg.Happiness;
	}

	public static void ApplyLunge(CharacterDataMsg data, EnemyLungeMsg msg)
	{
		var health = EnsureHealth(data);
		ApplyLimb(data, msg.Limb);
		health.Adrenaline = msg.Adrenaline;
		health.Stamina = msg.Stamina;
	}

	/// <summary>A limb-latch or owner-judged injury event's full terminal state — replace the WHOLE
	/// limb set with the event's full set (Dismember mutates more than the
	/// reported limb, so merge-by-index would leave stale lower limbs) and,
	/// when the reporter carried it, the whole body health record. Shared by
	/// the host's saved-character merge and the clone fact table so both
	/// records interpret the event identically.
	/// <para>
	/// The event is the owner's judgment of its LIMB and non-owned body state; the two continuous
	/// blood values are the HOST's (the 2026-10-18 ruling) and are preserved from the record being
	/// updated. A limb's bleed travels with the limb set — that is the injury outcome the host must
	/// accept. Only new direct care can reduce the host's value. A lower raw sample or the client's
	/// own passive clotting cannot pull the host model down. A newly
	/// severed limb is zeroed; an already absent limb keeps the stored native terminal residual. The clamp
	/// mutates the event's own limb objects, so the relay carries the host's value on purpose, the
	/// same way the health block's two blood values below do.
	/// </para>
	/// </summary>
	public static void ApplyLimbState(CharacterDataMsg data, LimbStateEventMsg msg)
	{
		var previousLimbs = new Dictionary<int, CharacterLimbMsg>();
		foreach (var limb in data.Limbs)
		{
			previousLimbs[limb.Index] = limb;
		}

		if (msg.Limbs.Count > 0)
		{
			data.Limbs = [.. msg.Limbs];
			foreach (var limb in data.Limbs)
			{
				previousLimbs.TryGetValue(limb.Index, out var previous);
				if (limb.Dismembered)
				{
					limb.BleedAmount = previous is { Dismembered: true } ? previous.BleedAmount : 0f;
				}
				else if (previous is not null)
				{
					var stale = limb.BleedingStopped < previous.BleedingStopped;
					var remaining = ContinuousVitals.AfterTreatment(previous, limb);
					limb.BleedAmount = stale ? remaining : Math.Max(limb.BleedAmount, remaining);
					ContinuousVitals.MergeDressing(previous, limb);
				}
			}
		}

		if (msg.Health is not null)
		{
			var hostBloodVolume = data.Health?.BloodVolume;
			var hostTotalBleedSpeed = data.Health?.TotalBleedSpeed;
			data.Health = msg.Health;
			if (hostBloodVolume is { } blood)
			{
				data.Health.BloodVolume = blood;
			}

			if (hostTotalBleedSpeed is { } total)
			{
				data.Health.TotalBleedSpeed = total;
			}
		}
	}

	public static void ApplyEffect(CharacterDataMsg data, EnemyEffectMsg msg)
	{
		var health = EnsureHealth(data);
		switch (msg.Kind)
		{
			case EnemyEffectKind.ElderHorrorTick:
				health.HorrifiedLevel = msg.HorrifiedLevel;
				health.FocusedLevel = msg.FocusedLevel;
				health.Adrenaline = msg.Adrenaline;
				health.Energy = msg.Energy;
				health.Stamina = msg.Stamina;
				break;
			case EnemyEffectKind.ElderHorrorDefeat:
				health.HorrifiedLevel = msg.HorrifiedLevel;
				health.Happiness = msg.Happiness;
				health.Caffeinated = msg.Caffeinated;
				break;
			case EnemyEffectKind.XalorisSepticTick:
				health.SepticShock = msg.SepticShock;
				break;
			case EnemyEffectKind.GrabberGrabbed:
				health.Shock = msg.Shock;
				health.EyePanicTime = msg.EyePanicTime;
				break;
		}
	}

	private static CharacterHealthMsg EnsureHealth(CharacterDataMsg data) =>
		data.Health ??= new CharacterHealthMsg();

	/// <summary>Replace (or append) one limb's full terminal state by index — exact rebuild, shared by the enemy events and the limb-latch events so both records interpret a limb identically.</summary>
	public static void ApplyLimb(CharacterDataMsg data, CharacterLimbMsg limb)
	{
		var idx = data.Limbs.FindIndex(l => l.Index == limb.Index);
		if (idx >= 0)
		{
			// A single-limb enemy hit replaces the wound but does not reset previous care.
			limb.BleedingStopped = Math.Max(data.Limbs[idx].BleedingStopped, limb.BleedingStopped);
			data.Limbs[idx] = limb;
		}
		else
		{
			data.Limbs.Add(limb);
		}
	}
}
