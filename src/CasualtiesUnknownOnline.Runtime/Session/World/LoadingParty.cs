using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// A player can be in the picture before their body appears. A descent takes its passengers
/// from the departing world and keeps them through the temporary menu report on the way down.
/// These rows only drive the loading artwork. They never let anyone through the start gate.
/// </summary>
internal sealed class LoadingParty(ISessionControl session, PacketSender sender)
{
	private readonly HashSet<ulong> _returning = [];
	private readonly HashSet<ulong> _viewers = [];
	private bool _starting;

	internal IReadOnlyList<ulong> Participants { get; private set; } = [];

	internal void Bind()
	{
		session.MemberAdded += OnHandshake;
		session.MemberRemoved += Remove;
		session.RemoteSceneChanged += SceneChanged;
	}

	internal void Unbind()
	{
		session.MemberAdded -= OnHandshake;
		session.MemberRemoved -= Remove;
		session.RemoteSceneChanged -= SceneChanged;
	}

	internal void BeginRun(bool pending)
	{
		if (pending && session.Role == SessionRole.Host)
		{
			Reset();
			Refresh();
		}
		_starting = pending;
	}

	// A handshake can carry its own world instruction. Count the peer only once
	// the acknowledgement has made the round trip and the guest can receive the roster.
	private void OnHandshake(ulong id)
	{
		if (session.Role == SessionRole.Host && session.SessionActive && (_starting || session.LocalInWorld))
		{
			Invited(id, retry: false);
		}
	}

	internal void Reset()
	{
		_starting = false;
		_returning.Clear();
		_viewers.Clear();
		Participants = [];
	}

	// The invitation must succeed first. A disconnected player receives no additional sends.
	internal void Invited(ulong target, bool retry)
	{
		_returning.Add(target);
		var joined = _viewers.Add(target);
		Refresh(joined || !retry ? target : 0);
	}

	private void Refresh(ulong target = 0)
	{
		var invited = session.Members.Where(m => m.Handshaken && (m.InWorld || m.AwaitingWorldEntry || _returning.Contains(m.SteamId)));
		Publish(invited.Select(m => m.SteamId), target);
	}

	internal void Descend(IReadOnlyList<ulong> members)
	{
		if (session.Role == SessionRole.Host && session.SessionActive)
		{
			_returning.Clear();
			_viewers.Clear();
			_viewers.UnionWith(members);
			Publish(members);
		}
	}

	private void SceneChanged(ulong id, bool inWorld)
	{
		if (session.Role != SessionRole.Host || Participants.Count == 0)
		{
			return;
		}

		if (inWorld)
		{
			_returning.Remove(id);
			_viewers.Add(id);
		}
		else if (session.TryGetMember(id, out var member) && !member.AwaitingWorldEntry)
		{
			Remove(id);
		}
	}

	private void Remove(ulong id)
	{
		_returning.Remove(id);
		_viewers.Remove(id);
		if (session.Role == SessionRole.Host && session.SessionActive && Participants.Contains(id))
		{
			Publish(Participants.Where(peer => peer != id));
		}
	}

	private void Publish(IEnumerable<ulong> members, ulong refresh = 0)
	{
		var others = members.Where(id => id != 0 && id != session.LocalSteamId).Distinct().OrderBy(id => id).ToArray();
		ulong[] roster = [session.LocalSteamId, .. others];
		if (!Participants.SequenceEqual(roster))
		{
			Participants = roster;
			sender.SendToAll(others.Where(_viewers.Contains), NetMsg.LoadingParty, new LoadingPartyMsg { Participants = [.. roster] });
		}
		else if (refresh != 0 && others.Contains(refresh))
		{
			sender.Send(refresh, NetMsg.LoadingParty, new LoadingPartyMsg { Participants = [.. roster] });
		}
	}

	internal void Receive(IReadOnlyList<ulong> participants)
	{
		if (session.Role == SessionRole.Guest && session.SessionActive
			&& participants.Contains(session.LocalSteamId) && participants.Contains(session.HostSteamId))
		{
			Participants = participants.Where(id => id != 0).Distinct().ToArray();
		}
	}
}
