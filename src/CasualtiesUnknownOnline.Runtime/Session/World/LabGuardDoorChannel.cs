using System;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

internal sealed class LabGuardDoorChannel(ISessionControl session, PacketSender sender, KernelWorldGenerationSource generations)
{
	internal event Action<ulong, LabGuardDoorMsg>? Received;

	internal void Send(LabGuardDoorMsg message, ulong requester)
	{
		if (!session.SessionActive || !session.LocalInWorld || generations.Stamp() is not { } generation)
		{
			return;
		}

		message.Generation = generation;
		if (session.Role == SessionRole.Guest)
		{
			sender.Send(session.HostSteamId, NetMsg.LabGuardDoor, message);
		}
		else if (session.Role == SessionRole.Host && requester == 0)
		{
			session.Broadcast(NetMsg.LabGuardDoor, message);
		}
		else if (session.Role == SessionRole.Host)
		{
			sender.Send(requester, NetMsg.LabGuardDoor, message);
		}
	}

	internal void Receive(ulong peer, LabGuardDoorMsg message)
	{
		if (!session.SessionActive || !session.LocalInWorld || message.Revision < 0
			|| WorldReportGeneration.Relate(generations.Current, message.Generation) != WorldGenerationRelation.Current)
		{
			return;
		}

		var allowed = session.Role switch
		{
			SessionRole.Host => session.TryGetMember(peer, out var member) && member.Handshaken && member.InWorld,
			SessionRole.Guest => peer == session.HostSteamId,
			_ => false,
		};
		if (allowed)
		{
			Received?.Invoke(peer, message);
		}
	}
}
