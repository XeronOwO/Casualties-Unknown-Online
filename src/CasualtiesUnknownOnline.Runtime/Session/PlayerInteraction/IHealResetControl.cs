using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Coordinates body commands. Remote changes are announced after the owner confirms the operation.</summary>
public interface IHealResetControl
{
	/// <summary>The host's answer to this member's request arrived — the console prints it.</summary>
	event Action<HealResetResultMsg>? Answered;

	/// <summary>
	/// One invocation of a body verb on this client — <c>/heal</c> (<see cref="BodyOperation.Heal"/>)
	/// or <c>/kill</c> (<see cref="BodyOperation.Kill"/>). The host applies the operation to its own
	/// body and instructs the member targets. Pending work returns a silent answer until the host has a result.
	/// </summary>
	ConsoleAnswer Apply(IReadOnlyList<ulong> targetSteamIds, BodyOperation operation);

	/// <summary>Host only: a member's heal request arrived — judge this host's cheat switch and roster, then carry the reset out.</summary>
	void HandleRequest(ulong sender, HealResetRequestMsg msg);

	/// <summary>Target client: the host instructed this client to reset its own body.</summary>
	void HandleInstruction(ulong sender, HealResetInstructionMsg msg);

	/// <summary>
	/// Host only: a target's client reports the reset its instruction produced. The sender must be
	/// the body's owner and the event must answer an instruction this host issued to that member
	/// and has not resolved yet; a result that answers nothing writes nothing. An accepted result is
	/// stored through the character data's AUTHORITY path, so the reset's host-owned values are kept
	/// instead of filtered like a plain report.
	/// </summary>
	void HandleApplied(ulong sender, HealResetAppliedMsg msg);

	/// <summary>Guest only: a heal answer arrived from the host.</summary>
	void FireAnswered(HealResetResultMsg msg);
}
