using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.NetworkTraffic;

namespace CasualtiesUnknownOnline.Runtime.Session;

/// <summary>
/// The send side of the data plane: one Send primitive over the transport.
/// Everything that sends (session fan-out, entity stream, character reports,
/// packet handlers) depends on this tiny object instead of the transport —
/// and instead of the session (receive/send are independent mechanisms,
/// user architecture rule).
/// </summary>
public sealed class PacketSender(INetworkTransport transport, NetworkTrafficMonitor traffic) : IKernelFrameSender
{
	private readonly INetworkTransport _transport = transport;
	private readonly NetworkTrafficMonitor _traffic = traffic;

	/// <summary>
	/// Send a message. Reliable by default — only the 20 Hz state stream
	/// (PlayerState/PlayerStateReport) goes unreliable, where overwrite
	/// semantics + snapshot sequence make drops harmless and avoid head-of-line
	/// blocking of the newest snapshot behind retransmissions.
	/// </summary>
	public void Send(ulong steamId, NetMsg msg, object? payload = null, bool reliable = true)
		=> TrySend(steamId, msg, payload, reliable);

	/// <summary>
	/// Send like <see cref="Send"/>, but report the transport's verdict
	/// (false = the frame never reached the network — peer gone, link down,
	/// Steam P2P session failed). The host's peer warm-up pump uses this to
	/// back off instead of hammering an unreachable peer every interval.
	/// </summary>
	public bool TrySend(ulong steamId, NetMsg msg, object? payload = null, bool reliable = true)
	{
		if (!CanDeliver(steamId))
		{
			return false;
		}

		EnsureRegistered(msg);
		var frame = NetPacket.Encode(msg, payload);
		var success = _transport.SendTo(steamId, frame, reliable);
		_traffic.RecordSend(steamId, msg, frame.Length, success, ClassifyPayloadType(payload));
		return success;
	}

	/// <summary>
	/// Encode ONCE and send the same frame to every peer (the fan-out path —
	/// the 10 Hz item stream and the 20 Hz state stream used to pay N
	/// serializations for N recipients; the encode cost is linear in the
	/// payload, so a 100-item move batch with three guests serialized three
	/// times). The shared byte[] is safe to reuse: SteamTransport.SendTo copies
	/// it synchronously (fixed + SendMessageToUser call).
	/// </summary>
	public (int Accepted, int Failed) SendToAll(IEnumerable<ulong> steamIds, NetMsg msg, object? payload, bool reliable = true, ulong? excludeSteamId = null)
	{
		EnsureRegistered(msg);
		byte[]? frame = null;
		WirePayloadType? payloadType = null;
		var attempted = 0;
		var failed = 0;
		foreach (var steamId in steamIds)
		{
			if (steamId != excludeSteamId && CanDeliver(steamId))
			{
				if (frame is null)
				{
					frame = NetPacket.Encode(msg, payload);
					payloadType = ClassifyPayloadType(payload);
				}

				var success = _transport.SendTo(steamId, frame, reliable);
				_traffic.RecordSend(steamId, msg, frame.Length, success, payloadType);
				attempted++;
				if (!success)
				{
					failed++;
				}
			}
		}

		return (attempted - failed, failed);
	}

	// A roster entry survives a closed direct link during the removal grace.
	// A Steam lobby sample says nothing about a link. The router permits Steam sends.
	internal bool CanDeliver(ulong peer) =>
		peer != 0 && (_transport is not IPeerDisconnectSource links || links.IsConnected(peer));

	private static WirePayloadType? ClassifyPayloadType(object? payload) =>
		payload switch
		{
			ProtocolFrame frame => ProtocolFrameTrafficClassifier.TryGetPayloadType(frame),
			MedicalOperationUpdateMsg update => ClassifyMedicalUpdate(update),
			FluidRegionMsg region => ClassifyFluidRegion(region),
			_ => null,
		};

	private static WirePayloadType? ClassifyMedicalUpdate(MedicalOperationUpdateMsg update)
	{
		if (update.Action != 0)
		{
			return WirePayloadType.MedicalOperationOtherUpdate;
		}

		if (update.PieceIndex >= 0)
		{
			// Ordinary shrapnel positions are the loss-tolerant stream; semantic
			// ownership transitions stay outside that adaptive estimate.
			return update.OwnershipChange || update.BreakGrasp || update.Released
				? WirePayloadType.MedicalOperationOtherUpdate
				: WirePayloadType.MedicalShrapnelPositionUpdate;
		}

		return update.DeltaMl > 0 ? WirePayloadType.MedicalInjectionUpdate : null;
	}

	private static WirePayloadType? ClassifyFluidRegion(FluidRegionMsg region) =>
		region.FullViewport
			? WirePayloadType.FluidRegionFull
			: WirePayloadType.FluidRegionDiff;

	private static void EnsureRegistered(NetMsg msg)
	{
		if (!NetMessageRegistry.TryGet(msg, out _))
		{
			throw new InvalidOperationException($"Cannot send unregistered message {msg}.");
		}
	}

	/// <summary>The Application layer's frame port: every kernel frame rides the same envelope message.</summary>
	void IKernelFrameSender.Send(ulong targetSteamId, ProtocolFrame frame, bool reliable) =>
		Send(targetSteamId, NetMsg.KernelEnvelope, frame, reliable);

	bool IKernelFrameSender.TrySend(ulong targetSteamId, ProtocolFrame frame, bool reliable) =>
		TrySend(targetSteamId, NetMsg.KernelEnvelope, frame, reliable);

	void IKernelFrameSender.SendToAll(IEnumerable<ulong> targetSteamIds, ProtocolFrame frame, bool reliable) =>
		SendToAll(targetSteamIds, NetMsg.KernelEnvelope, frame, reliable);
}
