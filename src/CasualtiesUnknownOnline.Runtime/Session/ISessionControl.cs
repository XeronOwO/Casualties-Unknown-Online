using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;

namespace CasualtiesUnknownOnline.Runtime.Session;

/// <summary>
/// The session control surface packet handlers, the entity/data domains and
/// the receiver operate on — implemented by SessionService. Depends on this
/// narrow interface instead of the concrete service: the interface is resolved
/// lazily by the container after the session itself is built, which keeps the
/// constructor graph acyclic (abstract extraction, user rule).
/// </summary>
public interface ISessionControl
{
	SessionRole Role { get; }

	bool SessionActive { get; set; }

	ulong HostSteamId { get; }

	ulong LocalSteamId { get; }

	string LocalDisplayName { get; }

	bool LocalInWorld { get; }

	SceneStateType LocalSceneState { get; }

	/// <summary>Remote member's in-world state (the Game Adapter's clone presence).</summary>
	bool IsRemoteInWorld(ulong steamId);

	/// <summary>
	/// The handshaken remote members currently in the world — the target set of
	/// every host-side world-state broadcast (the item keyframe, the item position
	/// stream). A member that left the world has no world scene: sending it world
	/// rows materialized the whole item table into the menu scene, where every
	/// Item.Update threw NullReferenceException (batch 20261002-h). Read from the
	/// presence table this session owns; the local id is filtered so the rule holds
	/// on both roles.
	/// </summary>
	IEnumerable<ulong> InWorldRemoteSteamIds();

	/// <summary>The spawn position a member reported when entering the world — the host's clone anchor.</summary>
	NetVector2 GetRemoteSpawnPos(ulong steamId);

	/// <summary>Either side: report the local scene state (menu / in world).</summary>
	void ReportSceneState(SceneStateType state, string sceneName, NetVector2? localPosition = null);

	/// <summary>Raised when this side MAKES a local scene report, before the message leaves the
	/// client. A consumer that must not miss the edge — the readiness window — has to be armed
	/// before a response to that very report can be delivered back (an in-process or loopback
	/// peer answers inside the send call).</summary>
	event Action<SceneStateType>? LocalSceneReported;

	/// <summary>The local lobby owner is known, before any peer can request the first checkpoint.</summary>
	event Action? HostOpened;

	/// <summary>Guest: re-send the last absolute scene report — the readiness window's
	/// re-assert (the same state, never a delta), so a report the lazy P2P session
	/// swallowed still reaches the host. Returns whether the report actually left the
	/// client (false = nothing reported yet, or the session is not active), so the caller
	/// never spends a re-report budget on a message that never went out.</summary>
	bool ResendSceneState();

	float LastRttMs { get; }

	IEnumerable<MemberPresenceTable.MemberPresence> Members { get; }

	bool TryGetMember(ulong steamId, out MemberPresenceTable.MemberPresence member);

	MemberPresenceTable.MemberPresence GetOrCreateMember(ulong steamId);

	bool IsLobbyMember(ulong steamId);

	void Broadcast(NetMsg msg, object payload);

	void BroadcastExcept(ulong excludeSteamId, NetMsg msg, object payload);

	/// <summary>Host only: send one frame to one member. Used where a member's own client must
	/// receive the host's answer (a refused report's correction), never as a broadcast.</summary>
	void SendTo(ulong peerSteamId, NetMsg msg, object payload);

	void RemoveGuestMember(ulong steamId);

	/// <summary>Host only: kick a guest from the session. The target receives the
	/// dedicated <see cref="Protocol.Messages.KickedMsg"/> before removal.</summary>
	bool KickMember(ulong steamId, string reason);

	void EndSession();

	void RecordPong(ulong sender, long ticks);

	void FireSessionActivated();

	/// <summary>Raised when a remote member's in-world state flips to entered — the Game Adapter re-fans-out its world-entry state (geyser types, keypad codes) on entry.</summary>
	event Action<ulong, bool>? RemoteSceneChanged;

	void FireRemoteSceneChanged(ulong steamId, bool inWorld);

	/// <summary>
	/// Host only: raised when a member that is ALREADY in the world re-asserted its scene
	/// report while its entry window was still open — the entry state it may have missed is
	/// re-sent on this signal. The Game Adapter re-fans-out the entry tables it owns (geyser
	/// types, keypad codes) here, exactly as it does on the entry edge; the runtime's absolute
	/// in-world tables are re-sent at the same decision point by
	/// <see cref="World.WorldEntryFanout.SendInSessionRepair"/>. A repeat only happens while the
	/// member's readiness window is open (the marker OR the gate release is missing), so a window
	/// closed by BOTH control facts never fires it — while a window a still-armed start gate holds
	/// open does, bounded by the member's
	/// <see cref="MemberPresenceTable.MemberPresence.EntryRepair"/>.
	/// </summary>
	event Action<ulong>? EntryRepairRequested;

	void FireEntryRepairRequested(ulong steamId);

	/// <summary>Raise the MemberAdded event (the handshake handlers fire it when a member's handshake completes).</summary>
	void FireMemberAdded(ulong steamId);

	/// <summary>Raised when a member is removed from the presence table (the entity domain cleans up on this).</summary>
	event Action<ulong>? MemberRemoved;

	/// <summary>Raised when a member's handshake completes (reconnects included — the item domain grants the id watermark on this).</summary>
	event Action<ulong>? MemberAdded;

	/// <summary>Raised when the session ends (the entity domain tears down on this).</summary>
	event Action? SessionEnded;

	/// <summary>Raised when the handshake completes and scene exchange can start.</summary>
	event Action? SessionActivated;
}
