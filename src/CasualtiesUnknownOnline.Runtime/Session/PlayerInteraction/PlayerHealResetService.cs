using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Time;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>
/// The console cheat verb family (<c>/heal</c>, <c>/kill</c>) as a control plane: one invocation from the local console,
/// the host's judgement of a member's request, the target client's application of the host's instruction, and the answer
/// each side prints where the operator reads. The operation is a PARAMETER of the family, never a second protocol.
///
/// <para>
/// A reset or a kill is a mutation of the target's body, so by the judgment-ownership rule the target's own client is
/// where it runs and the host never writes another player's body (<c>docs/en/internals/judgment-ownership.md</c>). The
/// host's job is the permission (its cheat switch and roster, judged for every request that arrives), the roster of
/// targets it can place in this world, and the instruction: a HOST target is applied locally at once, a MEMBER target
/// receives <see cref="HealResetInstructionMsg"/> and applies the operation to its own live body. The member then reports a
/// reset's RESULT twice: the ordinary character snapshot, and the authority event <see cref="HealResetAppliedMsg"/> that
/// carries the host-owned continuous values the snapshot may not state. The host writes that event through the character
/// data's authority path, and this service is where the event is judged: its owner must be the sender, and it must answer
/// an instruction the host really issued to that member.
/// </para>
///
/// <para>
/// The two-sided check is the cheat family's, verbatim: a member's own client refuses a closed switch or a roster that does
/// not name it BEFORE anything is sent (the console's <c>CheatVerbGate</c>), and the host judges the same two rulings again
/// for every request that arrives — the client's copy is a prediction, never the verdict. The answer names the target and
/// the outcome (revived, limbs restored, hollow cleared, killed) or the refusal and its ground; it never says a request was
/// sent when the host already refused it.
/// </para>
///
/// <para>
/// This class holds the CONTROL PLANE: the wire events, the permission ruling, the target roster, the pending-instruction
/// table and the decision, per target, which application runs. The per-target application lives in
/// <see cref="BodyVerbApplier"/> (the only part that touches the body seams) and the answer building in
/// <see cref="BodyVerbAnswers"/>, so a new verb joins the family by naming its operation, not by growing this class.
/// </para>
///
/// <para>
/// The outstanding-instruction table is the authority anchor of the applied event, not a latency judgement: every
/// instruction gets an id, the target echoes it, and one instruction resolves at most one result. The liveness bound only
/// abandons an instruction whose answer never arrives (a target with no body, a lost client), so a stale entry cannot
/// accept a later or forged result; nothing measured about the network decides whether a reset is accepted.
/// </para>
/// </summary>
internal sealed class PlayerHealResetService : IHealResetControl, ISessionReset, IDisposable
{
	/// <summary>A selector cannot name more bodies than a session has members; the cap refuses a hand-built frame before it fans out.</summary>
	internal const int MaxTargets = 32;

	/// <summary>
	/// How long an instruction may wait for its applied event before it is abandoned. It drops an
	/// answer that has not arrived within the bound; the event normally arrives in the same command's
	/// round trip, and no latency value is ever an input to whether a result is accepted.
	/// </summary>
	internal const int InstructionTimeoutMs = 30_000;

	private readonly CommandRelayHub _relay;
	private readonly ISessionControl _session;
	private readonly PacketSender _sender;
	private readonly ICharacterDataControl _characters;
	private readonly PlayerCharacterAccess _access;
	private readonly IMemberCommandRules _memberRules;
	private readonly ITimeSource _time;
	private readonly BodyVerbAnswers _answers;
	private readonly BodyVerbApplier _applier;
	private readonly ILogger _log;

	/// <summary>The instructions this host issued to members and has not seen a result for, keyed by target — one outstanding instruction per body.</summary>
	private readonly Dictionary<ulong, PendingReset> _pending = [];

	/// <summary>Test/observability seam (InternalsVisibleTo): instructions this host awaits a result for.</summary>
	internal int PendingInstructionCount => _pending.Count;

	private ulong _nextInstructionId;

