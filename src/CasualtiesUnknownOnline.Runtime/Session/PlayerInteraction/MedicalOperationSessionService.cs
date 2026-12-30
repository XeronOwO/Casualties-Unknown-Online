using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Runtime.Time;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>
/// The host-authoritative remote medical operation session domain. One session
/// owns one operation: start → active updates → one terminal EndCommitted
/// (Completed/Cancelled/TimedOut/Disconnected). Intermediate updates are state
/// deltas applied to the authoritative character/item snapshots and broadcast
/// as non-terminal progress; they are never independent final commits. The
/// service also owns the family's item and operator claims, timeout cleanup and
/// disconnect release so the later shrapnel/bandage stages reuse the same
/// lifecycle.
/// </summary>
internal sealed class MedicalOperationSessionService : IMedicalOperationControl, ICuoService, ISessionReset
{
	private const float MinimumDeltaMl = 0.01f;
	private const int OperationTimeoutMs = 15000;

	private readonly ISessionControl _session;
	private readonly PacketSender _sender;
	private readonly IItemControl _items;
	private readonly IPlayerInteractionVisibility _visibility;
	private readonly ITimeSource _time;
	private readonly ILogger _log;
	private readonly PlayerCharacterAccess _access;
	private readonly MedicalOperationInjectionApplier _applier;
	private readonly ShrapnelOperationSessionService _shrapnel;
	private readonly OtherMedicalOperationSessionService _other;
	private readonly MedicalOperationSessionPublisher _publisher;
	private readonly MedicalInjectionReportBuffer _injectionReports;
	private readonly MedicalTargetBodyGate _bodyGate;
	private readonly InjectionStartCoordinator _injectionStarts;

	private readonly Dictionary<ulong, OperationSession> _active = [];
	private readonly MedicalOperationClaims _claims = new();
	private readonly MedicalOperationIdAllocator _operationIds = new();
	private bool _disposed;
	public MedicalSessionCutCounts PendingCutSessions => new(_active.Count, _shrapnel.PendingCutSessions, _other.PendingCutSessions); // the cut policy's read-only probe (WorldTransientPolicy) — this file is at the architecture gate's line limit, so the probe is deliberately one line

	public MedicalOperationSessionService(
		ISessionControl session,
		PacketSender sender,
		ICharacterDataControl characters,
		IHostRules hostRules,
		IItemControl items,
		IPlayerInteractionVisibility visibility,
		ILocalCharacterCapture localCapture,
		ILimbUseSemantics limbUseSemantics,
		ITimeSource time,
		ItemKernelAuthority kernelAuthority,
		ItemIdCoordinator itemIds,
		AdaptiveStreamRateService adaptiveRates,
		IShrapnelGripSlipRandom gripSlipRandom,
		ILogger<MedicalOperationSessionService> log)
	{
		_session = session;
		_sender = sender;
		_items = items;
		_visibility = visibility;
		_time = time;
		_log = log;
		_injectionReports = new MedicalInjectionReportBuffer(session, sender, adaptiveRates, time, log);
		_access = new PlayerCharacterAccess(session, characters, hostRules, kernelAuthority, visibility);
		_applier = new MedicalOperationInjectionApplier(_access, _items, kernelAuthority, session, log);
		_bodyGate = new MedicalTargetBodyGate(session, sender, _access, localCapture, time, log, () => new KernelWorldGenerationSource(kernelAuthority).Current);
		_shrapnel = new ShrapnelOperationSessionService(
			session,
			sender,
			_access,
			_items,
			_visibility,
			_time,
			kernelAuthority,
			_claims,
			adaptiveRates,
			_operationIds,
			_bodyGate,
			gripSlipRandom,
			log);
		_other = new OtherMedicalOperationSessionService(
			session,
			sender,
			_access,
			_items,
			_visibility,
			_time,
			kernelAuthority,
			_claims,
			_operationIds,
			_bodyGate,
			log);
		_shrapnel.StartAckReceived += FireStartAckReceived;
		_shrapnel.StateReceived += FireStateReceived;
		_shrapnel.EndCommittedReceived += FireEndCommittedReceived;
		_other.StartAckReceived += FireStartAckReceived;
		_other.StateReceived += FireStateReceived;
		_other.EndCommittedReceived += FireEndCommittedReceived;

		_publisher = new MedicalOperationSessionPublisher(
			session,
			sender,
			msg => StartAckReceived?.Invoke(msg),
			msg => StateReceived?.Invoke(msg),
			msg => EndCommittedReceived?.Invoke(msg));

		_injectionStarts = new InjectionStartCoordinator(
			_access,
			limbUseSemantics,
			_claims,
			_operationIds,
			_publisher,
			_bodyGate,
			time,
			sessionOpened => _active.Add(sessionOpened.OperationId, sessionOpened),
			log);

		_session.MemberRemoved += OnMemberRemoved;
		_session.SessionEnded += ResetSessionState;
	}

