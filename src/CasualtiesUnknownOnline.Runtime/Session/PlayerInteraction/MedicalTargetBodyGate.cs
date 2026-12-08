using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Runtime.Time;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>
/// The target-body verdict seam of the medical operation family. The host
/// validates what it owns (participants, the operator's item facts, the claims),
/// PARKS the start request here and asks the TARGET's client; the target runs the
/// target half of the preconditions (<see cref="MedicalTargetBodyValidator"/>)
/// against its OWN live body and answers, and the parked request continues on that
/// answer — commit on an accept, the target's own reason on a reject.
/// <para>
/// The liveness bound is not a judgment parameter: it only abandons a request the
/// target never answered, so a peer that is silent leaves the operator with an
/// explicit refusal instead of a start that waits forever. No measured latency,
/// window guess or tolerance enters any verdict.
/// </para>
/// </summary>
internal sealed class MedicalTargetBodyGate(
	ISessionControl session,
	PacketSender sender,
	PlayerCharacterAccess access,
	ILocalCharacterCapture localCapture,
	ITimeSource time,
	ILogger log,
	Func<WorldReportGeneration?>? generation = null)
{
	/// <summary>
	/// How long a parked request waits for the target's answer before it is
	/// abandoned. It exists so an unanswered request cannot leave the operator's UI
	/// hanging; it never decides what the target's body allows, and it is deliberately
	/// generous compared with a round trip (a slow-but-answering target must not be
	/// treated as a refused one).
	/// </summary>
	private const int AnswerTimeoutMs = 3000;
	internal const int OrganicCutIdleMs = 20000;

	private readonly ISessionControl _session = session;
	private readonly PacketSender _sender = sender;
	private readonly PlayerCharacterAccess _access = access;
	private readonly ILocalCharacterCapture _localCapture = localCapture;
	private readonly ITimeSource _time = time;
	private readonly ILogger _log = log;

	private readonly Dictionary<ulong, PendingCheck> _pending = [];
	private readonly Dictionary<ulong, CheckedRemoval> _removals = [];
	private readonly Dictionary<ulong, CheckedOrganicCut> _organicCuts = [];
	private ulong _nextRequestId;
	private ulong _lastRemoteCheckId;

	private readonly record struct CheckedRemoval(long AtMs, Func<IReadOnlyList<CharacterLimbMsg>?> Apply);
	private readonly record struct CheckedOrganicCut(long AtMs, ulong Operation, int Sequence, Func<float, float?, IReadOnlyList<CharacterLimbMsg>?> Apply);

	/// <summary>The host's read-only view of parked start requests (the cut policy's probe reads open sessions, not these — a parked request holds no claim and mutates nothing).</summary>
	internal int PendingCount => _pending.Count;

	/// <summary>The target client's answer: whether its own body allows the operation, the reason when it does not, and the live piece count the shrapnel family needs.</summary>
	internal readonly record struct TargetBodyVerdict(bool Accepted, string Reason, int ShrapnelCount, ulong ProstheticCheckId = 0, ulong OrganicCheckId = 0,
		FleshRebuilderEffect RebuilderEffect = FleshRebuilderEffect.None);

	private readonly record struct PendingCheck(ulong Operator, ulong Target, long AskedMs, Action<TargetBodyVerdict> OnVerified);

	/// <summary>
	/// Host side: park a start request whose only open question is the target's body.
	/// When the host IS the target the verdict is taken here and now — the host's own
	/// client is the client that owns that body, so no message is needed for it.
	/// </summary>
	internal void Begin(
		ulong operatorId,
		ulong target,
		int limbIndex,
		MedicalOperationKind kind,
		Action<TargetBodyVerdict> onVerified,
		string? requiredProsthesisId = null,
		bool dislocationRequiresProsthesis = false,
		WorldReportGeneration? rebuilderGeneration = null,
		int rebuilderPatientDeaths = 0)
	{
		var request = new MedicalOperationTargetCheckRequestMsg
		{
			RequestId = ++_nextRequestId,
			OperatorSteamId = operatorId,
			LimbIndex = limbIndex,
			Kind = kind,
			RequiredProsthesisId = requiredProsthesisId,
			DislocationRequiresProsthesis = dislocationRequiresProsthesis,
			RebuilderGeneration = WorldReportGeneration.Stamp(rebuilderGeneration),
			RebuilderPatientDeaths = rebuilderPatientDeaths,
		};
		if (target == _session.LocalSteamId)
		{
			onVerified(VerifyLocal(request));
			return;
		}

		_pending[request.RequestId] = new PendingCheck(operatorId, target, _time.NowMs, onVerified);
		_log.LogDebug(
			"[MedicalTargetCheck] asking {Target} whether its body allows {Kind} on limb {Limb} (request {RequestId}, operator {Operator}).",
			target, kind, limbIndex, request.RequestId, operatorId);
		_sender.Send(target, NetMsg.MedicalOperationTargetCheckRequest, request);
	}

	/// <summary>Target side: answer the host's check from THIS client's own body.</summary>
	internal void HandleRequest(ulong senderId, MedicalOperationTargetCheckRequestMsg msg)
	{
		if (_session.Role == SessionRole.Host || senderId != _session.HostSteamId)
		{
			_log.LogWarning("[MedicalTargetCheck] refused a body check from {Sender}: only the host asks.", senderId);
			return;
		}

		if (msg.Kind == MedicalOperationKind.Amputation && msg.RequestId <= _lastRemoteCheckId)
		{
			return;
		}

		if (msg.Kind == MedicalOperationKind.Amputation)
		{
			_lastRemoteCheckId = msg.RequestId;
		}

		var verdict = VerifyLocal(msg);
		_log.LogInformation(
			"[MedicalTargetCheck] answered request {RequestId} for {Operator} ({Kind} limb {Limb}): {Verdict}.",
			msg.RequestId, msg.OperatorSteamId, msg.Kind, msg.LimbIndex,
			verdict.Accepted ? "this body allows it" : verdict.Reason);
		_sender.Send(_session.HostSteamId, NetMsg.MedicalOperationTargetCheckAnswer, new MedicalOperationTargetCheckAnswerMsg
		{
			RequestId = msg.RequestId,
			Accepted = verdict.Accepted,
			RejectReason = verdict.Accepted ? null : verdict.Reason,
			ShrapnelCount = verdict.ShrapnelCount,
			ImmediateProstheticRemoval = verdict.ProstheticCheckId != 0,
			OrganicAmputationChecked = verdict.OrganicCheckId != 0,
			RebuilderEffect = verdict.RebuilderEffect,
		});
	}

	/// <summary>Host side: the target's answer resolves the parked request it names.</summary>
	internal void HandleAnswer(ulong senderId, MedicalOperationTargetCheckAnswerMsg msg)
	{
		if (_session.Role != SessionRole.Host)
		{
			return;
		}

		if (!_pending.TryGetValue(msg.RequestId, out var pending))
		{
			_log.LogWarning("[MedicalTargetCheck] answer {RequestId} from {Sender} matches no parked request.", msg.RequestId, senderId);
			return;
		}

		if (pending.Target != senderId)
		{
			_log.LogWarning(
				"[MedicalTargetCheck] answer {RequestId} came from {Sender}, not from the asked target {Target}; dropped.",
				msg.RequestId, senderId, pending.Target);
			return;
		}

		_pending.Remove(msg.RequestId);
		var verdict = new TargetBodyVerdict(msg.Accepted, msg.RejectReason ?? "", msg.ShrapnelCount,
			msg.Accepted && msg.ImmediateProstheticRemoval && !msg.OrganicAmputationChecked ? msg.RequestId : 0,
			msg.Accepted && msg.OrganicAmputationChecked && !msg.ImmediateProstheticRemoval ? msg.RequestId : 0,
			msg.Accepted ? msg.RebuilderEffect : FleshRebuilderEffect.None);
		_log.LogInformation(
			"[MedicalTargetCheck] request {RequestId} answered by {Target}: {Verdict}.",
			msg.RequestId, senderId, verdict.Accepted ? "this body allows it" : verdict.Reason);
		pending.OnVerified(verdict);
	}

	/// <summary>Host side: abandon requests whose target has not answered within the liveness bound.</summary>
	internal void Tick()
	{
		var now = _time.NowMs;
		foreach (var expired in _removals.Where(entry => now - entry.Value.AtMs >= AnswerTimeoutMs * 2).Select(entry => entry.Key).ToArray())
		{
			_removals.Remove(expired);
		}

		foreach (var expired in _organicCuts.Where(entry => now - entry.Value.AtMs >= OrganicCutIdleMs).Select(entry => entry.Key).ToArray())
		{
			_organicCuts.Remove(expired);
		}

		if (_session.Role != SessionRole.Host || _pending.Count == 0)
		{
			return;
		}

		foreach (var entry in _pending.ToList())
		{
			if (now - entry.Value.AskedMs < AnswerTimeoutMs)
			{
				continue;
			}

			_pending.Remove(entry.Key);
			_log.LogWarning(
				"[MedicalTargetCheck] request {RequestId} to {Target} was not answered within {Timeout} ms; the start is refused.",
				entry.Key, entry.Value.Target, AnswerTimeoutMs);
			entry.Value.OnVerified(new TargetBodyVerdict(false, "Target did not answer the body check.", 0));
		}
	}

	/// <summary>Host side: a member left — a parked request it was part of cannot resolve any more.</summary>
	internal void OnMemberRemoved(ulong steamId)
	{
		if (_session.Role != SessionRole.Host || _pending.Count == 0)
		{
			return;
		}

		foreach (var entry in _pending.ToList())
		{
			if (entry.Value.Target == steamId)
			{
				_pending.Remove(entry.Key);
				_log.LogWarning(
					"[MedicalTargetCheck] target {Target} left before answering request {RequestId}; the start is refused.",
					steamId, entry.Key);
				entry.Value.OnVerified(new TargetBodyVerdict(false, "Target left before answering the body check.", 0));
			}
			else if (entry.Value.Operator == steamId)
			{
				_pending.Remove(entry.Key);
				_log.LogInformation("[MedicalTargetCheck] operator {Operator} left; request {RequestId} is dropped.", steamId, entry.Key);
			}
		}
	}

	/// <summary>Host side: session teardown drops every parked request (the sessions they belonged to are gone too).</summary>
	internal void Clear()
	{
		_pending.Clear();
		_removals.Clear();
		_organicCuts.Clear();
		_lastRemoteCheckId = 0;
	}

	internal IReadOnlyList<CharacterLimbMsg>? ApplyCheckedRemoval(ulong id) =>
		_removals.TryGetValue(id, out var checkedRemoval) && _removals.Remove(id)
		&& _time.NowMs - checkedRemoval.AtMs < AnswerTimeoutMs * 2 ? checkedRemoval.Apply() : null;

	internal IReadOnlyList<CharacterLimbMsg>? ApplyCheckedOrganicCut(ProstheticRemovalInstructionMsg msg)
	{
		if (msg.OrganicExposure is not { } exposure || msg.Sequence <= 0
			|| !_organicCuts.TryGetValue(msg.BodyCheckId, out var checkedCut)
			|| _time.NowMs - checkedCut.AtMs >= OrganicCutIdleMs
			|| checkedCut.Operation != 0 && checkedCut.Operation != msg.OperationId || msg.Sequence <= checkedCut.Sequence)
		{
			return null;
		}

		var result = checkedCut.Apply(exposure, msg.OrganicTerminalExposure);
		if (result is null || msg.OrganicTerminalExposure.HasValue)
		{
			_organicCuts.Remove(msg.BodyCheckId);
		}
		else
		{
			_organicCuts[msg.BodyCheckId] = checkedCut with { AtMs = _time.NowMs, Operation = msg.OperationId, Sequence = msg.Sequence };
		}

		return result;
	}

	/// <summary>
	/// Run the target half against the LOCAL body. The answer always comes from the client
	/// that owns the body; what differs between compositions is where the body is read from.
	/// A composition WITH a live capture is asked for the body and nothing else — a null there
	/// is that client's own answer "my body cannot be read right now", and it is refused
	/// rather than replaced by a stored snapshot, which on a guest is the character it entered
	/// the world with. A composition WITHOUT a live capture has no live source at all, so the
	/// local side's own stored snapshot is the best statement about its own body that exists.
	/// </summary>
	private TargetBodyVerdict VerifyLocal(MedicalOperationTargetCheckRequestMsg msg)
	{
		var (requestId, limbIndex, kind) = (msg.RequestId, msg.LimbIndex, msg.Kind);
		if (kind == MedicalOperationKind.FleshRebuilder)
		{
			return VerifyRebuilder(msg);
		}

		if (requestId != 0 && _session.LocalInWorld && kind == MedicalOperationKind.Amputation
			&& _localCapture is ILocalProstheticRemoval removal
			&& removal.CheckProstheticRemoval(limbIndex) is { } apply)
		{
			if (!_removals.ContainsKey(requestId))
			{
				_removals.Add(requestId, new CheckedRemoval(_time.NowMs, apply));
			}

			return new TargetBodyVerdict(true, "", 0, requestId);
		}

		if (kind == MedicalOperationKind.Amputation)
		{
			if (requestId != 0 && _session.LocalInWorld && _localCapture is ILocalOrganicAmputation native
				&& native.CheckOrganicAmputation(limbIndex) is { } cut)
			{
				_organicCuts.Add(requestId, new CheckedOrganicCut(_time.NowMs, 0, 0, cut));
				return new TargetBodyVerdict(true, "", 0, OrganicCheckId: requestId);
			}

			return new TargetBodyVerdict(false, "Target limb cannot be amputated.", 0);
		}

		var data = _localCapture.CaptureLocal();
		if (data is null && !_localCapture.HasLiveCapture)
		{
			data = _access.GetCharacterData(_session.LocalSteamId);
		}

		if (data is null)
		{
			// Either the live body could not be read, or there is no stored snapshot either.
			// Both mean this client cannot answer for its body right now, and an unanswerable
			// target is refused instead of being judged by another client on its behalf.
			return new TargetBodyVerdict(false, "Target body is unavailable.", 0);
		}

		return MedicalTargetBodyValidator.TryValidate(data, kind, limbIndex, out var shrapnelCount, out var reason, msg.RequiredProsthesisId, msg.DislocationRequiresProsthesis)
			? new TargetBodyVerdict(true, "", shrapnelCount)
			: new TargetBodyVerdict(false, reason, 0);
	}

	private TargetBodyVerdict VerifyRebuilder(MedicalOperationTargetCheckRequestMsg msg)
	{
		if (msg.RequestId == 0 || !_session.SessionActive || !_session.LocalInWorld
			|| WorldReportGeneration.Relate(generation?.Invoke(), msg.RebuilderGeneration) != WorldGenerationRelation.Current
			|| !_localCapture.HasLiveCapture || _localCapture.CaptureLocal() is not { Health: { Alive: true } health } data
			|| data.Deaths != msg.RebuilderPatientDeaths || msg.LimbIndex < 0
			|| data.Limbs.Find(row => row.Index == msg.LimbIndex) is not { IsHead: true, Dismembered: false })
		{
			return new TargetBodyVerdict(false, "Current head is not available for treatment.", 0);
		}

		return new TargetBodyVerdict(true, "", 0,
			RebuilderEffect: FleshRebuilderTreatment.Select(health.BothEyesGone, health.Disfigured, health.EyeGone));
	}
}
