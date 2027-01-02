using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>Only the host's final menu snapshot can turn a character choice into a fresh run.</summary>
public sealed class PartyReadiness
{
	private readonly ISessionControl _session;
	private readonly PacketSender _sender;
	private readonly Dictionary<ulong, PartyChoiceMsg> _seats = [];
	private uint _nextMenu;
	private uint _menu;
	private int? _reported;

	internal PartyReadiness(ISessionControl session, PacketSender sender)
	{
		_session = session;
		_sender = sender;
	}

	public int Revision { get; private set; }
	public bool Waiting { get; private set; }
	public bool Committed { get; private set; }
	public bool Open => _menu != 0 && !Committed;
	public int Total => _seats.Count;
	public int Confirmed => _seats.Values.Count(row => row.Character != 0);
	public bool CanStart => Waiting && Confirmed == Total;
	public IEnumerable<PartyChoiceMsg> Members => _seats.Values;

	public int Character(ulong id) => _seats.TryGetValue(id, out var row)
		? CharacterIndex.FromWire(row.Character) : CharacterIndex.Unknown;

	internal void Bind()
	{
		_session.MemberAdded += Joined;
		_session.MemberRemoved += Left;
	}

	internal void Unbind()
	{
		_session.MemberAdded -= Joined;
		_session.MemberRemoved -= Left;
	}

	internal void Reset()
	{
		_menu = 0;
		_seats.Clear();
		Waiting = false;
		Committed = false;
		_reported = null;
		Revision++;
	}

	internal void OpenHostMenu()
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive || Open)
		{
			return;
		}

		Reset();
		_menu = ++_nextMenu;
		var host = _session.LocalSteamId;
		_seats.Add(host, new PartyChoiceMsg { Player = host, Name = _session.LocalDisplayName });
		foreach (var member in _session.Members.Where(m => m.Handshaken).OrderBy(m => m.SteamId))
		{
			_seats[member.SteamId] = new PartyChoiceMsg { Player = member.SteamId, Name = member.DisplayName };
		}
		Publish();
	}

	private void Joined(ulong id)
	{
		if (Open && _session.Role == SessionRole.Host && _session.TryGetMember(id, out var member) && member.Handshaken)
		{
			_seats[id] = new PartyChoiceMsg { Player = id, Name = member.DisplayName };
			Publish();
		}
	}

	private void Left(ulong id)
	{
		if (_session.Role == SessionRole.Host && _seats.Remove(id) && Open)
		{
			Publish();
		}
	}

	// Leaving the screen or changing the host portrait withdraws the start.
	// Guests can still opt in before a later start from the same menu.
	internal void RequestStart(int selected)
	{
		if (Open && _session.Role == SessionRole.Host && CharacterIndex.ToWire(selected) != 0)
		{
			_seats[_session.LocalSteamId].Character = CharacterIndex.ToWire(selected);
			Waiting = true;
			Publish();
		}
	}

	internal void Cancel()
	{
		if (_session.Role == SessionRole.Host && Waiting)
		{
			_seats[_session.LocalSteamId].Character = 0;
			Waiting = false;
			Publish();
		}
	}

	internal bool Commit()
	{
		if (_session.Role != SessionRole.Host || !CanStart)
		{
			return false;
		}

		Waiting = false;
		Committed = true;
		Publish();
		return true;
	}

	internal void Report(int selected)
	{
		var character = CharacterIndex.ToWire(selected);
		if (_session.Role != SessionRole.Guest || !Open || _reported == character)
		{
			return;
		}

		if ((_reported == null && character == 0) || _sender.TrySend(_session.HostSteamId,
			NetMsg.CharacterReady, new CharacterReadyMsg { Menu = _menu, Character = character }))
		{
			_reported = character;
		}
	}

	internal void Receive(ulong sender, CharacterReadyMsg msg)
	{
		if (_session.Role != SessionRole.Host || !Open || msg.Menu != _menu || sender == _session.LocalSteamId
			|| msg.Character is < 0 or > CharacterIndex.Count || !_seats.TryGetValue(sender, out var row)
			|| row.Character == msg.Character)
		{
			return;
		}

		row.Character = msg.Character;
		Publish();
	}

	private void Publish()
	{
		Revision++;
		_sender.SendToAll(_seats.Keys.Where(id => id != _session.LocalSteamId), NetMsg.PartyReadiness,
			new PartyReadinessMsg { Menu = _menu, Waiting = Waiting, Committed = Committed, Members = [.. _seats.Values] });
	}

	internal void Receive(ulong sender, PartyReadinessMsg msg)
	{
		if (_session.Role != SessionRole.Guest || sender != _session.HostSteamId || msg.Menu == 0 || msg.Menu < _menu
			|| (Committed && msg.Menu == _menu) || !msg.Members.Any(m => m.Player == sender)
			|| !msg.Members.Any(m => m.Player == _session.LocalSteamId)
			|| msg.Members.Any(m => m.Character is < 0 or > CharacterIndex.Count || m.Player == 0)
			|| msg.Members.Select(m => m.Player).Distinct().Count() != msg.Members.Count)
		{
			return;
		}

		if (_menu != msg.Menu)
		{
			_reported = null;
		}
		_menu = msg.Menu;
		_seats.Clear();
		foreach (var row in msg.Members)
		{
			_seats.Add(row.Player, row);
		}
		Committed = msg.Committed;
		Waiting = !Committed && msg.Waiting;
		Revision++;
	}
}
