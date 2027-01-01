using System;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Time;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>Decisions made on a live layer. Generation inputs remain immutable until descent.</summary>
public sealed class RunDecisionService
{
	private readonly ISessionControl _session;
	private readonly ItemKernelAuthority _kernel;
	private readonly IKernelProtocolControl _protocol;
	private readonly ITimeSource _time;
	private readonly KernelWorldGenerationSource _generation;

	internal RunDecisionService(ISessionControl session, ItemKernelAuthority kernel, IKernelProtocolControl protocol, ITimeSource time)
	{
		_session = session;
		_kernel = kernel;
		_protocol = protocol;
		_time = time;
		_generation = new(kernel);
	}

	internal WorldReportGeneration? Generation => _generation.Current;
	internal RunState? Run => _kernel.QueryRun();
	internal bool SessionActive => _session.SessionActive;
	internal LayerModifierDecision BeginGeneration() => new(this, _session.Role == SessionRole.Guest, _time);

	internal LayerModifierDraw? CommitDraw(WorldReportGeneration generation, LayerModifierDraw draw)
	{
		if (generation != Generation || _session.Role == SessionRole.Guest)
		{
			return null;
		}
		var actor = _session.LocalSteamId;
		var command = new DecideLayerModifierCommand(_kernel.NextOperationId(), new ActorId(actor), _kernel.CurrentRunEpoch, generation.LayerIndex, draw);
		return _kernel.TryExecuteHostCommand(command, actor, "layer modifier", out _, out _) ? draw : null;
	}

	internal bool ChangeModifier(WorldReportGeneration generation, LayerModifierChange change)
	{
		if (generation != Generation || _session.Role != SessionRole.Host)
		{
			return false;
		}
		var actor = _session.LocalSteamId;
		var command = new ChangeLayerModifierCommand(_kernel.NextOperationId(), new ActorId(actor), _kernel.CurrentRunEpoch,
			generation.LayerIndex, change);
		return _kernel.TryExecuteHostCommand(command, actor, "change layer modifier", out _, out _);
	}

	internal void RequestMissingDecision()
	{
		var next = _kernel.CurrentGlobalRevision + 1;
		_protocol.SendCommand(new WireCommand { Kind = WireCommandKind.RangeRequest, RangeStart = next, RangeEnd = next }, WirePayloadType.RangeRequestCommand);
	}

	internal event Action<WireCommandKind, ulong, RejectionReason>? CommandRejected
	{
		add => _protocol.CommandRejected += value;
		remove => _protocol.CommandRejected -= value;
	}

	internal bool ActivateMercenary(WorldReportGeneration generation, ulong scanner)
	{
		if (Generation != generation || Run?.MercenaryActive != false || (_session.Role != SessionRole.None && scanner == 0))
		{
			return false;
		}
		if (_session.Role == SessionRole.Guest)
		{
			_protocol.SendCommand(new WireCommand
			{
				Kind = WireCommandKind.ActivateMercenaryRun,
				LayerIndex = generation.LayerIndex,
				Identity = new WireItemIdentity { InstanceId = scanner },
			}, WirePayloadType.ActivateMercenaryRunCommand);
			return true;
		}

		var actor = _session.LocalSteamId;
		var authority = _session.Role == SessionRole.None ? AuthorityKind.HostOnly : AuthorityKind.TriggerObservedHostCommitted;
		var command = new ActivateMercenaryRunCommand(_kernel.NextOperationId(), new ActorId(actor), _kernel.CurrentRunEpoch,
			authority, generation.LayerIndex, scanner);
		return _kernel.TryExecuteHostCommand(command, actor, "mercenary scanner", out _, out _);
	}
}