	public PlayerHealResetService(
		ISessionControl session,
		PacketSender sender,
		ICharacterDataControl characters,
		ILocalBodyReset localReset,
		ILocalBodyKill localKill,
		IMemberCommandRules memberRules,
		ITimeSource time,
		ILocalizationService localization,
		CommandRelayHub relay,
		ILogger<PlayerHealResetService> log)
	{
		_relay = relay;
		_relay.Expiring += PruneExpired;
		_session = session;
		_sender = sender;
		_characters = characters;
		_access = new PlayerCharacterAccess(session, characters);
		_memberRules = memberRules;
		_time = time;
		_answers = new BodyVerbAnswers(localization, log);
		_applier = new BodyVerbApplier(sender, localReset, localKill, _answers, log);
		_log = log;
		session.SessionEnded += ResetSessionState;
		session.MemberRemoved += ForgetInstruction;
	}

	private readonly record struct PendingReset(ulong InstructionId, long IssuedMs, ulong Actor, BodyOperation Operation)
	{
		internal string Verb => Operation == BodyOperation.Kill ? "kill" : "heal";
	}

	/// <inheritdoc />
	public event Action<HealResetResultMsg>? Answered;

	/// <inheritdoc />
	public ConsoleAnswer Apply(IReadOnlyList<ulong> targetSteamIds, BodyOperation operation)
	{
		if (!_session.SessionActive)
		{
			return ConsoleAnswer.Refused(
				"Refused: no active session — a cheat verb needs one: the host's own permission is the online switch, and a member's is the host's grant for the session.",
				"cheat.refused.no_session",
				operation == BodyOperation.Kill ? "kill" : "heal");
		}

		if (operation is not (BodyOperation.Heal or BodyOperation.HealWithoutReattachment or BodyOperation.Kill))
		{
			return ConsoleAnswer.Refused("Refused: the invocation names no body operation.", "cheat.refused.no_operation");
		}

		if (_session.Role == SessionRole.Guest)
		{
			var requested = DistinctTargets(targetSteamIds);
			_sender.Send(_session.HostSteamId, NetMsg.HealResetRequest, new HealResetRequestMsg { TargetSteamIds = requested, Operation = operation });
			_log.LogInformation("[BodyVerb] {Actor} requested {Operation} of {Count} player(s): {Targets}.",
				_session.LocalSteamId, operation, requested.Count, string.Join(", ", requested));
			return ConsoleAnswer.Silent;
		}

		var result = Execute(_session.LocalSteamId, targetSteamIds, operation);
		if (result.Parts.Count == 0)
		{
			return ConsoleAnswer.Silent;
		}

		var parts = new List<ConsoleAnswerPart>(result.Parts.Count);
		foreach (var part in result.Parts)
		{
			parts.Add(new ConsoleAnswerPart(part.Key, [.. part.Args]));
		}

		return result.Applied ? ConsoleAnswer.Ok(result.Answer, parts) : ConsoleAnswer.Refused(result.Answer, parts);
	}

	/// <inheritdoc />
	public void HandleRequest(ulong sender, HealResetRequestMsg msg)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		if (!_memberRules.CheatVerbsOpenToMembers)
		{
			RefuseRequest(sender, msg, _answers.Refused(_answers.AnswerLine("heal.answer.refused_switch_off")));
			return;
		}

		if (!_memberRules.AllowsCheatVerb(sender))
		{
			RefuseRequest(sender, msg, _answers.Refused(_answers.AnswerLine("heal.answer.refused_not_in_roster")));
			return;
		}

		if (msg.TargetSteamIds.Count > MaxTargets)
		{
			RefuseRequest(sender, msg, _answers.Refused(_answers.AnswerLine("heal.answer.refused_too_many", msg.TargetSteamIds.Count.ToString(CultureInfo.InvariantCulture), MaxTargets.ToString(CultureInfo.InvariantCulture))));
			return;
		}

		if (!_session.LocalInWorld)
		{
			RefuseRequest(sender, msg, _answers.Refused(_answers.AnswerLine("heal.answer.refused_host_not_in_world")));
			return;
		}

		if (msg.Operation is not (BodyOperation.Heal or BodyOperation.HealWithoutReattachment or BodyOperation.Kill))
		{
			RefuseRequest(sender, msg, _answers.Refused(_answers.AnswerLine("cheat.refused.no_operation")));
			return;
		}

