using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Steam;
using CasualtiesUnknownOnline.Runtime.Time;

namespace CasualtiesUnknownOnline.Runtime.Session.Voice;

/// <summary>Ephemeral speech across the lobby and world. No recording, local echo or catch-up transfer.</summary>
public sealed class VoiceChannel : ISessionReset, IDisposable
{
	internal const int MaxBytes = 160;
	private readonly ISessionControl _session;
	private readonly PacketSender _packets;
	private readonly ITimeSource _clock;
	private readonly Dictionary<ulong, VoiceWindow> _windows = [];
	private readonly Dictionary<ulong, float> _levels = [];
	private readonly Dictionary<ulong, VoiceMemberMsg> _members = [];
	private ulong _nextStream;
	private ulong _localStream;
	private uint _number;

	public VoiceChannel(ISessionControl session, PacketSender packets, ITimeSource clock)
	{
		_session = session;
		_packets = packets;
		_clock = clock;
		session.MemberRemoved += Remove;
		session.SessionEnded += ResetSessionState;
	}

	internal event Action<VoiceFrameMsg>? Received;
	internal event Action<ulong>? Silenced;

	internal IReadOnlyDictionary<ulong, VoiceMemberMsg> Members => _members;

	// Entity presence only describes people who entered the same world. The room exists before that.
	internal void Confirm(MemberPresenceTable.MemberPresence member)
	{
		if (member.VoiceLink == 0 || (_members.TryGetValue(member.SteamId, out var previous)
			&& previous.Link == member.VoiceLink))
		{
			return;
		}
		_windows.Remove(member.SteamId);
		Silenced?.Invoke(member.SteamId);
		var next = new VoiceMemberMsg
		{
			Link = member.VoiceLink,
			Member = member.SteamId,
			Name = member.DisplayName,
			FirstStream = ++_nextStream,
		};
		_members[member.SteamId] = next;
		foreach (var other in _members.Values)
		{
			if (other.Member != next.Member)
			{
				Introduce(other, next);
				Introduce(next, other);
			}
		}
	}

	private void Introduce(VoiceMemberMsg listener, VoiceMemberMsg other) =>
		_packets.Send(listener.Member, NetMsg.VoiceMember, new VoiceMemberMsg
		{
			Member = other.Member,
			Name = other.Name,
			Link = listener.Link,
			FirstStream = other.FirstStream,
		});

	internal void Announce(ulong sender, VoiceMemberMsg msg)
	{
		if (!_session.SessionActive || _session.Role != SessionRole.Guest || sender != _session.HostSteamId
			|| !_session.TryGetMember(sender, out var host) || !host.Handshaken || host.VoiceLink != msg.Link
			|| msg.Link == 0 || msg.Member == 0 || msg.Member == sender || msg.Member == _session.LocalSteamId)
		{
			return;
		}
		if (msg.FirstStream == 0)
		{
			_members.Remove(msg.Member);
		}
		else if (IpDisplayNamePolicy.TryValidate(msg.Name, out _) &&
			(!_members.TryGetValue(msg.Member, out var old) ? _members.Count < 64 : msg.FirstStream > old.FirstStream))
		{
			_members[msg.Member] = msg;
		}
		else
		{
			return;
		}
		_windows.Remove(msg.Member);
		Silenced?.Invoke(msg.Member);
	}

	internal float Level(ulong speaker) => _levels.TryGetValue(speaker, out var value) ? value : 1f;

	internal void SetLevel(ulong speaker, float level)
	{
		if (!_session.SessionActive || !float.IsFinite(level))
		{
			return;
		}
		_levels[speaker] = Math.Clamp(level, 0f, 1f);
		if (level <= 0)
		{
			Silenced?.Invoke(speaker);
		}
	}

	internal void Begin()
	{
		_localStream = ++_nextStream;
		_number = 0;
	}

	internal void Send(byte[] audio)
	{
		if (!_session.SessionActive || _localStream == 0 || audio.Length is 0 or > MaxBytes)
		{
			return;
		}
		var packet = new VoiceFrameMsg
		{
			Speaker = _session.LocalSteamId,
			Stream = _localStream,
			Number = _number++,
			Audio = audio,
		};
		if (_session.Role == SessionRole.Host)
		{
			Relay(packet);
		}
		else if (_session.Role == SessionRole.Guest && _session.TryGetMember(_session.HostSteamId, out var host))
		{
			Deliver(host, packet);
		}
	}

	private void Relay(VoiceFrameMsg frame)
	{
		foreach (var member in _session.Members)
		{
			if (member.SteamId != frame.Speaker && member.SteamId != _session.LocalSteamId)
			{
				Deliver(member, frame);
			}
		}
	}

	private void Deliver(MemberPresenceTable.MemberPresence member, VoiceFrameMsg frame)
	{
		if (member.Handshaken && member.VoiceLink != 0)
		{
			frame.Link = member.VoiceLink;
			_packets.TrySend(member.SteamId, NetMsg.VoiceFrame, frame, reliable: false);
		}
	}

	internal void Receive(ulong sender, VoiceFrameMsg frame)
	{
		var speaker = frame.Speaker;
		var host = _session.Role == SessionRole.Host;
		if (!_session.SessionActive || speaker == 0 || speaker == _session.LocalSteamId
			|| frame.Audio is not { Length: > 0 and <= MaxBytes } || frame.Stream == 0
			|| !_session.TryGetMember(sender, out var peer) || !peer.Handshaken
			|| frame.Link == 0 || frame.Link != peer.VoiceLink
			|| (host ? sender != speaker : _session.Role != SessionRole.Guest || sender != _session.HostSteamId))
		{
			return;
		}

		if (host)
		{
			if (!_members.TryGetValue(sender, out var member) || member.Link != peer.VoiceLink)
			{
				return;
			}
		}
		else if (speaker != sender && (!_members.TryGetValue(speaker, out var author) || frame.Stream < author.FirstStream))
		{
			return;
		}
		if (!_windows.TryGetValue(speaker, out var window) || window.Link != frame.Link)
		{
			_windows[speaker] = window = new VoiceWindow(frame.Link);
		}
		if (!window.Accept(frame.Stream, frame.Number, _clock.NowMs, out var first))
		{
			return;
		}
		if (host)
		{
			if (first)
			{
				window.Outgoing = ++_nextStream;
			}
			frame.Stream = window.Outgoing;
			Relay(frame);
		}
		if (Level(speaker) > 0)
		{
			Received?.Invoke(frame);
		}
	}

	private void Remove(ulong id)
	{
		if (_session.Role == SessionRole.Host && _members.Remove(id))
		{
			var gone = new VoiceMemberMsg { Member = id };
			foreach (var listener in _members.Values)
			{
				Introduce(listener, gone);
			}
		}
		_windows.Remove(id);
		Silenced?.Invoke(id);
	}

	public void ResetSessionState()
	{
		_localStream = 0;
		_windows.Clear();
		_members.Clear();
		_levels.Clear();
	}

	public void Dispose()
	{
		_session.MemberRemoved -= Remove;
		_session.SessionEnded -= ResetSessionState;
		ResetSessionState();
	}
}
