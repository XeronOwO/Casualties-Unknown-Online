using System.Collections.Generic;

namespace CasualtiesUnknownOnline.GameState.Domains.World;

/// <summary>The host locks the aggregate surface route and identities assigned to the personal Merc story.</summary>
public sealed record DecideRunEndingCommand(OperationId OperationId, ActorId Actor, RunEpoch RunEpoch, RunEnding Ending, IReadOnlyList<ulong> MercenaryEndingPlayers)
	: GameCommand(OperationId, Actor, RunEpoch, AuthorityKind.HostOnly, []);
