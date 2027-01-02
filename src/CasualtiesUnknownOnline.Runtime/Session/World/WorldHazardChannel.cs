using System;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>Host observations for hazards whose contacts are judged against each local body.</summary>
public sealed class WorldHazardChannel
{
	private readonly ISessionControl _session;
	private readonly PacketSender _sender;
	private readonly KernelWorldGenerationSource _generations;

	internal WorldHazardChannel(ISessionControl session, PacketSender sender, KernelWorldGenerationSource generations)
	{
		_session = session;
		_sender = sender;
		_generations = generations;
	}

	public event Action<EntityPosition, FanMotionMsg>? FanMotionReceived;

	public void SendFanMotion(FanMotionMsg message)
	{
		if (_session is { Role: SessionRole.Host, SessionActive: true } && _generations.Stamp() is { } stamp)
		{
			message.Generation = stamp;
			_sender.SendToAll(_session.InWorldRemoteSteamIds(), NetMsg.FanMotion, message, reliable: false);
		}
	}

	public void FireFanMotionReceived(FanMotionMsg message)
	{
		if (_session is not { Role: SessionRole.Guest, LocalInWorld: true }
			|| WorldReportGeneration.Relate(_generations.Current, message.Generation) != WorldGenerationRelation.Current
			|| message.Target is not { PrefabId: "fan" } wire || message.Sequence == 0
			|| !float.IsFinite(message.Position.X) || !float.IsFinite(message.Position.Y)
			|| !float.IsFinite(message.Velocity.X) || !float.IsFinite(message.Velocity.Y)
			|| !float.IsFinite(message.Angle) || !float.IsFinite(message.AngularVelocity)
			|| !(message.Speed >= 0f && message.Speed <= 5f) || !(message.Phase >= 0f && message.Phase < 1f))
		{
			return;
		}

		var target = KernelDomainWireMapper.FromWireEntityPosition(wire);
		if (target.IsBuildingAddress())
		{
			FanMotionReceived?.Invoke(target, message);
		}
	}

	public event Action<CeilingTurretShotMsg>? CeilingTurretShotReceived;

	public void SendCeilingTurretShot(CeilingTurretShotMsg msg)
	{
		if (_session is { Role: SessionRole.Host, SessionActive: true } && _generations.Stamp() is { } stamp)
		{
			msg.Generation = stamp;
			_session.Broadcast(NetMsg.CeilingTurretShot, msg);
		}
	}

	public void FireCeilingTurretShotReceived(CeilingTurretShotMsg msg)
	{
		if (_session is { Role: SessionRole.Guest, LocalInWorld: true }
			&& WorldReportGeneration.Relate(_generations.Current, msg.Generation) == WorldGenerationRelation.Current)
		{
			CeilingTurretShotReceived?.Invoke(msg);
		}
	}
}