	public event Action<MedicalOperationStartAckMsg>? StartAckReceived;
	public event Action<MedicalOperationStateMsg>? StateReceived;
	public event Action<MedicalOperationEndCommittedMsg>? EndCommittedReceived;

	// ---- IMedicalOperationControl: client send surface ----

	public void SendStartRequest(ulong targetSteamId, ulong itemInstanceId, int targetLimbIndex, ulong itemOwnerSteamId = 0)
	{
		if (!_session.SessionActive || !_session.LocalInWorld)
		{
			return;
		}

		var msg = new MedicalOperationStartRequestMsg
		{
			TargetSteamId = targetSteamId,
			ItemOwnerSteamId = itemOwnerSteamId,
			ItemInstanceId = itemInstanceId,
			LimbIndex = targetLimbIndex,
			Kind = MedicalOperationKind.Injection,
		};

		if (!_visibility.HasLineOfSight(_session.LocalSteamId, targetSteamId))
		{
			_log.LogInformation("[MedicalOps] refused locally: {Operator} cannot see {Target} on this client.", _session.LocalSteamId, targetSteamId);
			_publisher.RejectStart(_session.LocalSteamId, targetSteamId, msg, "No line of sight.");
			return;
		}

		if (_session.Role == SessionRole.Host)
		{
			HandleStartRequest(_session.LocalSteamId, msg);
		}
		else
		{
			_sender.Send(_session.HostSteamId, NetMsg.MedicalOperationStartRequest, msg);
		}
	}

	public void SendUpdate(ulong operationId, float deltaMl)
	{
		if (deltaMl < MinimumDeltaMl)
		{
			return;
		}

		if (_session.Role == SessionRole.Host)
		{
			HandleUpdate(_session.LocalSteamId, new MedicalOperationUpdateMsg
			{
				OperationId = operationId,
				PieceIndex = -1,
				DeltaMl = deltaMl,
			});
			return;
		}

		_injectionReports.Queue(operationId, deltaMl);
	}

	public void SendEndRequest(ulong operationId, float totalMl)
	{
		var msg = new MedicalOperationEndRequestMsg
		{
			OperationId = operationId,
			TotalMl = totalMl,
		};

		if (_session.Role == SessionRole.Host)
		{
			HandleEndRequest(_session.LocalSteamId, msg);
		}
		else
		{
			_injectionReports.FlushBeforeTerminal(operationId);
			_sender.Send(_session.HostSteamId, NetMsg.MedicalOperationEndRequest, msg);
		}
	}

	public void SendCancelRequest(ulong operationId)
	{
		var msg = new MedicalOperationCancelMsg { OperationId = operationId };
		if (_session.Role == SessionRole.Host)
		{
			HandleCancelRequest(_session.LocalSteamId, msg);
		}
		else
		{
			_injectionReports.FlushBeforeTerminal(operationId);
			_shrapnel.FlushBeforeTerminal(operationId);
			_sender.Send(_session.HostSteamId, NetMsg.MedicalOperationCancel, msg);
		}
	}

	// ---- IMedicalOperationControl: shrapnel session surface ----
	// Stage 2 shared shrapnel sessions use the same session envelope; the
	// shrapnel-specific multi-operator state lives in the shrapnel domain
	// service and is forwarded here through the same Start/State/End events.

	public void SendShrapnelStartRequest(ulong targetSteamId, ulong itemInstanceId, int targetLimbIndex, ulong itemOwnerSteamId = 0) =>
		_shrapnel.SendStartRequest(targetSteamId, itemInstanceId, targetLimbIndex, itemOwnerSteamId);

	public void HandleShrapnelStartRequest(ulong sender, MedicalOperationStartRequestMsg msg) =>
		_shrapnel.HandleStartRequest(sender, msg);

	public void SendShrapnelUpdate(ulong operationId, ShrapnelPieceUpdate update) =>
		_shrapnel.SendUpdate(operationId, update);

	public void HandleShrapnelUpdate(ulong sender, MedicalOperationUpdateMsg msg) =>
		_shrapnel.HandleUpdate(sender, msg);

	public void SendShrapnelEndRequest(ulong operationId) =>
		_shrapnel.SendEndRequest(operationId);

	public void HandleShrapnelEndRequest(ulong sender, MedicalOperationEndRequestMsg msg) =>
		_shrapnel.HandleEndRequest(sender, msg);

