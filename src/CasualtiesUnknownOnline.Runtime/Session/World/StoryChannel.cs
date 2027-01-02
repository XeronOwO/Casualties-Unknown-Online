using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using static CasualtiesUnknownOnline.Runtime.Session.World.StoryParty;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>One generation of native story progress. Only the authenticated sender's own row can change.</summary>
public sealed class StoryChannel
{
	private readonly ISessionControl _session;
	private readonly PacketSender _sender;
	private readonly KernelWorldGenerationSource _generations;
	private readonly StoryParty _party = new();
	private WorldReportGeneration? _generation;
	private Progress? _last;
	private Decision? _decision;
	private float _nextRefresh;
	private readonly HashSet<ulong> _departed = [];
	internal IReadOnlyList<ulong> Readers { get; private set; } = [];
	internal IReadOnlyList<ulong> Pending { get; private set; } = [];

	public bool HasDeparted(ulong id) => _departed.Contains(id);
	public bool WaitingForSurfaceParty { get; private set; }

	internal StoryChannel(ISessionControl session, PacketSender sender, KernelWorldGenerationSource generations)
	{
		_session = session;
		_sender = sender;
		_generations = generations;
	}

	internal void Reset()
	{
		_generation = null;
		_last = null;
		_decision = null;
		_nextRefresh = 0;
		_party.Reset();
		Readers = [];
		Pending = [];
		_departed.Clear();
		WaitingForSurfaceParty = false;
	}

	internal void Forget(ulong id)
	{
		_party.Forget(id);
		if (_departed.Remove(id))
		{
			_nextRefresh = 0f;
		}
	}

	internal void PrepareObservers(IReadOnlyCollection<ulong> identities)
	{
		// ResetForLayer runs before the first report of the new layer. Pin this
		// generation so Active does not clear the observer set on that first tick.
		if (_generations.Current is { } current)
		{
			_generation = current;
		}

		_departed.Clear();
		_departed.UnionWith(identities);
	}

	private bool Active()
	{
		if (!_session.SessionActive || !_session.LocalInWorld || _generations.Current is not { } current)
		{
			return false;
		}

		if (_generation != current)
		{
			Reset();
			_generation = current;
		}

		return true;
	}

	internal Decision Update(Progress own, IEnumerable<ulong> living, IReadOnlyCollection<ulong> mercenaryEndingPlayers, float now)
	{
		if (!Active() || !own.Valid)
		{
			return default;
		}

		if (own.InLab)
		{
			// A local client can hide Merc-route clones immediately, before the
			// host's first StoryDecision reaches it after generation.
			_departed.UnionWith(mercenaryEndingPlayers);
		}

		// A slow refresh also covers a report sent while the other side was still generating.
		if (_session.Role == SessionRole.Guest)
		{
			if (_last != own || now >= _nextRefresh)
			{
				_last = own;
				_nextRefresh = now + 3f;
				_sender.Send(_session.HostSteamId, NetMsg.StoryProgress, new StoryProgressMsg
				{
					Generation = _generations.Stamp(),
					InLab = own.InLab,
					Unchipped = own.Unchipped,
					Escaping = own.Escaping,
					BreachRead = own.BreachRead,
					Receipt = own.Receipt,
					ThroughDoor = own.ThroughDoor,
				});
			}

			WaitingForSurfaceParty = SurfaceFinished(own, mercenaryEndingPlayers)
				&& !(_decision is { PartyReady: true, InLab: false });
			return _decision is { } result && result.InLab == own.InLab ? result : default;
		}

		if (_session.Role != SessionRole.Host)
		{
			return default;
		}

		_party.Report(_session.LocalSteamId, own);
		var decision = _party.Decide(own.InLab, living, mercenaryEndingPlayers);
		WaitingForSurfaceParty = SurfaceFinished(own, mercenaryEndingPlayers) && !decision.PartyReady;
		var rosterChanged = !Readers.SequenceEqual(_party.Readers) || !Pending.SequenceEqual(_party.Pending);
		if (rosterChanged || decision != _decision || !_departed.SetEquals(_party.Departed) || now >= _nextRefresh)
		{
			_decision = decision;
			// The view resets its scroll position only when the roster changes.
			// Keep the same snapshot through periodic rebroadcasts on both ends.
			if (rosterChanged)
			{
				Readers = [.. _party.Readers];
				Pending = [.. _party.Pending];
			}
			_departed.Clear();
			_departed.UnionWith(_party.Departed);
			_nextRefresh = now + 3f;
			_session.Broadcast(NetMsg.StoryDecision, new StoryDecisionMsg
			{
				Generation = _generations.Stamp(),
				InLab = own.InLab,
				Mixed = decision.Mixed,
				Escaping = decision.Escaping,
				PartyReady = decision.PartyReady,
				EveryoneFinished = decision.EveryoneFinished,
				RosterKnown = decision.RosterKnown,
				AttacksOpen = decision.AttacksOpen,
				Departed = [.. _departed],
				Readers = [.. Readers],
				Pending = [.. Pending],
			});
		}

		return decision;
	}

	private bool SurfaceFinished(Progress own, IReadOnlyCollection<ulong> mercenaryEndingPlayers) => !own.InLab
		&& (mercenaryEndingPlayers.Contains(_session.LocalSteamId)
			? own.Receipt == Progress.Merc
			: own.BreachRead);

	internal void Receive(ulong sender, StoryProgressMsg message)
	{
		if (_session.Role == SessionRole.Host && Active()
			&& WorldReportGeneration.Relate(_generation, message.Generation) == WorldGenerationRelation.Current
			&& _session.TryGetMember(sender, out var peer) && peer.Handshaken && peer.InWorld)
		{
			_party.Report(sender, new(message.InLab, message.Unchipped, message.Escaping, message.BreachRead, message.Receipt, message.ThroughDoor));
		}
	}

	internal void Receive(ulong sender, StoryDecisionMsg message)
	{
		if (_session.Role == SessionRole.Guest && sender == _session.HostSteamId && Active()
			&& WorldReportGeneration.Relate(_generation, message.Generation) == WorldGenerationRelation.Current)
		{
			_decision = new(message.InLab, message.Mixed, message.Escaping, message.PartyReady, message.EveryoneFinished, message.RosterKnown, message.AttacksOpen);
			_departed.Clear();
			_departed.UnionWith(message.Departed);
			if (!Readers.SequenceEqual(message.Readers) || !Pending.SequenceEqual(message.Pending))
			{
				Readers = message.Readers;
				Pending = message.Pending;
			}
		}
	}
}
