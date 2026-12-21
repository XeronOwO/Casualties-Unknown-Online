using System;
using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>
/// Host: while the start gate waits, re-sends the current <c>WorldJoin</c> once a second.
/// The entry instruction is one-shot; a peer that handshakes while the host's params are not
/// yet published misses it, and both sides then wait for the 30 s force. A member that already
/// arrived and returned to the menu is no longer waiting for this entry.
/// Each invitation is preceded by the member's character hand-over: the instruction is the
/// edge at which the member builds its body, and a body built first replaces the restored
/// character with the starting supplies (see <see cref="CharacterDataSync.HandOverEnteringMembers"/>).
/// </summary>
internal sealed class StartGateJoinPump(ISessionControl session, IWorldControl world, CharacterDataSync characterData, ILogger log)
{
	// The member's own world load measured 37-50 s in a sandbox client (2026-11-27: savetime-1 48.6 s); a
	// ten-second window closed before the member could answer, so every continue row paid a manual rejoin.
	private const long ContinueResendWindowMs = 60_000;

	private long _lastTick;
	private long _continueDeadline;
	private bool _freshRunGate;

	internal void EndContinueInvitations()
	{
		_continueDeadline = 0;
		_lastTick = 0;
		_freshRunGate = false;
	}

	/// <summary>
	/// Host: a Continue restores a run whose epoch is newer than the one the member
	/// last followed. The member can still look in-world while its scene returns to
	/// the menu, so the one-shot in-world join is skipped; keep inviting for a short
	/// window until the member reports out of the world and receives the new epoch.
	/// </summary>
	internal bool ArmAfterContinue()
	{
		if (session.Role != SessionRole.Host || !session.SessionActive)
		{
			return true;
		}

		// A continue announces a run entry: every member still outside takes its restored
		// character before the invitation below, however many times this pump repeats it.
		characterData.BeginRunEntry();
		_continueDeadline = Environment.TickCount + ContinueResendWindowMs;
		_lastTick = 0;
		world.SetHostRunPending(true);
		return true;
	}

	internal void PublishHostEntry(Action playImmediately)
	{
		// The live scene now supplies the entry condition for later handshakes.
		world.SetHostRunPending(false);
		InviteWaitingMembers(retry: false);
		if (world.StartStartGate())
		{
			_freshRunGate = true;
			log.LogInformation("Host entered the world — waiting for members before everyone starts.");
			return;
		}

		world.SetFreshRunCharacterChoice(false);
		// With no armed gate there will be no release callback to advance the local phase.
		playImmediately();
		log.LogInformation("Host entered the world — no one to wait for, starting immediately.");
	}

	internal void Update()
	{
		if (session.Role != SessionRole.Host || !session.SessionActive)
		{
			EndContinueInvitations();
			return;
		}

		var now = Environment.TickCount;
		if (_continueDeadline != 0 && now - _continueDeadline >= 0)
		{
			_continueDeadline = 0;
		}

		if ((!world.StartGateActive && _continueDeadline == 0) || !world.HasCommittedRunBaseline)
		{
			if (_freshRunGate && !world.StartGateActive && _continueDeadline == 0)
			{
				_freshRunGate = false;
				world.SetFreshRunCharacterChoice(false);
			}

			_lastTick = 0;
			return;
		}

		if (_lastTick != 0 && now - _lastTick < 1_000)
		{
			return;
		}

		_lastTick = now;
		InviteWaitingMembers(retry: true);
	}

	private void InviteWaitingMembers(bool retry)
	{
		if (retry && !session.Members.Any(member => member.AwaitingWorldEntry))
		{
			return;
		}

		characterData.HandOverEnteringMembers();
		world.SendWorldJoin(world.WorldParams?.IsTutorial ?? false, retry);
	}
}