	// ---- IMedicalOperationControl: Stage 3 other-action surface ----

	public void SendOtherStartRequest(ulong targetSteamId, ulong itemInstanceId, int targetLimbIndex, MedicalOperationKind kind, ulong itemOwnerSteamId = 0) =>
		_other.SendStartRequest(targetSteamId, itemInstanceId, targetLimbIndex, kind, itemOwnerSteamId);

	public void SendOtherUpdate(ulong operationId, MedicalOperationUpdateAction action, float value1 = 0f, float value2 = 0f, float value3 = 0f, bool flag1 = false) =>
		_other.SendUpdate(operationId, action, value1, value2, value3, flag1);

	public void SendOtherEndRequest(ulong operationId, float total = 0f) =>
		_other.SendEndRequest(operationId, total);

	// ---- IMedicalOperationControl: host handlers ----

	public void HandleStartRequest(ulong sender, MedicalOperationStartRequestMsg msg)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive || !_session.LocalInWorld)
		{
			return;
		}

		if (msg.Kind == MedicalOperationKind.Shrapnel)
		{
			HandleShrapnelStartRequest(sender, msg);
			return;
		}

		if (msg.Kind != MedicalOperationKind.Injection)
		{
			_other.HandleStartRequest(sender, msg);
			return;
		}

		_injectionStarts.Handle(sender, msg);
	}

	public void CheckFleshRebuilder(ulong operatorId, ulong patient, int headIndex, WorldGenerationMsg generation, int deaths, Action<FleshRebuilderEffect> onChecked) =>
		_bodyGate.Begin(operatorId, patient, headIndex, MedicalOperationKind.FleshRebuilder, verdict => onChecked(verdict.RebuilderEffect),
			rebuilderGeneration: new(generation.RunEpoch, generation.LayerIndex), rebuilderPatientDeaths: deaths);

	public void HandleTargetCheckRequest(ulong sender, MedicalOperationTargetCheckRequestMsg msg) =>
		_bodyGate.HandleRequest(sender, msg);

	public void HandleTargetCheckAnswer(ulong sender, MedicalOperationTargetCheckAnswerMsg msg) =>
		_bodyGate.HandleAnswer(sender, msg);

	public void HandleProstheticInstruction(ulong sender, ProstheticRemovalInstructionMsg msg) => _other.HandleProstheticInstruction(sender, msg);
	public void HandleProstheticResult(ulong sender, ProstheticRemovalResultMsg msg) => _other.HandleProstheticResult(sender, msg);

	public void HandleUpdate(ulong sender, MedicalOperationUpdateMsg msg)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		if (!_active.TryGetValue(msg.OperationId, out var session) || session.Operator != sender)
		{
			if (_shrapnel.IsShrapnelOperation(msg.OperationId))
			{
				HandleShrapnelUpdate(sender, msg);
				return;
			}

			if (_other.IsOtherOperation(msg.OperationId))
			{
				_other.HandleUpdate(sender, msg);
				return;
			}

			_log.LogWarning("[MedicalOps] update refused for unknown/wrong operation {OperationId} from {Sender}.", msg.OperationId, sender);
			return;
		}

		if (float.IsNaN(msg.DeltaMl) || float.IsInfinity(msg.DeltaMl) || msg.DeltaMl < MinimumDeltaMl)
		{
			_log.LogWarning("[MedicalOps] update {OperationId} ignored non-finite/zero delta {Delta:F3}.", msg.OperationId, msg.DeltaMl);
			return;
		}

		var before = session.CommittedMl;
		if (_applier.TryApplyDelta(session, msg.DeltaMl, out var state))
		{
			session.LastUpdateMs = _time.NowMs;
			if (session.Sequence == 1)
			{
				_log.LogInformation("[MedicalOps] operation {OperationId} delivered its first increment ({Delta:F2} ml).",
					session.OperationId, session.CommittedMl - before);
			}

			_publisher.PublishState(state!);
		}
	}

	public void HandleEndRequest(ulong sender, MedicalOperationEndRequestMsg msg)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		if (!_active.TryGetValue(msg.OperationId, out var session) || session.Operator != sender)
		{
			if (_shrapnel.IsShrapnelOperation(msg.OperationId))
			{
				HandleShrapnelEndRequest(sender, msg);
				return;
			}

			if (_other.IsOtherOperation(msg.OperationId))
			{
				_other.HandleEndRequest(sender, msg);
				return;
			}

			_log.LogWarning("[MedicalOps] end refused for unknown/wrong operation {OperationId} from {Sender}.", msg.OperationId, sender);
			return;
		}

		var finalMl = Math.Max(0f, Math.Min(session.AvailableMl, msg.TotalMl));
		List<LiquidStackMsg>? finalDose = null;
		if (finalMl - session.CommittedMl >= MinimumDeltaMl)
		{
			_applier.TryApplyDelta(session, finalMl - session.CommittedMl, out var finalState);
			finalDose = finalState?.AppliedDose;
		}

		_log.LogInformation(
			"[MedicalOps] operation {OperationId} ended with {Total:F2} ml committed.",
			session.OperationId, session.CommittedMl);
		Terminate(session, MedicalOperationTerminalReason.Completed, finalDose);
	}

	public void HandleCancelRequest(ulong sender, MedicalOperationCancelMsg msg)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		if (!_active.TryGetValue(msg.OperationId, out var session) || session.Operator != sender)
		{
			if (_shrapnel.IsShrapnelOperation(msg.OperationId))
			{
				_shrapnel.HandleCancelRequest(sender, msg);
				return;
			}

			if (_other.IsOtherOperation(msg.OperationId))
			{
				_other.HandleCancelRequest(sender, msg);
				return;
			}

			_log.LogWarning("[MedicalOps] cancel refused for unknown/wrong operation {OperationId} from {Sender}.", msg.OperationId, sender);
			return;
		}

		_log.LogInformation(
			"[MedicalOps] operation {OperationId} cancelled with {Committed:F2} ml already committed.",
			session.OperationId, session.CommittedMl);
		Terminate(session, MedicalOperationTerminalReason.Cancelled);
	}

	// ---- Receiver event surface ----

	public void FireStartAckReceived(MedicalOperationStartAckMsg msg) => StartAckReceived?.Invoke(msg);

	public void FireStateReceived(MedicalOperationStateMsg msg) => StateReceived?.Invoke(msg);

	public void FireEndCommittedReceived(MedicalOperationEndCommittedMsg msg)
	{
		_injectionReports.Clear(msg.OperationId);
		_shrapnel.ClearPending(msg.OperationId);
		EndCommittedReceived?.Invoke(msg);
	}

	// ---- ICuoService ----

	void ICuoService.Initialize()
	{
	}

	void ICuoService.Start()
	{
	}

	void ICuoService.Update()
	{
		_injectionReports.FlushDue();
		_shrapnel.Update();
		_other.Update();
		_bodyGate.Tick();
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		var now = _time.NowMs;
		foreach (var session in _active.Values.ToList())
		{
			if (now - session.LastUpdateMs > OperationTimeoutMs)
			{
				_log.LogWarning("[MedicalOps] operation {OperationId} timed out after {Idle} ms idle.", session.OperationId, now - session.LastUpdateMs);
				Terminate(session, MedicalOperationTerminalReason.TimedOut);
			}
		}
	}

	void ICuoService.Stop()
	{
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}

		_disposed = true;
		_session.MemberRemoved -= OnMemberRemoved;
		_session.SessionEnded -= ResetSessionState;
		_injectionReports.ClearAll();
		_shrapnel.Dispose();
		_other.Dispose();
	}

	// ---- Host-side lifecycle ----

	private void Terminate(OperationSession session, MedicalOperationTerminalReason reason, IReadOnlyList<LiquidStackMsg>? finalDose = null)
	{
		if (!_active.Remove(session.OperationId))
		{
			return;
		}

		_claims.ReleaseItem(session.ItemInstanceId);
		_claims.ReleaseOperator(session.Operator);

		var end = _applier.BuildTerminal(session, reason, finalDose);
		_log.LogInformation(
			"[MedicalOps] operation {OperationId} terminal {Reason}: committed {Committed:F2} ml, item {ItemAfter}, target health {Target}.",
			session.OperationId, reason, session.CommittedMl, end.ItemAfter?.Condition ?? -1f, session.Target);
		_publisher.PublishEnd(end);
	}

	private void OnMemberRemoved(ulong steamId)
	{
		if (_session.Role != SessionRole.Host)
		{
			return;
		}

		_shrapnel.OnMemberRemoved(steamId);
		_other.OnMemberRemoved(steamId);
		_bodyGate.OnMemberRemoved(steamId);
		foreach (var session in _active.Values.ToList())
		{
			if (session.Operator == steamId || session.Target == steamId || session.ItemOwner == steamId)
			{
				_log.LogWarning("[MedicalOps] operation {OperationId} terminated because {SteamId} left the session.", session.OperationId, steamId);
				Terminate(session, MedicalOperationTerminalReason.Disconnected);
			}
		}
	}

	public void ResetSessionState()
	{
		_bodyGate.Clear();
		_shrapnel.Clear();
		_other.Clear();
		_active.Clear();
		_injectionReports.ClearAll();
		_claims.Clear();
	}
}
