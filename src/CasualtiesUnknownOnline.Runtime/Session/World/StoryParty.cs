using System.Collections.Generic;
using System.Linq;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>The host counts only the living players in the current scene. A personal ending is never a vote for the other players.</summary>
internal sealed class StoryParty
{
	internal readonly record struct Progress(bool InLab, bool Unchipped, bool Escaping, bool BreachRead, int Receipt, bool ThroughDoor = false)
	{
		internal const int Biopod = 1;
		internal const int Escape = 2;
		internal const int Merc = 3;
		internal const int Personal = 4;

		internal bool LeftPlay => ThroughDoor || Receipt != 0;

		internal bool Valid => InLab
			? !BreachRead && (!ThroughDoor || (!Unchipped && !Escaping && Receipt is 0 or Biopod)) && Receipt is 0 or Biopod or Escape or Personal
			: !ThroughDoor && !Escaping && !Unchipped && Receipt is 0 or Merc && !(BreachRead && Receipt != 0);
	}

	internal readonly record struct Decision(bool InLab, bool Mixed, bool Escaping, bool PartyReady, bool EveryoneFinished, bool RosterKnown, bool AttacksOpen)
	{
		internal bool AllowsReceiptSpectating(bool mercObserver, int receipt, bool waiting)
		{
			return InLab && !EveryoneFinished && !waiting && (mercObserver || receipt != 0);
		}

		internal bool AllowsLabAttack(bool unchipped, bool dialogueFinished)
		{
			return InLab && RosterKnown && AttacksOpen && unchipped && (!Mixed || dialogueFinished);
		}
	}

	private readonly Dictionary<ulong, Progress> _players = [];
	private bool _escaped;
	private bool _split;
	private bool _attacksOpen;
	internal HashSet<ulong> Departed { get; } = [];
	internal List<ulong> Readers { get; } = [];
	internal List<ulong> Pending { get; } = [];

	internal void Report(ulong id, Progress report)
	{
		if (!report.Valid)
		{
			return;
		}

		// Reading, leaving through the door and receiving an ending are final in this generation.
		if (_players.TryGetValue(id, out var previous) && (previous.BreachRead || previous.Receipt != 0
			|| (previous.ThroughDoor && !report.ThroughDoor)))
		{
			return;
		}

		// A shot made before release is a refused action, not an action to queue.
		_players[id] = report with { Escaping = report.Escaping && report.Unchipped && _attacksOpen };
	}

	internal void Forget(ulong id)
	{
		_players.Remove(id);
		Departed.Remove(id);
	}

	internal void Reset()
	{
		_players.Clear();
		Departed.Clear();
		Readers.Clear();
		Pending.Clear();
		_escaped = _split = _attacksOpen = false;
	}

	internal Decision Decide(bool inLab, IEnumerable<ulong> living) => Decide(inLab, living, []);

	internal Decision Decide(bool inLab, IEnumerable<ulong> living, IReadOnlyCollection<ulong> mercenaryEndingPlayers)
	{
		var chipped = false;
		var unchipped = false;
		var known = true;
		var everyoneFinished = true;
		Readers.Clear();
		Pending.Clear();
		var endingStarted = false;
		var waitingAtDoor = false;
		var shot = false;
		if (inLab)
		{
			Departed.UnionWith(mercenaryEndingPlayers);
		}

		foreach (var id in living)
		{
			if (inLab && mercenaryEndingPlayers.Contains(id))
			{
				Departed.Add(id);
				continue;
			}

			Readers.Add(id);
			if (!_players.TryGetValue(id, out var progress) || progress.InLab != inLab)
			{
				known = false;
				Pending.Add(id);
				continue;
			}
			if (!inLab)
			{
				var mercenaryRoute = mercenaryEndingPlayers.Contains(id);
				var routeMatches = mercenaryRoute
					? !progress.BreachRead && progress.Receipt is 0 or Progress.Merc
					: progress.Receipt == 0;
				if (!routeMatches)
				{
					known = false;
					Pending.Add(id);
					continue;
				}
			}

			chipped |= !progress.Unchipped;
			unchipped |= progress.Unchipped;
			waitingAtDoor |= !progress.Unchipped && !progress.LeftPlay;
			if (progress.Escaping)
			{
				// A changed roster can close the gate between receiving and deciding.
				// Consume the attempt now so a later door crossing cannot replay it.
				shot = true;
				_players[id] = progress with { Escaping = false };
			}
			if (inLab && progress.LeftPlay)
			{
				Departed.Add(id);
			}
			var finished = inLab || mercenaryEndingPlayers.Contains(id) ? progress.Receipt != 0 : progress.BreachRead;
			if (!finished)
			{
				Pending.Add(id);
				everyoneFinished = false;
			}
			endingStarted |= progress.LeftPlay;
		}

		known &= Readers.Count != 0 || (inLab && mercenaryEndingPlayers.Count != 0);
		// Once a route has started, losing its last player must not reclassify the other route.
		var mixed = inLab && (chipped && unchipped || _split);
		_attacksOpen = inLab && known && unchipped && !waitingAtDoor;
		_escaped |= _attacksOpen && shot;
		_split |= mixed && (_escaped || endingStarted);
		if (mixed)
		{
			// The chipped route keeps its own ending. The escape barrier does not wait for its notes.
			Readers.RemoveAll(IsIndependentReader);
			Pending.RemoveAll(IsIndependentReader);
		}
		return new(inLab, mixed, inLab && _escaped, known && Pending.Count == 0, known && everyoneFinished, known, _attacksOpen);
	}

	private bool IsIndependentReader(ulong id) =>
		_players.TryGetValue(id, out var row) && row is { InLab: true, Unchipped: false };
}
