using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>
/// The LOCAL body's owner-state event: the full post-event limb/health payload a limb latch, an injury rise and the heal reset all send, plus the injury trigger
/// that decides when a rise in a limb's bleed is an injury the owner must report.
/// </summary>
/// <remarks>
/// Tracks the current body's bleed baseline. A guest can report isolated bleeding treatment without
/// reporting unrelated changes to tissue health.
/// Host writes advance the baseline explicitly; a frame counter cannot distinguish a local wound from a host write.
/// </remarks>
internal sealed class OwnerStateEventReporter(
	ISessionControl session,
	ICharacterDataControl characterData,
	Func<Body, CharacterHealthMsg> captureHealth,
	Func<Body, IReadOnlyList<CharacterLimbMsg>> captureLimbs,
	ILogger log)
{
	private Body? _injuryBody; // Unity object — ==
	private float[] _injuryBleedBaseline = [];
	private float[] _scratch = [];
	private ulong _nextSequence;
	private ulong _sentSequence;
	private bool _retryInjury;
	private bool _retryCare;
	private readonly PlayerInjuryRule _injuries = new();
	private readonly StreamLogWindow<ulong> _injuryReports = new();

	/// <summary>
	/// The local body's limb latch changed (BreakBone/MendBone/Dislocate/UnDislocate/Dismember — the patch verified the write): capture the body's FULL post-event
	/// terminal state (every limb + the body health — Dismember also deactivates the lower limbs and mutates the connected limbs, Limb.cs:91-145) and report it (guest
	/// to host) or broadcast it (host) as the dedicated LimbStateEvent event. The limb indices into Body.limbs ride the message (the same index space the 1 Hz
	/// snapshot uses).
	/// </summary>
	internal void ReportLimbStateEvent(Limb limb)
	{
		if (!session.SessionActive || CallContext.IsReplayedRemoteFact)
		{
			// The heal reset mutates the local body under RemoteApply and then sends its own
			// authority report; the intermediate limb latches must not also travel as ordinary
			// events, or the host refuses the jump and pushes its pre-reset record back.
			return;
		}

		var body = limb.body;
		if (body == null) // Unity object — ==
		{
			log.LogWarning("[LimbEvent] limb has no body — not reported.");
			return;
		}

		for (var i = 0; i < body.limbs.Length; i++)
		{
			if (body.limbs[i] == limb) // Unity objects — ==
			{
				if (Send(body))
				{
					log.LogInformation("[LimbEvent] reported local limb {Limb}.", i);
				}
				return;
			}
		}

		log.LogWarning("[LimbEvent] limb not found in its body's limbs array — not reported.");
	}

	/// <summary>
	/// Send the owner's FULL limb/body state as the owner-state event. A limb latch (the patches) and an injury (the bleed-rise detector) both use it: the payload
	/// is the post-event state, so the host applies the event's limbs (the injury's bleed included) while
	/// <see cref="EnemyTerminalStateApplier.ApplyLimbState"/> keeps the host's two continuous blood values. The host relays it to the other guests like any other
	/// owner event.
	/// </summary>
	internal void ReportOwnerStateEvent(Body body, string reason)
	{
		if (!session.SessionActive || body == null || CallContext.IsReplayedRemoteFact) // Unity object — ==
		{
			return;
		}

		if (Send(body))
		{
			if (reason != "injury")
			{
				log.LogInformation("[LimbEvent] reported local owner state ({Reason}).", reason);
			}
			else if (_injuryReports.TryLog(session.LocalSteamId, Environment.TickCount, out var held))
			{
				log.LogInformation("[LimbEvent] reported local injury sequence {Sequence} ({Held} other updates).", _sentSequence, held);
			}
			else
			{
				log.LogDebug("[LimbEvent] reported local injury sequence {Sequence}.", _sentSequence);
			}
		}
	}

	private bool Send(Body body)
	{
		RebaseInjury(body);
		return TrySend(Capture(body));
	}

	internal bool TrySend(LimbStateEventMsg report)
	{
		report.OwnerSequence = ++_nextSequence;
		if (!characterData.SendLimbStateEvent(report))
		{
			_retryCare = report.TreatmentTotals.Count != 0;
			_retryInjury = !_retryCare;
			return false;
		}
		_retryInjury = _retryCare = false;
		_injuries.Sent(Environment.TickCount);
		_sentSequence = report.OwnerSequence;
		return true;
	}

	// Old unreliable rows can arrive even after the first matching row. Keep the sequence until
	// another reliable event or a new body, including when the host refused the change.
	internal bool CoversLocalEvent(ulong sequence) => !_retryInjury && !_retryCare && !_injuries.Pending && (_sentSequence == 0 || sequence == _sentSequence);

	/// <summary>Report a local injury or explicit treatment before a host write can erase it.</summary>
	internal void ReportInjury(Body body)
	{
		var previous = _injuryBleedBaseline;
		var comparable = ReferenceEquals(_injuryBody, body) && previous.Length == body.limbs.Length;
		RebaseInjury(body);
		var care = LocalBleedingCare.TakePending(body) || _retryCare;
		var injury = comparable && PlayerInjuryRule.AnyBleedRose(previous, _injuryBleedBaseline);
		if (care && session.Role == SessionRole.Guest && !_retryInjury && !_injuries.Pending && !injury)
		{
			// A surgical dose can coincide with other effects that are not limb injuries.
			// Send just the totals. The next normal snapshot also carries them if delivery fails.
			var report = new LimbStateEventMsg { OwnerSteamId = session.LocalSteamId };
			foreach (var limb in body.limbs)
			{
				report.TreatmentTotals.Add(LocalBleedingCare.Read(limb));
			}
			TrySend(report);
			return;
		}
		if (_retryInjury || _injuries.Due(injury || care, Environment.TickCount))
		{
			ReportOwnerStateEvent(body, "injury");
		}
	}

	/// <summary>Start a baseline from a sampled body, including after a host write that must not be echoed.</summary>
	internal void RebaseInjury(Body body)
	{
		var limbs = body.limbs;
		if (!ReferenceEquals(_injuryBody, body) || _injuryBleedBaseline.Length != limbs.Length)
		{
			ResetInjury();
		}
		var current = _scratch.Length == limbs.Length ? _scratch : new float[limbs.Length];
		for (var i = 0; i < limbs.Length; i++)
		{
			current[i] = limbs[i].bleedAmount;
		}

		_injuryBody = body;
		_scratch = _injuryBleedBaseline;
		_injuryBleedBaseline = current;
	}

	/// <summary>Drop the baseline across a restore or body/session exit.</summary>
	internal void ResetInjury()
	{
		_injuries.Reset();
		_injuryReports.Reset();
		_injuryBody = null;
		_sentSequence = 0;
		_retryInjury = false;
		_retryCare = false;
	}

	private LimbStateEventMsg Capture(Body body) =>
		new()
		{
			OwnerSteamId = session.LocalSteamId,
			Health = captureHealth(body),
			Limbs = [.. captureLimbs(body)],
		};
}