		var outcome = Execute(sender, msg.TargetSteamIds, msg.Operation);
		if (outcome.Parts.Count == 0)
		{
			return;
		}

		if (outcome.Applied)
		{
			_relay.Feedback.Observe(sender, outcome.Answer, outcome.Parts);
		}

		_sender.Send(sender, NetMsg.HealResetResult, new HealResetResultMsg
		{
			Applied = outcome.Applied,
			Answer = outcome.Answer,
			Parts = outcome.Parts,
		});
	}

	/// <inheritdoc />
	public void HandleInstruction(ulong sender, HealResetInstructionMsg msg)
	{
		if (_session.Role != SessionRole.Guest || !_session.SessionActive)
		{
			_log.LogWarning("[HealReset] a reset instruction arrived while this process is {Role} — dropped.", _session.Role);
			return;
		}

		var reset = _applier.ApplyInstruction(msg, out var killed);
		// Successful heals report their authoritative health and limb state via the retrying character path.
		if (reset is not { Applied: true })
		{
			_sender.Send(sender, NetMsg.HealResetApplied, new HealResetAppliedMsg
			{
				OwnerSteamId = _session.LocalSteamId,
				InstructionId = msg.InstructionId,
				Killed = killed,
				Refusal = killed ? 0 : Math.Max(1, (int)(reset?.Refusal ?? LocalBodyResetOutcome.RefusalReason.NoBody)),
			});
		}
	}

	/// <inheritdoc />
	public void HandleApplied(ulong sender, HealResetAppliedMsg msg)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			_log.LogWarning("[HealReset] a reset result arrived while this process is {Role} — dropped.", _session.Role);
			return;
		}

		// The payload names a body; only the transport sender may speak for its own. The limb event's
		// handler carries the same rule for the same reason: a member ID in the payload is a claim.
		if (msg.OwnerSteamId != sender)
		{
			_log.LogWarning("[HealReset] dropped a reset result from {Sender} claiming owner {Owner}.", sender, msg.OwnerSteamId);
			return;
		}

		PruneExpired(_time.NowMs);
		if (!_pending.TryGetValue(sender, out var pending))
		{
			// No instruction this host issued is waiting for this member's result: the frame is
			// unsolicited. Writing it would let any member heal itself on demand, which is the cheat
			// permission's decision, not the wire's.
			_log.LogWarning("[HealReset] dropped an unsolicited reset result from {Sender} (instruction {InstructionId}): this host has no outstanding instruction for that player.",
				sender, msg.InstructionId);
			return;
		}

		if (pending.InstructionId != msg.InstructionId)
		{
			// A stale result (an older instruction answered after a newer one was issued) or a forged
			// id. Either way it is not the instruction that is outstanding, so it writes nothing.
			_log.LogWarning("[HealReset] dropped {Sender}'s reset result for instruction {AnsweredId}; the outstanding instruction is {OutstandingId}.",
				sender, msg.InstructionId, pending.InstructionId);
			return;
		}

		if (msg.Refusal != 0 || msg.Killed)
		{
			if (msg.Health is not null || msg.Limbs.Count != 0 || (msg.Killed && (pending.Operation != BodyOperation.Kill || msg.Refusal != 0)))
			{
				return;
			}

			_pending.Remove(sender);
			var target = BodyVerbAnswers.Argument(sender);
			if (msg.Killed)
			{
				_relay.Feedback.Complete(pending.Actor, ConsoleAnswer.Ok("Killed the player.", "kill.answer.applied", target));
			}
			else if (pending.Operation == BodyOperation.Kill)
			{
				_relay.Feedback.Complete(pending.Actor, ConsoleAnswer.Refused("Could not kill the player.", "kill.answer.refused_for", target));
			}
			else
			{
				var reason = BodyVerbAnswers.ResetRefusalKey(LocalBodyResetOutcome.Refused((LocalBodyResetOutcome.RefusalReason)msg.Refusal));
				_relay.Feedback.Complete(pending.Actor, ConsoleAnswer.Refused("Could not heal the player.",
					[new ConsoleAnswerPart("heal.answer.refused_for", target), new ConsoleAnswerPart(reason)]));
			}

			return;
		}

		if (pending.Operation == BodyOperation.Kill)
		{
			return;
		}

		if (!_characters.ApplyHealResetEvent(msg))
		{
			_log.LogWarning("[HealReset] refused {Sender}'s reset result for instruction {InstructionId}; the previous snapshot stands and the instruction stays outstanding until it expires.",
				sender, msg.InstructionId);
			return;
		}

		_pending.Remove(sender);
		if (_session.TryGetMember(sender, out var member))
		{
			member.HealInstructionId = msg.InstructionId;
		}

		// Only the validated result belongs on the ordinary reliable presentation path.
		var body = new LimbStateEventMsg
		{
			OwnerSteamId = sender,
			Health = msg.Health!.Copy(),
			Limbs = [.. msg.Limbs.Select(CharacterDataClone.Limb)],
		};
		_session.BroadcastExcept(sender, NetMsg.LimbStateEvent, body);
		_characters.FireLimbStateEventReceived(sender, body);
		var outcome = LocalBodyResetOutcome.AppliedNow(msg.Revived, Math.Clamp(msg.RestoredLimbs, 0, msg.Limbs.Count), msg.HollowCleared);
		_relay.Feedback.Complete(pending.Actor, ConsoleAnswer.Ok(BodyVerbAnswers.Applied(sender, outcome),
			"heal.answer.reset_applied", BodyVerbAnswers.ResetArguments(sender, outcome)));

		_log.LogInformation("[HealReset] {Sender} applied the reset for instruction {InstructionId}.",
			sender, msg.InstructionId);
	}

	/// <inheritdoc />
	public void FireAnswered(HealResetResultMsg msg)
	{
		if (_session.Role != SessionRole.Guest)
		{
			_log.LogWarning("[HealReset] an answer arrived while this process is {Role} — dropped.", _session.Role);
			return;
		}

		Answered?.Invoke(msg);
	}

	/// <summary>
	/// The host's shared path for its own console and a member's request: apply the operation to the host's own body
	/// when the host is named, instruct every named member's client, and answer in one sentence. The roster (dedupe and
	/// in-world) is decided here; the application of one admitted target is <see cref="BodyVerbApplier"/>'s.
	/// </summary>
	private (bool Applied, string Answer, List<ConsoleAnswerPartMsg> Parts) Execute(ulong actor, IReadOnlyList<ulong> requested, BodyOperation operation)
	{
		var targets = DistinctTargets(requested);
		if (targets.Count == 0)
		{
			return (false, "Refused: the request names no player.", [_answers.AnswerPart("heal.answer.refused_no_player")]);
		}

		var nowMs = _time.NowMs;
		PruneExpired(nowMs);
		var applied = true;
		var parts = new List<string>(targets.Count);
		var keyedParts = new List<ConsoleAnswerPartMsg>(targets.Count);
		foreach (var target in targets)
		{
			if (target == _session.LocalSteamId)
			{
				if (!_session.LocalInWorld)
				{
					applied = false;
					// The remote branch below says which target it refused; this one wrote nothing at all, so a caller
					// that only reads the console's `applied` (which answers "the line was run", not "the body moved")
					// saw a silent success. Measured 2026-11-29 00:37:51: a world rebuild had the session's own scene
					// report 1.5 s behind the game's presence, '/heal @a' answered applied, and no [HealReset] line
					// existed to explain why the abdomen stayed at 63.905.
					_log.LogWarning("[HealReset] {Actor} named this client, which has not reported a world yet ({Role}) — nothing was written.",
						actor, _session.Role);
					parts.Add(BodyVerbAnswers.RefusedFor(target, "this client is not in a world, so there is no body to reset."));
					keyedParts.Add(_answers.AnswerPart("heal.answer.refused_for", BodyVerbAnswers.Argument(target)));
					keyedParts.Add(_answers.AnswerPart("heal.answer.reason_host_not_in_world"));
					continue;
				}

				var local = _applier.ApplyLocally(actor, target, operation);
				applied &= local.Ok;
				parts.Add(local.Line);
				keyedParts.AddRange(local.Parts);
				continue;
			}

			if (!_access.IsInWorld(target))
			{
				applied = false;
				parts.Add(BodyVerbAnswers.RefusedFor(target, "not in this world (left, or no snapshot yet)."));
				keyedParts.Add(_answers.AnswerPart("heal.answer.refused_for", BodyVerbAnswers.Argument(target)));
				keyedParts.Add(_answers.AnswerPart("heal.answer.reason_target_not_in_world"));
				_log.LogWarning("[HealReset] {Actor} named {Target}, which is not in this world — refused for that target.", actor, target);
				continue;
			}

			// The instruction id is the host's ticket for the applied event: the target echoes it, and
			// the write is accepted only while this is the outstanding instruction for that body.
			var instructionId = ++_nextInstructionId;
			// A loopback transport can return an acknowledgement before TrySend returns.
			_pending.TryGetValue(target, out var previous);
			_pending[target] = new PendingReset(instructionId, nowMs, actor, operation);
			var instructed = _applier.InstructMember(actor, target, operation, instructionId);
			if (instructed.Ok)
			{
				if (previous.InstructionId != 0)
				{
					Unconfirmed(target, previous);
				}

				continue;
			}

			if (previous.InstructionId != 0)
			{
				_pending[target] = previous;
			}
			else
			{
				_pending.Remove(target);
			}

			applied = false;
			parts.Add(instructed.Line);
			keyedParts.AddRange(instructed.Parts);
		}

		return (applied, string.Join(" ", parts), keyedParts);
	}

	/// <summary>
	/// Abandon instructions whose result never arrived. It is the family's liveness bound: it can
	/// abandon a result the host did not see within the bound, and it never judges what the target's
	/// body may state — timing is not an input to acceptance, only to whether an answerless
	/// instruction stops waiting.
	/// </summary>
	private void PruneExpired(long nowMs)
	{
		if (_pending.Count == 0)
		{
			return;
		}

		List<ulong>? expired = null;
		foreach (var entry in _pending)
		{
			if (nowMs - entry.Value.IssuedMs > InstructionTimeoutMs)
			{
				(expired ??= []).Add(entry.Key);
			}
		}

		if (expired is null)
		{
			return;
		}

		foreach (var target in expired)
		{
			var instructionId = _pending[target].InstructionId;
			ForgetInstruction(target);
			_log.LogInformation("[HealReset] instruction {InstructionId} to {Target} expired without an applied result.",
				instructionId, target);
		}
	}

	/// <summary>Session teardown: the instructions belong to the session that issued them (the ISessionReset contract).</summary>
	public void ResetSessionState()
	{
		if (_pending.Count > 0)
		{
			_log.LogInformation("[HealReset] dropping {Count} outstanding reset instruction(s): the session ended.", _pending.Count);
			_pending.Clear();
		}
	}

	private void ForgetInstruction(ulong owner)
	{
		if (_pending.Remove(owner, out var pending))
		{
			Unconfirmed(owner, pending);
		}
	}

	private void Unconfirmed(ulong target, PendingReset pending) =>
		_relay.Feedback.Complete(pending.Actor, ConsoleAnswer.Refused("No confirmation from the player.",
			"command.owner_timeout", pending.Verb, BodyVerbAnswers.Argument(target)));

	public void Dispose()
	{
		_relay.Expiring -= PruneExpired;
		_session.MemberRemoved -= ForgetInstruction;
		_session.SessionEnded -= ResetSessionState;
	}

	/// <summary>
	/// Deduplicate a request's target list, drop the zero id, and preserve the caller's order: a
	/// selector expansion and a hand-built frame both arrive here, and resetting one body twice
	/// would only produce two identical instructions.
	/// </summary>
	private static List<ulong> DistinctTargets(IReadOnlyList<ulong> requested)
	{
		var seen = new HashSet<ulong>();
		var targets = new List<ulong>(requested.Count);
		foreach (var target in requested)
		{
			if (target != 0 && seen.Add(target))
			{
				targets.Add(target);
			}
		}

		return targets;
	}

	private void RefuseRequest(ulong requester, HealResetRequestMsg request, HealResetResultMsg answer)
	{
		_log.LogWarning("[HealReset] request from {Requester} for {Count} target(s) refused.", requester, request.TargetSteamIds.Count);
		_sender.Send(requester, NetMsg.HealResetResult, answer);
	}
}
