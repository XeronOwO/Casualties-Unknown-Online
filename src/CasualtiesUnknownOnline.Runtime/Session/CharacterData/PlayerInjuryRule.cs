using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Session.CharacterData;

/// <summary>
/// The trigger rule for the owner's injury event: a limb's bleed rose since the last check.
/// The adapter samples before an authoritative vitals write and bases the next check on what
/// was actually written, so a rise from the host does not count as a new injury. The plain
/// report cannot seed the host's model with a local wound; the owner-state event can.
///
/// <para>
/// A tiny epsilon keeps float noise and the decay/rounding of the host row out of the trigger; the
/// smallest real wound is far above it.
/// </para>
/// </summary>
internal sealed class PlayerInjuryRule
{
	// A sustained wound can grow every render frame. Match follow-ups to the 10 Hz vitals
	// stream, but protect the unsent change from host echoes until its latest value is sent.
	private const int IntervalMs = 100;
	private int? _last;
	internal bool Pending { get; private set; }

	internal bool Due(bool increased, int now)
	{
		Pending |= increased;
		return Pending && (_last is not int sent || unchecked((uint)(now - sent)) >= IntervalMs);
	}

	internal void Sent(int now)
	{
		_last = now;
		Pending = false;
	}

	internal void Reset()
	{
		_last = null;
		Pending = false;
	}

	/// <summary>The rise a limb must show before it counts as an injury rather than numeric noise.</summary>
	internal const float BleedIncreaseEpsilon = 0.001f;

	/// <summary>True when any limb's bleed rose above the baseline by more than the epsilon.</summary>
	internal static bool AnyBleedRose(IReadOnlyList<float> baseline, IReadOnlyList<float> current)
	{
		for (var i = 0; i < baseline.Count && i < current.Count; i++)
		{
			// CrystalHealing subtracts ten even on intact limbs. The native clamp back to
			// zero must not send the other limbs' pre-heal values as a fresh injury.
			if (current[i] > Math.Max(0f, baseline[i]) + BleedIncreaseEpsilon)
			{
				return true;
			}
		}

		return false;
	}
}
