using System;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// The world-time control surface packet handlers operate on — implemented by
/// WorldTimeChannel. Separate from IWorldControl so the already-large world
/// service stays untouched and the time domain stays independently testable.
/// </summary>
public interface IWorldTimeControl
{
	/// <summary>Guest only: report an already-applied speed and whether it came from manual input or a scripted reset.</summary>
	void SendRequest(WorldTimeSpeed speed, WorldTimeRequestKind kind = WorldTimeRequestKind.Manual);

	/// <summary>Host only: broadcast the authoritative speed to every synced member — a change, the world-entry fan-out, the 5 s resend, and the answer to a request (an unchanged answer settles the initiator's pending local initiation).</summary>
	void Broadcast(WorldTimeSpeed speed);

	/// <summary>Host: a guest's world-time request and its origin arrived.</summary>
	void FireRequestReceived(ulong sender, WorldTimeSpeed speed, WorldTimeRequestKind kind);

	/// <summary>Guest: the host's authoritative world-time speed arrived.</summary>
	void FireTimeReceived(WorldTimeSpeed speed);

	event Action<ulong, WorldTimeSpeed, WorldTimeRequestKind>? RequestReceived;

	event Action<WorldTimeSpeed>? TimeReceived;
}
